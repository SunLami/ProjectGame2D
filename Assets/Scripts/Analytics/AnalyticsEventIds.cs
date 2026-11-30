using System.Collections.Generic;

/// <summary>
/// D-125 tracking plan v2: the only place analytics event, parameter and user-property names are
/// written. GA4 recommended names are used where GA4 has one (tutorial_begin, level_up,
/// level_start/level_end, earn/spend_virtual_currency) so built-in reports work. Gameplay code never
/// references these -- only AnalyticsEventBridge/AnalyticsManager/AnalyticsContext do.
/// Every name must pass AnalyticsEventValidator (checked by AnalyticsCoreTests). The full plan with
/// the UA question each event answers lives in Documentation/DevelopmentPlan/AnalyticsTracking.md.
/// </summary>
public static class AnalyticsEventIds
{
    public const int TotalBossCount = 3; // Earth, Water, Wind (D-121); bump with new arenas.

    // ---- Session / retention ----
    public const string SessionBegin = "session_begin";
    public const string GameQuit = "game_quit";
    public const string SceneEnter = "scene_enter";
    public const string GameStart = "game_start";

    // ---- FTUE ----
    public const string TutorialBegin = "tutorial_begin";      // GA4 recommended
    public const string TutorialStep = "tutorial_step";
    public const string TutorialComplete = "tutorial_complete"; // GA4 recommended

    // ---- Progression ----
    public const string QuestAccept = "quest_accept";
    public const string QuestComplete = "quest_complete";
    public const string QuestAbandon = "quest_abandon";
    public const string MainQuestUnlock = "main_quest_unlock";
    public const string AreaEnter = "area_enter";
    public const string LevelUp = "level_up";                   // GA4 recommended
    public const string MilestoneReached = "milestone_reached";

    // ---- Difficulty ----
    public const string LevelStart = "level_start";             // GA4 recommended (boss fight)
    public const string LevelEnd = "level_end";                 // GA4 recommended (boss fight)
    public const string PlayerDeath = "player_death";

    // ---- Economy ----
    public const string EarnVirtualCurrency = "earn_virtual_currency";   // GA4 recommended
    public const string SpendVirtualCurrency = "spend_virtual_currency"; // GA4 recommended
    public const string ShopPurchase = "shop_purchase";
    public const string ShopSell = "shop_sell";
    public const string CraftItem = "craft_item";
    public const string ResourceGather = "resource_gather";

    // ---- Feature engagement ----
    public const string FeatureFirstUse = "feature_first_use";
    public const string FishCaught = "fish_caught";
    public const string CropHarvest = "crop_harvest";
    public const string SkillLearn = "skill_learn";
    public const string SkillEquip = "skill_equip";

    // ---- Technical ----
    public const string SceneLoadTime = "scene_load_time";
    public const string GameSaved = "game_saved";
    public const string SaveFailed = "save_failed";
    public const string LoadFailed = "load_failed";
    public const string PerformanceSample = "performance_sample";

    public static readonly IReadOnlyList<string> AllEvents = new[]
    {
        SessionBegin, GameQuit, SceneEnter, GameStart,
        TutorialBegin, TutorialStep, TutorialComplete,
        QuestAccept, QuestComplete, QuestAbandon, MainQuestUnlock, AreaEnter, LevelUp, MilestoneReached,
        LevelStart, LevelEnd, PlayerDeath,
        EarnVirtualCurrency, SpendVirtualCurrency, ShopPurchase, ShopSell, CraftItem, ResourceGather,
        FeatureFirstUse, FishCaught, CropHarvest, SkillLearn, SkillEquip,
        SceneLoadTime, GameSaved, SaveFailed, LoadFailed, PerformanceSample
    };

    public static class Params
    {
        // Context attached to every event by AnalyticsContext.
        public const string PlayerLevel = "player_level";
        public const string TotalPlayMinutes = "total_play_minutes";
        public const string SessionCount = "session_count"; // "session_number" is reserved by GA4
        public const string DaysSinceInstall = "days_since_install";
        public const string SceneName = "scene_name";
        public const string AreaId = "area_id";
        public const string MainQuestStage = "main_quest_stage";
        public const string BuildVersion = "build_version";
        public const string Store = "store";

        // Event-specific.
        public const string FirstLaunch = "first_launch";
        public const string HoursSinceLastSession = "hours_since_last_session";
        public const string SessionMinutes = "session_minutes";
        public const string LastActivity = "last_activity";
        public const string SessionKind = "session_kind";
        public const string SlotId = "slot_id";
        public const string StepId = "step_id";
        public const string StepIndex = "step_index";
        public const string SecondsOnStep = "seconds_on_step";
        public const string QuestId = "quest_id";
        public const string QuestType = "quest_type";
        public const string MinutesSinceAccept = "minutes_since_accept";
        public const string Level = "level";
        public const string Character = "character";
        public const string Milestone = "milestone";
        public const string LevelName = "level_name";
        public const string Success = "success";
        public const string Result = "result";
        public const string AttemptNumber = "attempt_number";
        public const string DurationSeconds = "duration_seconds";
        public const string Cause = "cause";
        public const string VirtualCurrencyName = "virtual_currency_name";
        public const string Value = "value";
        public const string Source = "source";
        public const string ItemName = "item_name";
        public const string ItemId = "item_id";
        public const string Quantity = "quantity";
        public const string ShopId = "shop_id";
        public const string Station = "station";
        public const string Feature = "feature";
        public const string FishId = "fish_id";
        public const string CropId = "crop_id";
        public const string SkillId = "skill_id";
        public const string Slot = "slot";
        public const string LoadMs = "load_ms";
        public const string Reason = "reason";
        public const string FpsBucket = "fps_bucket";
        public const string AvgFps = "avg_fps";

        public static readonly IReadOnlyList<string> Context = new[]
        {
            PlayerLevel, TotalPlayMinutes, SessionCount, DaysSinceInstall, SceneName, AreaId,
            MainQuestStage, BuildVersion, Store
        };

        public static readonly IReadOnlyList<string> All = new[]
        {
            PlayerLevel, TotalPlayMinutes, SessionCount, DaysSinceInstall, SceneName, AreaId, MainQuestStage,
            BuildVersion, Store, FirstLaunch, HoursSinceLastSession, SessionMinutes, LastActivity, SessionKind,
            SlotId, StepId, StepIndex, SecondsOnStep, QuestId, QuestType, MinutesSinceAccept, Level, Character,
            Milestone, LevelName, Success, Result, AttemptNumber, DurationSeconds, Cause, VirtualCurrencyName,
            Value, Source, ItemName, ItemId, Quantity, ShopId, Station, Feature, FishId, CropId, SkillId, Slot,
            LoadMs, Reason, FpsBucket, AvgFps
        };
    }

    public static class UserProperties
    {
        public const string Platform = "platform";
        public const string GameVersion = "game_version";
        public const string Store = "store";
        public const string InstallDate = "install_date";
        public const string InstallCohortWeek = "install_cohort_week";
        public const string AcquisitionSource = "acquisition_source";
        public const string AcquisitionCampaign = "acquisition_campaign";
        public const string PlayerLevel = "player_level";
        public const string HighestLevel = "highest_level";
        public const string BossesDefeated = "bosses_defeated";
        public const string SessionKind = "session_kind";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Platform, GameVersion, Store, InstallDate, InstallCohortWeek, AcquisitionSource,
            AcquisitionCampaign, PlayerLevel, HighestLevel, BossesDefeated, SessionKind
        };
    }

    public static class Milestones
    {
        public const string TutorialDone = "tutorial_done";
        public const string FirstQuestComplete = "first_quest_complete";
        public const string MainQuestUnlocked = "main_quest_unlocked";
        public const string FirstBossWin = "first_boss_win";
        public const string AllBossesDefeated = "all_bosses_defeated";
        public const string Level5 = "level_5";
        public const string Level10 = "level_10";
        public const string Level20 = "level_20";
        public const string Level30 = "level_30";
    }

    public static class Features
    {
        public const string Fishing = "fishing";
        public const string Farming = "farming";
        public const string Crafting = "crafting";
        public const string Shop = "shop";
        public const string Skills = "skills";
        public const string BossFight = "boss_fight";
        public const string Gathering = "gathering";
    }
}
