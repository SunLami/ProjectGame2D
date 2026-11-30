using System.Linq;
using NUnit.Framework;
using UnityEditor;

/// <summary>Keeps the gathering values the Game Encyclopedia promises in sync with the node data.</summary>
public sealed class GatheringRewardContentTests
{
    private static ResourceNodeDefinition Node(string name) =>
        AssetDatabase.LoadAssetAtPath<ResourceNodeDefinition>($"Assets/Resources/World/ResourceNodes/{name}.asset");

    [TestCase("CopperOreVein", "item.material.tanzanite")]
    [TestCase("IronOreVein", "item.material.citrine")]
    [TestCase("GoldOreVein", "item.material.opal")]
    [TestCase("TinOreVein", "item.material.charoite")]
    [TestCase("DiamondOreVein", "item.material.emerald")]
    public void OreGivesTenExpTwoToThreeOreAndARareGem(string name, string gemId)
    {
        ResourceNodeDefinition node = Node(name);
        Assert.AreEqual(10, node.ExperienceReward);
        Assert.AreEqual(2, node.LootTable.Length);
        AssertEntry(node.LootTable[0], 1f, 2, 3);
        AssertEntry(node.LootTable[1], 0.05f, 1, 2);
        Assert.AreEqual(gemId, node.LootTable[1].Item.itemId);
    }

    [Test]
    public void TreeGivesTenExpAndTwoToThreeLogs()
    {
        ResourceNodeDefinition node = Node("WoodTree");
        Assert.AreEqual(10, node.ExperienceReward);
        AssertEntry(node.LootTable.Single(), 1f, 2, 3);
    }

    [TestCase("HealthPlant")]
    [TestCase("ManaPlant")]
    public void HerbsDropExactlyThree(string name)
    {
        Assert.AreEqual(0, Node(name).ExperienceReward);
        AssertEntry(Node(name).LootTable.Single(), 1f, 3, 3);
    }

    private static void AssertEntry(ResourceLootEntry entry, float chance, int minimum, int maximum)
    {
        Assert.AreEqual(chance, entry.Chance, 0.0001f);
        Assert.AreEqual(minimum, entry.MinimumQuantity);
        Assert.AreEqual(maximum, entry.MaximumQuantity);
    }
}
