using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using P = AnalyticsEventIds.Params;

/// <summary>
/// D-125 tracking plan v2: translates existing domain events into analytics events. The only class
/// that knows both gameplay events and AnalyticsEventIds -- gameplay code never calls analytics.
///
/// Session-scoped managers (TutorialManager, QuestManager, PlayerStat, GameplaySessionController) are
/// recreated on scene reload, so RefreshBindings() (called every frame by AnalyticsManager; a few
/// reference compares) rebinds whenever an instance changes. Restore-time events
/// (GameSessionManager.IsRestoring) and debug quests are ignored, mirroring SessionDirtyTracker.
/// </summary>
public sealed class AnalyticsEventBridge : IDisposable
{
    private const string Gold = "gold";

    private readonly Action<AnalyticsEvent> _track;
    private readonly Action<string, string> _setUserProperty;
    private readonly AnalyticsDeviceState _device;
    private readonly AnalyticsContext _context;
    private readonly Func<double> _realtime;

    private GameSessionManager _sessionManager;
    private GameStateManager _stateManager;
    private TutorialManager _tutorialManager;
    private QuestManager _questManager;
    private PlayerStat _playerStat;
    private SkillProgressionState _skills;
    private GameplaySessionController _sessionController;
    private Scene _boundControllerScene;
    private bool _staticBound;
    private GameSession _lastSession;

    private readonly Dictionary<string, double> _questAcceptedAt = new();
    private double _stepStartedAt = -1;
    private string _activeBossId;
    private double _bossStartedAt;
    private int _bossAttempt;
    private double _loadingStartedAt = -1;
    private string _sceneLoadedWhileLoading;

    public AnalyticsEventBridge(
        Action<AnalyticsEvent> track, Action<string, string> setUserProperty,
        AnalyticsDeviceState device, AnalyticsContext context, Func<double> realtime = null)
    {
        _track = track ?? throw new ArgumentNullException(nameof(track));
        _setUserProperty = setUserProperty ?? throw new ArgumentNullException(nameof(setUserProperty));
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _realtime = realtime ?? (() => Time.realtimeSinceStartupAsDouble);
    }

    /// <summary>Name of the last event tracked (game_quit.last_activity = where the player stopped).</summary>
    public string LastActivity { get; private set; } = string.Empty;

    public bool HasActiveBossEncounter => _activeBossId != null;

    // ------------------------------------------------------------------ binding

    public void RefreshBindings()
    {
        if (!_staticBound)
            BindStatic(true);

        Rebind(ref _sessionManager, GameSessionManager.Instance, BindSession);
        Rebind(ref _stateManager, GameStateManager.Instance, BindState);
        Rebind(ref _tutorialManager, TutorialManager.Instance, BindTutorial);
        Rebind(ref _questManager, QuestManager.Instance, BindQuest);
        Rebind(ref _playerStat, PlayerStat.Instance, BindPlayer);

        SkillProgressionState skills = _playerStat != null ? _playerStat.Skills : null;
        if (!ReferenceEquals(_skills, skills))
        {
            if (_skills != null) BindSkills(_skills, false);
            _skills = skills;
            if (_skills != null) BindSkills(_skills, true);
        }

        Scene active = SceneManager.GetActiveScene();
        if (active != _boundControllerScene || (_sessionController == null && !ReferenceEquals(_sessionController, null)))
        {
            _boundControllerScene = active;
            GameplaySessionController controller = null;
            foreach (GameplaySessionController candidate in UnityEngine.Object.FindObjectsByType<GameplaySessionController>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == active) { controller = candidate; break; }
            Rebind(ref _sessionController, controller, BindSessionController);
        }
    }

    public void Dispose()
    {
        if (_staticBound) BindStatic(false);
        Rebind(ref _sessionManager, null, BindSession);
        Rebind(ref _stateManager, null, BindState);
        Rebind(ref _tutorialManager, null, BindTutorial);
        Rebind(ref _questManager, null, BindQuest);
        Rebind(ref _playerStat, null, BindPlayer);
        if (_skills != null) BindSkills(_skills, false);
        _skills = null;
        Rebind(ref _sessionController, null, BindSessionController);
        _boundControllerScene = default;
    }

    private static void Rebind<T>(ref T current, T next, Action<T, bool> bind) where T : UnityEngine.Object
    {
        if (current == next && (current != null || ReferenceEquals(current, null)))
            return;
        if (!ReferenceEquals(current, null)) bind(current, false);
        current = next;
        if (current != null) bind(current, true);
    }

    private void BindStatic(bool on)
    {
        if (on)
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
            AreaTriggerZone.PlayerEnteredArea += HandleAreaEntered;
            BossDomainEvents.EncounterStarted += HandleBossStarted;
            BossDomainEvents.EncounterWon += HandleBossWon;
            EconomyDomainEvents.GoldEarned += HandleGoldEarned;
            EconomyDomainEvents.GoldSpent += HandleGoldSpent;
            EconomyDomainEvents.ItemSold += HandleItemSold;
            QuestDomainEvents.ItemPurchased += HandleItemPurchased;
            QuestDomainEvents.ItemCrafted += HandleItemCrafted;
            QuestDomainEvents.ResourceGathered += HandleResourceGathered;
            QuestDomainEvents.FishCaught += HandleFishCaught;
            FarmingDomainEvents.CropHarvested += HandleCropHarvested;
        }
        else
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            AreaTriggerZone.PlayerEnteredArea -= HandleAreaEntered;
            BossDomainEvents.EncounterStarted -= HandleBossStarted;
            BossDomainEvents.EncounterWon -= HandleBossWon;
            EconomyDomainEvents.GoldEarned -= HandleGoldEarned;
            EconomyDomainEvents.GoldSpent -= HandleGoldSpent;
            EconomyDomainEvents.ItemSold -= HandleItemSold;
            QuestDomainEvents.ItemPurchased -= HandleItemPurchased;
            QuestDomainEvents.ItemCrafted -= HandleItemCrafted;
            QuestDomainEvents.ResourceGathered -= HandleResourceGathered;
            QuestDomainEvents.FishCaught -= HandleFishCaught;
            FarmingDomainEvents.CropHarvested -= HandleCropHarvested;
        }
        _staticBound = on;
    }

    private void BindSession(GameSessionManager m, bool on)
    {
        if (on) { _lastSession = m.Current; m.SessionChanged += HandleSessionChanged; }
        else m.SessionChanged -= HandleSessionChanged;
    }

    private void BindState(GameStateManager m, bool on)
    {
        if (!on)
        {
            m.StateChanged -= HandleStateChanged;
            return;
        }
        m.StateChanged += HandleStateChanged;
        // A Bootstrap reset recreates GameStateManager already in Loading: time the load from here.
        if (m.CurrentState == GameState.Loading && _loadingStartedAt < 0)
            _loadingStartedAt = _realtime();
    }

    private void BindTutorial(TutorialManager m, bool on)
    {
        if (!on)
        {
            m.OnStepChanged -= HandleTutorialStepChanged;
            m.OnTutorialCompleted -= HandleTutorialCompleted;
            return;
        }
        m.OnStepChanged += HandleTutorialStepChanged;
        m.OnTutorialCompleted += HandleTutorialCompleted;
        _stepStartedAt = _realtime();

        // A fresh New Game binds a tutorial sitting on step 0: that is the FTUE start.
        GameSessionManager session = GameSessionManager.Instance;
        if (session != null && session.Current.Kind == GameSessionKind.NewGame && !m.IsCompleted
            && m.CurrentStepIndex == 0 && m.CurrentStep != null)
        {
            Emit(AnalyticsEventIds.TutorialBegin,
                AnalyticsParam.Of(P.StepId, m.CurrentStep.StepId),
                AnalyticsParam.Of(P.StepIndex, 0));
        }
    }

    private void BindQuest(QuestManager m, bool on)
    {
        if (on)
        {
            m.QuestAccepted += HandleQuestAccepted;
            m.QuestCompleted += HandleQuestCompleted;
            m.QuestAbandoned += HandleQuestAbandoned;
            m.MainQuestUnlocked += HandleMainQuestUnlocked;
            _context.RefreshMainQuestStage();
        }
        else
        {
            m.QuestAccepted -= HandleQuestAccepted;
            m.QuestCompleted -= HandleQuestCompleted;
            m.QuestAbandoned -= HandleQuestAbandoned;
            m.MainQuestUnlocked -= HandleMainQuestUnlocked;
        }
    }

    private void BindPlayer(PlayerStat p, bool on)
    {
        if (!on)
        {
            p.OnLevelUp -= HandleLevelUp;
            p.Died -= HandlePlayerDied;
            return;
        }
        p.OnLevelUp += HandleLevelUp;
        p.Died += HandlePlayerDied;
        _setUserProperty(AnalyticsEventIds.UserProperties.PlayerLevel, p.Level.ToString());
        _setUserProperty(AnalyticsEventIds.UserProperties.HighestLevel, _device.RecordLevel(p.Level).ToString());
    }

    private void BindSkills(SkillProgressionState s, bool on)
    {
        if (on) { s.Learned += HandleSkillLearned; s.SkillEquipped += HandleSkillEquipped; }
        else { s.Learned -= HandleSkillLearned; s.SkillEquipped -= HandleSkillEquipped; }
    }

    private void BindSessionController(GameplaySessionController c, bool on)
    {
        if (on) { c.OnSaveSucceeded += HandleSaveSucceeded; c.OnOperationFailed += HandleOperationFailed; }
        else { c.OnSaveSucceeded -= HandleSaveSucceeded; c.OnOperationFailed -= HandleOperationFailed; }
    }

    // ------------------------------------------------------------------ helpers

    private static bool IsRestoring => GameSessionManager.Instance != null && GameSessionManager.Instance.IsRestoring;

    private void Emit(string name, params AnalyticsParam[] parameters)
    {
        LastActivity = name;
        _track(new AnalyticsEvent(name, parameters));
    }

    private void Milestone(string milestone)
    {
        if (_device.TryClaimOnce("Milestone", milestone))
            Emit(AnalyticsEventIds.MilestoneReached, AnalyticsParam.Of(P.Milestone, milestone));
    }

    private void FeatureUsed(string feature)
    {
        if (_device.TryClaimOnce("Feature", feature))
            Emit(AnalyticsEventIds.FeatureFirstUse, AnalyticsParam.Of(P.Feature, feature));
    }

    private static string Safe(string value) => string.IsNullOrEmpty(value) ? "unknown" : value;

    private static long Seconds(double from, double to) => from < 0 ? -1 : (long)Math.Max(0, to - from);

    // ------------------------------------------------------------------ session / scenes

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Bootstrap")
            return;
        if (_loadingStartedAt >= 0)
            _sceneLoadedWhileLoading = scene.name;
        Emit(AnalyticsEventIds.SceneEnter, AnalyticsParam.Of(P.SceneName, scene.name));
    }

    // Scene travel loads the next scene additively and then activates it: leaving mid-fight ends the attempt.
    private void HandleActiveSceneChanged(Scene previous, Scene next) => EndBossEncounter(success: false, result: "left");

    private void HandleStateChanged(GameStateChange change)
    {
        GameState previous = change.Previous.State;
        GameState current = change.Current.State;
        if (current == GameState.Loading && previous != GameState.Loading)
        {
            _loadingStartedAt = _realtime();
            _sceneLoadedWhileLoading = null;
        }
        else if (previous == GameState.Loading && current != GameState.Loading && _loadingStartedAt >= 0)
        {
            long ms = (long)Math.Max(0, (_realtime() - _loadingStartedAt) * 1000.0);
            _loadingStartedAt = -1;
            // Playing can be entered before the destination becomes the active scene.
            string destination = _sceneLoadedWhileLoading ?? SceneManager.GetActiveScene().name;
            _sceneLoadedWhileLoading = null;
            Emit(AnalyticsEventIds.SceneLoadTime,
                AnalyticsParam.Of(P.SceneName, destination),
                AnalyticsParam.Of(P.LoadMs, ms));
        }
    }

    private void HandleSessionChanged(GameSession session)
    {
        GameSession previous = _lastSession;
        _lastSession = session;
        if (!session.IsActive)
        {
            _context.CurrentAreaId = string.Empty; // back at the main menu: no area
            return;
        }

        // SetActiveSlotId (Save As) re-fires SessionChanged with the same kind and payload: not a new game.
        bool started = session.IsActive
            && (!previous.IsActive || previous.Kind != session.Kind || !ReferenceEquals(previous.SaveData, session.SaveData));
        if (!started)
            return;

        _questAcceptedAt.Clear();
        _context.CurrentAreaId = string.Empty;
        string kind = session.Kind switch
        {
            GameSessionKind.NewGame => "new_game",
            GameSessionKind.LoadedGame => "continue",
            GameSessionKind.Development => "development",
            _ => "unknown"
        };
        _setUserProperty(AnalyticsEventIds.UserProperties.SessionKind, kind);
        Emit(AnalyticsEventIds.GameStart,
            AnalyticsParam.Of(P.SessionKind, kind),
            AnalyticsParam.Of(P.SlotId, session.SlotId),
            AnalyticsParam.Of(P.TotalPlayMinutes, (session.SaveData?.totalPlayTimeSeconds ?? 0) / 60));
    }

    private void HandleAreaEntered(string areaId)
    {
        if (string.IsNullOrEmpty(areaId))
            return;
        _context.CurrentAreaId = areaId;
        if (!IsRestoring)
            Emit(AnalyticsEventIds.AreaEnter, AnalyticsParam.Of(P.AreaId, areaId));
    }

    // ------------------------------------------------------------------ FTUE

    private void HandleTutorialStepChanged(TutorialStepDefinition step)
    {
        if (IsRestoring || step == null)
            return;
        double now = _realtime();
        long secondsOnPrevious = Seconds(_stepStartedAt, now);
        _stepStartedAt = now;
        Emit(AnalyticsEventIds.TutorialStep,
            AnalyticsParam.Of(P.StepIndex, _tutorialManager != null ? _tutorialManager.CurrentStepIndex : -1),
            AnalyticsParam.Of(P.StepId, step.StepId),
            AnalyticsParam.Of(P.SecondsOnStep, secondsOnPrevious));
    }

    private void HandleTutorialCompleted()
    {
        if (IsRestoring)
            return;
        Emit(AnalyticsEventIds.TutorialComplete, AnalyticsParam.Of(P.SecondsOnStep, Seconds(_stepStartedAt, _realtime())));
        _stepStartedAt = -1;
        Milestone(AnalyticsEventIds.Milestones.TutorialDone);
    }

    // ------------------------------------------------------------------ quests / progression

    private bool TryResolveTrackableQuest(string questId, out QuestDefinition quest)
    {
        quest = null;
        if (IsRestoring || string.IsNullOrEmpty(questId))
            return false;
        if (_questManager != null && _questManager.Catalog != null && _questManager.Catalog.TryResolve(questId, out quest)
            && quest.IsDebugQuest)
            return false;
        return true;
    }

    private static string QuestType(QuestDefinition quest)
    {
        if (quest == null) return "unknown";
        if (quest.IsMainQuest) return "main";
        if (quest.IsTutorialQuest) return "tutorial";
        if (quest.IsDailyQuest) return "daily";
        return "side";
    }

    private void HandleQuestAccepted(string questId)
    {
        if (!TryResolveTrackableQuest(questId, out QuestDefinition quest))
            return;
        _questAcceptedAt[questId] = _realtime();
        Emit(AnalyticsEventIds.QuestAccept,
            AnalyticsParam.Of(P.QuestId, questId),
            AnalyticsParam.Of(P.QuestType, QuestType(quest)));
    }

    private void HandleQuestCompleted(string questId)
    {
        if (!TryResolveTrackableQuest(questId, out QuestDefinition quest))
            return;
        _context.RefreshMainQuestStage();
        var parameters = new List<AnalyticsParam>
        {
            AnalyticsParam.Of(P.QuestId, questId),
            AnalyticsParam.Of(P.QuestType, QuestType(quest))
        };
        if (_questAcceptedAt.Remove(questId, out double acceptedAt))
            parameters.Add(AnalyticsParam.Of(P.MinutesSinceAccept, Math.Round((_realtime() - acceptedAt) / 60.0, 1)));
        Emit(AnalyticsEventIds.QuestComplete, parameters.ToArray());
        Milestone(AnalyticsEventIds.Milestones.FirstQuestComplete);
    }

    private void HandleQuestAbandoned(string questId)
    {
        if (!TryResolveTrackableQuest(questId, out QuestDefinition quest))
            return;
        _questAcceptedAt.Remove(questId);
        Emit(AnalyticsEventIds.QuestAbandon,
            AnalyticsParam.Of(P.QuestId, questId),
            AnalyticsParam.Of(P.QuestType, QuestType(quest)));
    }

    private void HandleMainQuestUnlocked()
    {
        if (IsRestoring)
            return;
        Emit(AnalyticsEventIds.MainQuestUnlock);
        Milestone(AnalyticsEventIds.Milestones.MainQuestUnlocked);
    }

    private void HandleLevelUp(int level)
    {
        _setUserProperty(AnalyticsEventIds.UserProperties.PlayerLevel, level.ToString());
        _setUserProperty(AnalyticsEventIds.UserProperties.HighestLevel, _device.RecordLevel(level).ToString());
        if (IsRestoring)
            return;
        Emit(AnalyticsEventIds.LevelUp, AnalyticsParam.Of(P.Level, level), AnalyticsParam.Of(P.Character, "frawand"));
        if (level >= 5) Milestone(AnalyticsEventIds.Milestones.Level5);
        if (level >= 10) Milestone(AnalyticsEventIds.Milestones.Level10);
        if (level >= 20) Milestone(AnalyticsEventIds.Milestones.Level20);
        if (level >= 30) Milestone(AnalyticsEventIds.Milestones.Level30);
    }

    // ------------------------------------------------------------------ difficulty

    private void HandleBossStarted(string bossId)
    {
        EndBossEncounter(success: false, result: "restarted");
        _activeBossId = Safe(bossId);
        _bossStartedAt = _realtime();
        _bossAttempt = _device.NextBossAttempt(_activeBossId);
        Emit(AnalyticsEventIds.LevelStart,
            AnalyticsParam.Of(P.LevelName, _activeBossId),
            AnalyticsParam.Of(P.AttemptNumber, _bossAttempt));
        FeatureUsed(AnalyticsEventIds.Features.BossFight);
    }

    private void HandleBossWon(string bossId)
    {
        if (_activeBossId == null)
        {
            _activeBossId = Safe(bossId);
            _bossStartedAt = _realtime();
            _bossAttempt = 0;
        }
        string id = _activeBossId;
        EndBossEncounter(success: true, result: "win");
        int defeated = _device.RecordBossDefeated(id);
        _setUserProperty(AnalyticsEventIds.UserProperties.BossesDefeated, defeated.ToString());
        Milestone(AnalyticsEventIds.Milestones.FirstBossWin);
        if (defeated >= AnalyticsEventIds.TotalBossCount)
            Milestone(AnalyticsEventIds.Milestones.AllBossesDefeated);
    }

    private void EndBossEncounter(bool success, string result)
    {
        if (_activeBossId == null)
            return;
        string id = _activeBossId;
        _activeBossId = null;
        Emit(AnalyticsEventIds.LevelEnd,
            AnalyticsParam.Of(P.LevelName, id),
            AnalyticsParam.Of(P.Success, success),
            AnalyticsParam.Of(P.Result, result),
            AnalyticsParam.Of(P.AttemptNumber, _bossAttempt),
            AnalyticsParam.Of(P.DurationSeconds, Seconds(_bossStartedAt, _realtime())));
    }

    private void HandlePlayerDied()
    {
        string cause = _activeBossId != null ? "boss:" + _activeBossId : "combat";
        Emit(AnalyticsEventIds.PlayerDeath, AnalyticsParam.Of(P.Cause, cause));
        EndBossEncounter(success: false, result: "death");
    }

    // ------------------------------------------------------------------ economy

    private void HandleGoldEarned(int amount, string source)
    {
        if (IsRestoring || amount <= 0)
            return;
        Emit(AnalyticsEventIds.EarnVirtualCurrency,
            AnalyticsParam.Of(P.VirtualCurrencyName, Gold),
            AnalyticsParam.Of(P.Value, amount),
            AnalyticsParam.Of(P.Source, Safe(source)));
    }

    private void HandleGoldSpent(int amount, string sink, string itemId)
    {
        if (IsRestoring || amount <= 0)
            return;
        Emit(AnalyticsEventIds.SpendVirtualCurrency,
            AnalyticsParam.Of(P.VirtualCurrencyName, Gold),
            AnalyticsParam.Of(P.Value, amount),
            AnalyticsParam.Of(P.Source, Safe(sink)),
            AnalyticsParam.Of(P.ItemName, Safe(itemId)));
    }

    private void HandleItemPurchased(string itemId, int quantity, string shopId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.ShopPurchase,
            AnalyticsParam.Of(P.ItemId, Safe(itemId)), AnalyticsParam.Of(P.Quantity, quantity), AnalyticsParam.Of(P.ShopId, Safe(shopId)));
        FeatureUsed(AnalyticsEventIds.Features.Shop);
    }

    private void HandleItemSold(string itemId, int quantity, int totalValue, string shopId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.ShopSell,
            AnalyticsParam.Of(P.ItemId, Safe(itemId)), AnalyticsParam.Of(P.Quantity, quantity),
            AnalyticsParam.Of(P.Value, totalValue), AnalyticsParam.Of(P.ShopId, Safe(shopId)));
        FeatureUsed(AnalyticsEventIds.Features.Shop);
    }

    private void HandleItemCrafted(string itemId, int quantity, string station)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.CraftItem,
            AnalyticsParam.Of(P.ItemId, Safe(itemId)), AnalyticsParam.Of(P.Quantity, quantity), AnalyticsParam.Of(P.Station, Safe(station)));
        FeatureUsed(AnalyticsEventIds.Features.Crafting);
    }

    private void HandleResourceGathered(string resourceId, int quantity, string areaId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.ResourceGather, AnalyticsParam.Of(P.ItemId, Safe(resourceId)), AnalyticsParam.Of(P.Quantity, quantity));
        FeatureUsed(AnalyticsEventIds.Features.Gathering);
    }

    // ------------------------------------------------------------------ features

    private void HandleFishCaught(string fishId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.FishCaught, AnalyticsParam.Of(P.FishId, Safe(fishId)));
        FeatureUsed(AnalyticsEventIds.Features.Fishing);
    }

    private void HandleCropHarvested(string plotId, string cropId, int quantity)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.CropHarvest, AnalyticsParam.Of(P.CropId, Safe(cropId)), AnalyticsParam.Of(P.Quantity, quantity));
        FeatureUsed(AnalyticsEventIds.Features.Farming);
    }

    private void HandleSkillLearned(string skillId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.SkillLearn, AnalyticsParam.Of(P.SkillId, Safe(skillId)));
        FeatureUsed(AnalyticsEventIds.Features.Skills);
    }

    private void HandleSkillEquipped(int slot, string skillId)
    {
        if (IsRestoring) return;
        Emit(AnalyticsEventIds.SkillEquip, AnalyticsParam.Of(P.SkillId, Safe(skillId)), AnalyticsParam.Of(P.Slot, slot));
    }

    // ------------------------------------------------------------------ technical

    private void HandleSaveSucceeded()
    {
        int slot = GameSessionManager.Instance != null ? GameSessionManager.Instance.Current.SlotId : 0;
        Emit(AnalyticsEventIds.GameSaved, AnalyticsParam.Of(P.SlotId, slot));
    }

    private void HandleOperationFailed(GameplaySessionOperationResult result, string message)
    {
        string name = result switch
        {
            GameplaySessionOperationResult.WriteFailed => AnalyticsEventIds.SaveFailed,
            GameplaySessionOperationResult.ReadFailed
                or GameplaySessionOperationResult.SlotNotValid
                or GameplaySessionOperationResult.TransitionFailed => AnalyticsEventIds.LoadFailed,
            _ => null // AlreadyBusy/NoActiveSession/InvalidSlot are UI guards, not failures.
        };
        if (name != null)
            Emit(name, AnalyticsParam.Of(P.Reason, result.ToString().ToLowerInvariant()));
    }
}
