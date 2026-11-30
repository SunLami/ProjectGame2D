using System;

/// <summary>
/// Gold sources/sinks and shop sales as typed domain events (DataDrivenDevelopment "Domain events
/// la cau noi"). Raised by InventoryManager/ShopManager only after the transaction committed; never
/// raised by save restore (LoadFromSaveData writes gold directly). Consumers: AnalyticsEventBridge.
/// </summary>
public static class EconomyDomainEvents
{
    public const string SourceUnknown = "unknown";

    /// <summary>(amount, source) e.g. enemy_kill, quest_reward, quest_supplies, shop_sell, debug.</summary>
    public static event Action<int, string> GoldEarned;

    /// <summary>(amount, sink, itemId) e.g. shop_purchase.</summary>
    public static event Action<int, string, string> GoldSpent;

    /// <summary>(itemId, quantity, totalValue, shopId).</summary>
    public static event Action<string, int, int, string> ItemSold;

    public static void RaiseGoldEarned(int amount, string source) =>
        GoldEarned?.Invoke(amount, string.IsNullOrEmpty(source) ? SourceUnknown : source);

    public static void RaiseGoldSpent(int amount, string sink, string itemId = null) =>
        GoldSpent?.Invoke(amount, string.IsNullOrEmpty(sink) ? SourceUnknown : sink, itemId);

    public static void RaiseItemSold(string itemId, int quantity, int totalValue, string shopId) =>
        ItemSold?.Invoke(itemId, quantity, totalValue, shopId);
}
