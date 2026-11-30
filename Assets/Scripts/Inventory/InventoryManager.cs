using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance;

    [SerializeField] private int _startingSlotCount = 40;
    [SerializeField] private int _gold;
    private List<InventorySlot> _slots;

    public IReadOnlyList<InventorySlot> Slots => _slots;
    public int Gold => _gold;
    public event Action OnInventoryChanged;

    /// <summary>Plans consumption and output together. Publishes only the completed exchange;
    /// freed ingredient slots count toward capacity. Fish selection uses its persistent instance ID.</summary>
    public bool TryExchangeItems(IReadOnlyList<ItemSO> ingredients, IReadOnlyList<int> quantities,
        ItemSO output, int outputQuantity, string fishInstanceId = null)
    {
        if (ingredients == null || quantities == null || ingredients.Count != quantities.Count
            || ingredients.Count == 0 || output == null || output is FishDefinitionSO || outputQuantity <= 0
            || (output.isStackable && output.maxStackSize <= 0)) return false;

        var planned = new List<InventorySlot>(_slots.Count);
        foreach (var slot in _slots)
            planned.Add(new InventorySlot { item = slot.item, quantity = slot.quantity, fish = slot.fish });
        bool selectedFishConsumed = string.IsNullOrEmpty(fishInstanceId);
        for (int i = 0; i < ingredients.Count; i++)
        {
            var item = ingredients[i];
            int remaining = quantities[i];
            if (item == null || remaining <= 0) return false;
            foreach (var slot in planned)
            {
                if (slot.item != item) continue;
                if (item is FishDefinitionSO && !string.IsNullOrEmpty(fishInstanceId)
                    && (slot.fish == null || slot.fish.instanceId != fishInstanceId)) continue;
                if (item is FishDefinitionSO && (slot.quantity != 1 || slot.fish == null
                    || string.IsNullOrEmpty(slot.fish.instanceId) || slot.fish.weightGrams <= 0)) continue;
                int take = Mathf.Min(remaining, slot.quantity);
                slot.quantity -= take; remaining -= take;
                if (item is FishDefinitionSO && take > 0) selectedFishConsumed = true;
                if (slot.quantity <= 0) slot.Clear();
                if (remaining == 0) break;
            }
            if (remaining != 0) return false;
        }
        if (!selectedFishConsumed) return false;
        int toGrant = outputQuantity;
        if (output.isStackable)
            foreach (var slot in planned)
            {
                if (slot.item != output) continue;
                int add = Mathf.Min(toGrant, Mathf.Max(0, output.maxStackSize - slot.quantity));
                slot.quantity += add; toGrant -= add;
                if (toGrant == 0) break;
            }
        foreach (var slot in planned)
        {
            if (toGrant == 0) break;
            if (!slot.IsEmpty) continue;
            int add = output.isStackable ? Mathf.Min(toGrant, output.maxStackSize) : 1;
            slot.item = output; slot.quantity = add; slot.fish = null; toGrant -= add;
        }
        if (toGrant != 0) return false;
        for (int i = 0; i < planned.Count; i++)
        {
            _slots[i].item = planned[i].item;
            _slots[i].quantity = planned[i].quantity;
            _slots[i].fish = planned[i].fish;
        }
        OnInventoryChanged?.Invoke();
        QuestDomainEvents.RaiseInventoryItemAdded(output.itemId, outputQuantity);
        return true;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // Editor-only parent (e.g. "_Managers") keeps the Hierarchy tidy; detach before
            // DontDestroyOnLoad, which only works on root GameObjects.
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            _slots = new List<InventorySlot>(_startingSlotCount);
            for (int i = 0; i < _startingSlotCount; i++)
            {
                _slots.Add(new InventorySlot());
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void AddSlots(int amount)
    {
        for (int i = 0; i < amount; i++)
        {
            _slots.Add(new InventorySlot());
        }

        OnInventoryChanged?.Invoke();
    }

    public bool AddItem(ItemSO item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;
        if (item is FishDefinitionSO)
        {
            Debug.LogWarning("Fish must be added with TryAddFish so its unique weight and instance ID are preserved.", this);
            return false;
        }

        int requested = amount;

        if (item.isStackable)
        {
            foreach (InventorySlot slot in _slots)
            {
                if (slot.item != item || slot.quantity >= item.maxStackSize) continue;

                int space = item.maxStackSize - slot.quantity;
                int toAdd = Mathf.Min(space, amount);
                slot.quantity += toAdd;
                amount -= toAdd;

                if (amount <= 0)
                {
                    OnInventoryChanged?.Invoke();
                    QuestDomainEvents.RaiseInventoryItemAdded(item.itemId, requested);
                    return true;
                }
            }
        }

        bool addedAny = false;
        while (amount > 0)
        {
            InventorySlot emptySlot = FindEmptySlot();
            if (emptySlot == null) break;

            int toAdd = item.isStackable ? Mathf.Min(item.maxStackSize, amount) : 1;
            emptySlot.item = item;
            emptySlot.quantity = toAdd;
            emptySlot.fish = null;
            amount -= toAdd;
            addedAny = true;
        }

        OnInventoryChanged?.Invoke();
        bool succeeded = addedAny && amount <= 0;
        if (succeeded)
            QuestDomainEvents.RaiseInventoryItemAdded(item.itemId, requested);
        return succeeded;
    }

    // Stable-itemId possession check for Obtain(RequirePossession) objectives -- no ItemSO/resolver
    // needed since this only needs to compare the id already carried on each slot's item.
    public bool HasItemId(string itemId, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemId)) return false;

        int total = 0;
        foreach (InventorySlot slot in _slots)
        {
            if (!slot.IsEmpty && slot.item.itemId == itemId) total += slot.quantity;
        }

        return total >= amount;
    }

    public int GetTotalQuantity(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId) || _slots == null) return 0;
        int total = 0;
        foreach (InventorySlot slot in _slots)
            if (!slot.IsEmpty && slot.item.itemId == itemId) total += slot.quantity;
        return total;
    }

    public bool RemoveItem(ItemSO item, int amount = 1)
    {
        if (item == null || amount <= 0 || !HasItem(item, amount)) return false;

        int remaining = amount;
        foreach (InventorySlot slot in _slots)
        {
            if (slot.item != item) continue;

            int toRemove = Mathf.Min(slot.quantity, remaining);
            slot.quantity -= toRemove;
            remaining -= toRemove;

            if (slot.quantity <= 0) slot.Clear();
            if (remaining <= 0) break;
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    // Read-only capacity check: would AddItem(item, amount) fully succeed right now? Lets callers
    // (e.g. equip/unequip transactions) verify capacity before mutating anything else, so a full
    // inventory fails the whole operation instead of losing the item mid-transaction.
    public bool HasCapacityFor(ItemSO item, int amount)
    {
        if (item == null || amount <= 0) return false;
        if (item is FishDefinitionSO)
            return amount == 1 && HasEmptySlot;

        int remaining = amount;
        if (item.isStackable)
        {
            foreach (InventorySlot slot in _slots)
            {
                if (slot.item != item || slot.quantity >= item.maxStackSize) continue;

                remaining -= item.maxStackSize - slot.quantity;
                if (remaining <= 0) return true;
            }
        }

        foreach (InventorySlot slot in _slots)
        {
            if (!slot.IsEmpty) continue;

            remaining -= item.isStackable ? item.maxStackSize : 1;
            if (remaining <= 0) return true;
        }

        return remaining <= 0;
    }

    public bool HasCapacityForBatch(IReadOnlyList<InventoryItemGrant> grants)
    {
        if (grants == null || grants.Count == 0)
            return false;

        var simulatedItems = new ItemSO[_slots.Count];
        var simulatedQuantities = new int[_slots.Count];
        for (int i = 0; i < _slots.Count; i++)
        {
            simulatedItems[i] = _slots[i].item;
            simulatedQuantities[i] = _slots[i].quantity;
        }

        foreach (InventoryItemGrant grant in grants)
        {
            // Fish are unique runtime instances (weight/value/instanceId), so they must enter
            // through TryAddFish instead of the generic stack-oriented batch path.
            if (grant.Item == null || grant.Quantity <= 0 || grant.Item is FishDefinitionSO)
                return false;

            int remaining = grant.Quantity;
            if (grant.Item.isStackable)
            {
                for (int i = 0; i < simulatedItems.Length && remaining > 0; i++)
                {
                    if (simulatedItems[i] != grant.Item || simulatedQuantities[i] >= grant.Item.maxStackSize)
                        continue;

                    int added = Mathf.Min(grant.Item.maxStackSize - simulatedQuantities[i], remaining);
                    simulatedQuantities[i] += added;
                    remaining -= added;
                }
            }

            for (int i = 0; i < simulatedItems.Length && remaining > 0; i++)
            {
                if (simulatedItems[i] != null)
                    continue;

                int added = grant.Item.isStackable ? Mathf.Min(grant.Item.maxStackSize, remaining) : 1;
                simulatedItems[i] = grant.Item;
                simulatedQuantities[i] = added;
                remaining -= added;
            }

            if (remaining > 0)
                return false;
        }

        return true;
    }

    public bool TryAddBatch(IReadOnlyList<InventoryItemGrant> grants)
    {
        if (!HasCapacityForBatch(grants))
            return false;

        foreach (InventoryItemGrant grant in grants)
        {
            if (!AddItem(grant.Item, grant.Quantity))
                return false;
        }

        return true;
    }

    public bool HasItem(ItemSO item, int amount = 1)
    {
        if (item == null) return false;

        int total = 0;
        foreach (InventorySlot slot in _slots)
        {
            if (slot.item == item) total += slot.quantity;
        }

        return total >= amount;
    }

    public void NotifyChanged()
    {
        OnInventoryChanged?.Invoke();
    }

    public void SwapItems(InventorySlot a, InventorySlot b)
    {
        if (a == null || b == null || a == b) return;

        (a.item, b.item) = (b.item, a.item);
        (a.quantity, b.quantity) = (b.quantity, a.quantity);
        (a.fish, b.fish) = (b.fish, a.fish);

        OnInventoryChanged?.Invoke();
    }

    // Discards from the exact slot reference (unlike RemoveItem(item, amount), which removes from
    // whichever matching slot it finds first) -- needed for drag-to-discard, where the player is
    // discarding this specific stack, not "any" stack of the same item elsewhere in the inventory.
    public bool DiscardFromSlot(InventorySlot slot, int amount)
    {
        if (slot == null || slot.IsEmpty || amount <= 0 || !_slots.Contains(slot))
            return false;

        int toRemove = Mathf.Min(slot.quantity, amount);
        slot.quantity -= toRemove;
        if (slot.quantity <= 0)
            slot.Clear();

        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <param name="source">Analytics source id (EconomyDomainEvents), e.g. "enemy_kill".</param>
    public void AddGold(int amount, string source = EconomyDomainEvents.SourceUnknown)
    {
        if (amount <= 0) return;

        _gold += amount;
        OnInventoryChanged?.Invoke();
        EconomyDomainEvents.RaiseGoldEarned(amount, source);
    }

    /// <param name="sink">Analytics sink id (EconomyDomainEvents), e.g. "repair".</param>
    public bool SpendGold(int amount, string sink = EconomyDomainEvents.SourceUnknown, string itemId = null)
    {
        if (amount <= 0 || _gold < amount) return false;

        _gold -= amount;
        OnInventoryChanged?.Invoke();
        EconomyDomainEvents.RaiseGoldSpent(amount, sink, itemId);
        return true;
    }

    // Snapshots current contents into a plain serializable DTO (not tied to any ScriptableObject
    // asset) so it can be written to a per-player save file later.
    public InventorySaveData ToSaveData()
    {
        var data = new InventorySaveData { gold = _gold };
        foreach (InventorySlot slot in _slots)
        {
            data.slots.Add(new InventorySaveData.SlotData
            {
                itemId = slot.IsEmpty ? null : slot.item.itemId,
                quantity = slot.quantity,
                fish = slot.fish?.Clone()
            });
        }

        return data;
    }

    // Restores contents from a save-data snapshot, resolving each itemId through the given lookup
    // (build one via ItemLookup.BuildFromResources()). Grows slot count if the save has more slots
    // than currently exist; unmatched or unknown items are left empty rather than throwing.
    public void LoadFromSaveData(InventorySaveData data, IReadOnlyDictionary<string, ItemSO> itemLookup)
    {
        if (data == null || data.slots == null || itemLookup == null) return;

        if (data.slots.Count > _slots.Count)
        {
            AddSlots(data.slots.Count - _slots.Count);
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (i >= data.slots.Count)
            {
                _slots[i].Clear();
                continue;
            }

            InventorySaveData.SlotData slotData = data.slots[i];
            if (string.IsNullOrEmpty(slotData.itemId) || !itemLookup.TryGetValue(slotData.itemId, out ItemSO item))
            {
                _slots[i].Clear();
                continue;
            }

            if (item is FishDefinitionSO fishDefinition)
            {
                if (!TryRestoreFishSlot(_slots[i], fishDefinition, slotData.fish))
                    Debug.LogWarning($"Skipped invalid fish instance in inventory slot {i} ({slotData.itemId}).", this);
                continue;
            }

            _slots[i].item = item;
            _slots[i].quantity = Mathf.Max(0, slotData.quantity);
            _slots[i].fish = null;
        }

        _gold = Mathf.Max(0, data.gold);
        OnInventoryChanged?.Invoke();
    }

    // Same restore contract as the dictionary overload above, but resolves through the
    // IItemResolver abstraction (D-020) instead of a pre-built dictionary. Unresolved item IDs are
    // appended to missingItemIds (if provided) as a recovery report instead of throwing.
    public void LoadFromSaveData(InventorySaveData data, IItemResolver resolver, List<string> missingItemIds = null)
    {
        if (data == null || data.slots == null || resolver == null) return;

        if (data.slots.Count > _slots.Count)
        {
            AddSlots(data.slots.Count - _slots.Count);
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (i >= data.slots.Count)
            {
                _slots[i].Clear();
                continue;
            }

            InventorySaveData.SlotData slotData = data.slots[i];
            if (string.IsNullOrEmpty(slotData.itemId))
            {
                _slots[i].Clear();
                continue;
            }

            if (!resolver.TryResolve(slotData.itemId, out ItemSO item))
            {
                _slots[i].Clear();
                missingItemIds?.Add(slotData.itemId);
                continue;
            }

            if (item is FishDefinitionSO fishDefinition)
            {
                if (!TryRestoreFishSlot(_slots[i], fishDefinition, slotData.fish))
                    Debug.LogWarning($"Skipped invalid fish instance in inventory slot {i} ({slotData.itemId}).", this);
                continue;
            }

            _slots[i].item = item;
            _slots[i].quantity = Mathf.Max(0, slotData.quantity);
            _slots[i].fish = null;
        }

        _gold = Mathf.Max(0, data.gold);
        OnInventoryChanged?.Invoke();
    }

    private InventorySlot FindEmptySlot()
    {
        foreach (InventorySlot slot in _slots)
        {
            if (slot.IsEmpty) return slot;
        }

        return null;
    }

    private static bool TryRestoreFishSlot(
        InventorySlot destination,
        FishDefinitionSO definition,
        FishInstanceData savedInstance)
    {
        if (destination == null
            || definition == null
            || savedInstance == null
            || string.IsNullOrWhiteSpace(savedInstance.instanceId)
            || savedInstance.weightGrams <= 0)
        {
            destination?.Clear();
            return false;
        }

        destination.item = definition;
        destination.quantity = 1;
        destination.fish = FishInstanceData.Create(
            definition,
            savedInstance.weightGrams,
            savedInstance.instanceId);
        return true;
    }

    // Shop transaction: publish events only after both gold and every slot have committed.
    public bool TryPurchaseItem(ItemSO item, int amount, int cost, int fishWeightGrams = 0)
    {
        if (cost < 0 || _gold < cost || !HasCapacityFor(item, amount)) return false;
        FishDefinitionSO fish = item as FishDefinitionSO;
        if (fish != null && (amount != 1 || fishWeightGrams <= 0)) return false;
        int remaining = amount;
        if (fish == null && item.isStackable)
        {
            foreach (InventorySlot slot in _slots)
            {
                if (slot.IsEmpty || slot.item != item) continue;
                int add = Mathf.Min(remaining, item.maxStackSize - slot.quantity);
                slot.quantity += add;
                remaining -= add;
                if (remaining == 0) break;
            }
        }
        foreach (InventorySlot slot in _slots)
        {
            if (remaining == 0) break;
            if (!slot.IsEmpty) continue;
            int add = fish != null || !item.isStackable ? 1 : Mathf.Min(remaining, item.maxStackSize);
            slot.item = item;
            slot.quantity = add;
            slot.fish = fish != null ? FishInstanceData.Create(fish, fishWeightGrams) : null;
            remaining -= add;
        }
        _gold -= cost;
        OnInventoryChanged?.Invoke();
        QuestDomainEvents.RaiseInventoryItemAdded(item.itemId, amount);
        if (cost > 0)
            EconomyDomainEvents.RaiseGoldSpent(cost, "shop_purchase", item.itemId);
        return true;
    }

    public bool HasEmptySlot
    {
        get
        {
            if (_slots == null) return false;
            foreach (InventorySlot slot in _slots)
                if (slot.IsEmpty) return true;
            return false;
        }
    }

    public bool TryAddFish(FishDefinitionSO definition, int weightGrams, string instanceId = null)
    {
        if (definition == null || weightGrams <= 0)
            return false;

        InventorySlot emptySlot = FindEmptySlot();
        if (emptySlot == null)
            return false;

        emptySlot.item = definition;
        emptySlot.quantity = 1;
        emptySlot.fish = FishInstanceData.Create(definition, weightGrams, instanceId);
        OnInventoryChanged?.Invoke();
        QuestDomainEvents.RaiseInventoryItemAdded(definition.itemId, 1);
        return true;
    }
}
