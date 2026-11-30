using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>D-125 tracking plan v2: domain events → analytics events, with restore/Save-As guards.</summary>
public sealed class AnalyticsEventBridgePlayModeTests
{
    private readonly List<AnalyticsEvent> _events = new();
    private readonly Dictionary<string, string> _userProperties = new();
    private AnalyticsDeviceState _device;
    private AnalyticsEventBridge _bridge;
    private AnalyticsContext _context;
    private double _now;
    private GameObject _playerRoot;

    [SetUp]
    public void SetUp()
    {
        _events.Clear();
        _userProperties.Clear();
        _now = 100;
        GameSessionManager.Instance.ClearSession();
        GameSessionManager.Instance.EndRestore();
        _device = new AnalyticsDeviceState(new InMemoryAnalyticsStore());
        _context = new AnalyticsContext(_device, "test", "direct");
        _bridge = new AnalyticsEventBridge(e => _events.Add(e), (k, v) => _userProperties[k] = v, _device, _context, () => _now);
        _bridge.RefreshBindings();
    }

    [TearDown]
    public void TearDown()
    {
        _bridge.Dispose();
        if (_playerRoot != null) Object.DestroyImmediate(_playerRoot);
        GameSessionManager.Instance.EndRestore();
        GameSessionManager.Instance.ClearSession();
    }

    private List<AnalyticsEvent> All(string name) => _events.FindAll(e => e.Name == name);

    private static object Param(AnalyticsEvent e, string key)
    {
        foreach (AnalyticsParam p in e.Parameters)
            if (p.Key == key) return p.IsNumber ? p.NumberValue : p.StringValue;
        return null;
    }

    private PlayerStat SpawnPlayer()
    {
        _playerRoot = new GameObject("AnalyticsPlayerFixture");
        PlayerStat stat = _playerRoot.AddComponent<PlayerStat>();
        _bridge.RefreshBindings();
        return stat;
    }

    [Test]
    public void NewGame_TracksGameStartOnce_SaveAsDoesNot()
    {
        Assert.IsTrue(GameSessionManager.Instance.TryStartNewGame(1, "DemoScene", new GameSaveData()));
        GameSessionManager.Instance.SetActiveSlotId(2);

        List<AnalyticsEvent> starts = All(AnalyticsEventIds.GameStart);
        Assert.AreEqual(1, starts.Count);
        Assert.AreEqual("new_game", Param(starts[0], AnalyticsEventIds.Params.SessionKind));
        Assert.AreEqual(1d, Param(starts[0], AnalyticsEventIds.Params.SlotId));
        Assert.AreEqual("new_game", _userProperties[AnalyticsEventIds.UserProperties.SessionKind]);
    }

    [Test]
    public void LoadingAnotherSlot_TracksContinue()
    {
        Assert.IsTrue(GameSessionManager.Instance.TryStartNewGame(1, "DemoScene", new GameSaveData()));
        Assert.IsTrue(GameSessionManager.Instance.TryStartLoadedGame(2, "DemoScene", new GameSaveData()));

        Assert.AreEqual(2, All(AnalyticsEventIds.GameStart).Count);
        Assert.AreEqual("continue", Param(_events[^1], AnalyticsEventIds.Params.SessionKind));
    }

    [Test]
    public void AreaEnter_IsTracked_ButNotWhileRestoring()
    {
        AreaTriggerZone.RaiseEnteredForTests("area.tutorial");
        GameSessionManager.Instance.BeginRestore();
        AreaTriggerZone.RaiseEnteredForTests("area.restored");
        GameSessionManager.Instance.EndRestore();

        Assert.AreEqual(1, All(AnalyticsEventIds.AreaEnter).Count);
        Assert.AreEqual("area.tutorial", Param(_events[0], AnalyticsEventIds.Params.AreaId));
    }

    [Test]
    public void GoldEarnedAndSpent_UseGa4VirtualCurrencyEvents_NotDuringRestore()
    {
        EconomyDomainEvents.RaiseGoldEarned(25, "enemy_kill");
        EconomyDomainEvents.RaiseGoldSpent(10, "shop_purchase", "item.potion");
        GameSessionManager.Instance.BeginRestore();
        EconomyDomainEvents.RaiseGoldEarned(999, "quest_reward");
        GameSessionManager.Instance.EndRestore();

        AnalyticsEvent earn = All(AnalyticsEventIds.EarnVirtualCurrency)[0];
        AnalyticsEvent spend = All(AnalyticsEventIds.SpendVirtualCurrency)[0];
        Assert.AreEqual(1, All(AnalyticsEventIds.EarnVirtualCurrency).Count);
        Assert.AreEqual("gold", Param(earn, AnalyticsEventIds.Params.VirtualCurrencyName));
        Assert.AreEqual(25d, Param(earn, AnalyticsEventIds.Params.Value));
        Assert.AreEqual("enemy_kill", Param(earn, AnalyticsEventIds.Params.Source));
        Assert.AreEqual("item.potion", Param(spend, AnalyticsEventIds.Params.ItemName));
    }

    [Test]
    public void InventoryGold_RaisesEconomyEvents_WithSource()
    {
        var inventoryRoot = new GameObject("AnalyticsInventoryFixture");
        InventoryManager inventory = inventoryRoot.AddComponent<InventoryManager>();
        try
        {
            inventory.AddGold(40, "quest_reward");
            Assert.IsTrue(inventory.SpendGold(15, "repair"));

            Assert.AreEqual("quest_reward", Param(All(AnalyticsEventIds.EarnVirtualCurrency)[0], AnalyticsEventIds.Params.Source));
            Assert.AreEqual(15d, Param(All(AnalyticsEventIds.SpendVirtualCurrency)[0], AnalyticsEventIds.Params.Value));
        }
        finally
        {
            Object.DestroyImmediate(inventoryRoot);
        }
    }

    [Test]
    public void BossWin_TracksLevelStartEnd_AttemptDuration_AndMilestoneOnce()
    {
        BossDomainEvents.RaiseEncounterStarted("boss.earth_golem");
        _now += 90;
        BossDomainEvents.RaiseEncounterWon("boss.earth_golem");
        BossDomainEvents.RaiseEncounterStarted("boss.earth_golem");
        BossDomainEvents.RaiseEncounterWon("boss.earth_golem");

        List<AnalyticsEvent> starts = All(AnalyticsEventIds.LevelStart);
        List<AnalyticsEvent> ends = All(AnalyticsEventIds.LevelEnd);
        Assert.AreEqual(2, starts.Count);
        Assert.AreEqual("boss.earth_golem", Param(starts[0], AnalyticsEventIds.Params.LevelName));
        Assert.AreEqual(2d, Param(starts[1], AnalyticsEventIds.Params.AttemptNumber));
        Assert.AreEqual(1d, Param(ends[0], AnalyticsEventIds.Params.Success));
        Assert.AreEqual(90d, Param(ends[0], AnalyticsEventIds.Params.DurationSeconds));

        List<AnalyticsEvent> milestones = All(AnalyticsEventIds.MilestoneReached);
        Assert.AreEqual(1, milestones.FindAll(m => (string)Param(m, AnalyticsEventIds.Params.Milestone) == AnalyticsEventIds.Milestones.FirstBossWin).Count);
        Assert.AreEqual(1, All(AnalyticsEventIds.FeatureFirstUse).Count, "boss_fight first use is reported once.");
        Assert.AreEqual("1", _userProperties[AnalyticsEventIds.UserProperties.BossesDefeated]);
    }

    [Test]
    public void PlayerDeathDuringBoss_EndsAttemptAsFailure()
    {
        PlayerStat player = SpawnPlayer();
        BossDomainEvents.RaiseEncounterStarted("boss.wind");

        player.ReceiveDamage(1_000_000f);

        AnalyticsEvent death = All(AnalyticsEventIds.PlayerDeath)[0];
        AnalyticsEvent end = All(AnalyticsEventIds.LevelEnd)[0];
        Assert.AreEqual("boss:boss.wind", Param(death, AnalyticsEventIds.Params.Cause));
        Assert.AreEqual(0d, Param(end, AnalyticsEventIds.Params.Success));
        Assert.AreEqual("death", Param(end, AnalyticsEventIds.Params.Result));
        Assert.IsFalse(_bridge.HasActiveBossEncounter);
    }

    [Test]
    public void FeatureEvents_ReportFirstUseOncePerDevice()
    {
        QuestDomainEvents.RaiseFishCaught("fish.carp");
        QuestDomainEvents.RaiseFishCaught("fish.trout");
        QuestDomainEvents.RaiseItemCrafted("item.sword", 1, "forge");

        Assert.AreEqual(2, All(AnalyticsEventIds.FishCaught).Count);
        Assert.AreEqual(1, All(AnalyticsEventIds.CraftItem).Count);
        List<AnalyticsEvent> firstUse = All(AnalyticsEventIds.FeatureFirstUse);
        Assert.AreEqual(2, firstUse.Count);
        Assert.AreEqual(AnalyticsEventIds.Features.Fishing, Param(firstUse[0], AnalyticsEventIds.Params.Feature));
        Assert.AreEqual(AnalyticsEventIds.Features.Crafting, Param(firstUse[1], AnalyticsEventIds.Params.Feature));
    }

    [Test]
    public void LastActivity_FollowsTheLatestEvent()
    {
        QuestDomainEvents.RaiseFishCaught("fish.carp");
        Assert.AreEqual(AnalyticsEventIds.FeatureFirstUse, _bridge.LastActivity);
        AreaTriggerZone.RaiseEnteredForTests("area.lake");
        Assert.AreEqual(AnalyticsEventIds.AreaEnter, _bridge.LastActivity);
    }

    [Test]
    public void LoadingToPlaying_TracksSceneLoadTimeInMilliseconds()
    {
        GameStateManager.Instance.ReplaceState(GameState.Loading);
        _now += 1.25;
        GameStateManager.Instance.ResetToPlaying();

        AnalyticsEvent load = All(AnalyticsEventIds.SceneLoadTime)[0];
        Assert.AreEqual(1250d, Param(load, AnalyticsEventIds.Params.LoadMs));
        Assert.IsNotNull(Param(load, AnalyticsEventIds.Params.SceneName));
    }

    [Test]
    public void SessionEnd_ClearsAreaContext()
    {
        AreaTriggerZone.RaiseEnteredForTests("area.lake");
        Assert.IsTrue(GameSessionManager.Instance.TryStartNewGame(1, "DemoScene", new GameSaveData()));
        Assert.AreEqual(string.Empty, _context.CurrentAreaId, "A new game starts without an area.");
        AreaTriggerZone.RaiseEnteredForTests("area.lake");
        GameSessionManager.Instance.ClearSession();

        Assert.AreEqual(string.Empty, _context.CurrentAreaId, "Back at the main menu there is no area.");
        Assert.AreEqual(1, All(AnalyticsEventIds.GameStart).Count, "Ending a session is not a game start.");
    }

    [Test]
    public void Dispose_StopsTracking()
    {
        _bridge.Dispose();
        AreaTriggerZone.RaiseEnteredForTests("area.tutorial");
        EconomyDomainEvents.RaiseGoldEarned(5, "enemy_kill");
        Assert.AreEqual(0, _events.Count);
    }
}
