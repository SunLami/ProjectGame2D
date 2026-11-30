using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class Act2QuestContentTests
{
    private static readonly string[] Chain =
    {
        "quest.act1.far_from_your_kind", "quest.act2.first_steps", "quest.act2.steel_supplies",
        "quest.act2.bitter_sweet", "quest.act2.for_what_remains", "quest.act2.road_ahead"
    };

    private static QuestDefinition Resolve(string questId)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>("Assets/Quests/QuestCatalog.asset");
        Assert.IsTrue(catalog.TryResolve(questId, out QuestDefinition quest), questId);
        return quest;
    }

    [Test]
    public void ChainFollowsAgnesInOrder()
    {
        for (int i = 1; i < Chain.Length; i++)
            CollectionAssert.AreEqual(new[] { Chain[i - 1] }, Resolve(Chain[i]).PrerequisiteQuestIds.ToArray(), Chain[i]);
    }

    [Test]
    public void CenhelmHasNoSideQuestOrShop()
    {
        var quests = AssetDatabase.LoadAssetAtPath<QuestCatalog>("Assets/Quests/QuestCatalog.asset");
        CollectionAssert.AreEqual(new[] { "quest.act2.first_steps" },
            quests.AllQuests.Where(q => q.GiverNpcId == "npc.town.elder").Select(q => q.QuestId).ToArray());
        var shops = AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/Shops/ShopCatalog.asset");
        Assert.IsFalse(shops.TryResolve("shop.town.general", out _));
        var greeting = Resources.Load<DialogueDefinition>("Dialogue/CenhelmGreeting");
        CollectionAssert.IsEmpty(greeting.ValidateDefinition());
        Assert.IsFalse(greeting.Nodes.Any(n => n.OutcomeId == "commerce.shop"));
    }

    [Test]
    public void FinalQuestAnnouncesTheEndOfTheAct()
    {
        var quests = AssetDatabase.LoadAssetAtPath<QuestCatalog>("Assets/Quests/QuestCatalog.asset");
        QuestDefinition last = Resolve("quest.act2.road_ahead");
        Assert.AreEqual("Act I Completed!!!", last.CompletionMessage);
        Assert.IsFalse(quests.AllQuests.Any(q => q.PrerequisiteQuestIds.Contains(last.QuestId)));
    }

    [Test]
    public void AgnesIsHandedInThroughASeparateConversation()
    {
        QuestDefinition quest = Resolve("quest.act1.far_from_your_kind");
        Assert.IsFalse(quest.AutoTurnIn);
        Assert.AreEqual("npc.town.hermetist", quest.TurnInNpcId);
        Assert.IsNotEmpty(quest.TurnInDirections);
    }

    [Test]
    public void WigheardQuestEndsByReadingTheNote()
    {
        QuestObjectiveDefinition read = Resolve("quest.act2.steel_supplies").Objectives.Last();
        Assert.AreEqual(GameEncyclopediaUI.OpenOutcomeId, read.RequiredDialogueOutcomeId);
        Assert.LessOrEqual(read.ControlHint.Length, 115);
    }

    [Test]
    public void EdythGiftsFiveSmallHealthPotions()
    {
        QuestRewardItemEntry reward = Resolve("quest.act2.bitter_sweet").Rewards.Items.Single();
        Assert.AreEqual("item.consumable.small_health_potion", reward.ItemId);
        Assert.AreEqual(5, reward.Quantity);
        Assert.IsNotNull(Resolve("quest.act2.bitter_sweet").TurnInNpcId, "A full bag must be able to claim the gift later.");
    }

    [Test]
    public void BaddaFundsTenLeathersOnceAndSellsThem()
    {
        QuestDefinition quest = Resolve("quest.act2.for_what_remains");
        var leather = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/Resources/Items/Materials/Leather.asset");
        QuestObjectiveDefinition purchase = quest.Objectives.Single(o => o.Type == QuestObjectiveType.Purchase);
        Assert.AreEqual(leather.itemId, purchase.TargetId);
        Assert.AreEqual(10, purchase.TargetCount);
        Assert.GreaterOrEqual(quest.AcceptanceSupplies.Gold, leather.MaxBuyPrice * purchase.TargetCount);
        Assert.IsFalse(quest.CanAbandon, "Re-accepting would grant the gold again.");
        var shop = AssetDatabase.LoadAssetAtPath<ShopDefinition>("Assets/Shops/Definitions/Shop_Knacker.asset");
        foreach (string id in new[] { "item.material.leather", "item.material.bone", "item.material.meat" })
        {
            Assert.IsTrue(shop.BuyItems.Any(i => i.itemId == id), id);
            Assert.IsTrue(shop.SellItems.Any(i => i.itemId == id), id);
        }
    }

    [Test]
    public void ActTwoDialoguesAreValidAndEncyclopediaChoiceIsGated()
    {
        foreach (DialogueDefinition dialogue in Resources.LoadAll<DialogueDefinition>("Dialogue").Where(d => d.name.StartsWith("Act2")))
            CollectionAssert.IsEmpty(dialogue.ValidateDefinition(), dialogue.name);
        var wigheard = Resources.Load<DialogueDefinition>("Dialogue/Trainer_FirstMeeting");
        CollectionAssert.IsEmpty(wigheard.ValidateDefinition());
        Assert.IsTrue(wigheard.TryGetNode("hub", out DialogueNodeDefinition hub));
        Assert.AreEqual("quest.act2.steel_supplies",
            hub.Choices.Single(c => c.NextNodeId == "encyclopedia").RequiredAcceptedQuestId);
    }

    [Test]
    public void EncyclopediaBasePrefabIsFullyWired()
    {
        var prefab = Resources.Load<GameEncyclopediaUI>("UI/Encyclopedia/GameEncyclopediaUI");
        Assert.IsNotNull(prefab);
        SerializedProperty property = new SerializedObject(prefab).GetIterator();
        while (property.NextVisible(true))
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.name.StartsWith("_"))
                Assert.IsNotNull(property.objectReferenceValue, property.name);
    }
}
