using System.Collections.Generic;
using UnityEngine.SceneManagement;

/// <summary>
/// D-125 v2: the context every analytics event carries, so UA can segment any event by progress,
/// cohort and location without joining tables. Values the event already set win.
/// </summary>
public sealed class AnalyticsContext
{
    private readonly AnalyticsDeviceState _device;
    private readonly string _buildVersion;
    private readonly string _store;
    private int _mainQuestStage = -1;

    public AnalyticsContext(AnalyticsDeviceState device, string buildVersion, string store)
    {
        _device = device;
        _buildVersion = buildVersion;
        _store = store;
    }

    /// <summary>Last area the player entered (AreaTriggerZone); set by the bridge.</summary>
    public string CurrentAreaId { get; set; } = string.Empty;

    /// <summary>Recomputed by the bridge when a quest completes or the session changes.</summary>
    public void RefreshMainQuestStage()
    {
        _mainQuestStage = -1;
        QuestManager quests = QuestManager.Instance;
        if (quests == null || quests.Catalog is not QuestCatalog catalog)
            return;

        int completed = 0;
        foreach (QuestDefinition quest in catalog.AllQuests)
            if (quest != null && quest.IsMainQuest && quests.GetStatus(quest.QuestId) == QuestStatus.Completed)
                completed++;
        _mainQuestStage = completed;
    }

    public List<AnalyticsParam> BuildContextParams()
    {
        var context = new List<AnalyticsParam>(AnalyticsEventIds.Params.Context.Count);
        PlayerStat player = PlayerStat.Instance;
        if (player != null)
            context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.PlayerLevel, player.Level));

        GameSessionManager session = GameSessionManager.Instance;
        if (session != null && session.HasActiveSession)
            context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.TotalPlayMinutes, session.GetTotalPlayTimeSeconds() / 60));

        context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.SessionCount, _device.SessionNumber));
        context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.DaysSinceInstall, _device.DaysSinceInstall));
        context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.SceneName, SceneManager.GetActiveScene().name));
        if (!string.IsNullOrEmpty(CurrentAreaId))
            context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.AreaId, CurrentAreaId));
        if (_mainQuestStage >= 0)
            context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.MainQuestStage, _mainQuestStage));
        context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.BuildVersion, _buildVersion));
        context.Add(AnalyticsParam.Of(AnalyticsEventIds.Params.Store, _store));
        return context;
    }

    public AnalyticsEvent Append(AnalyticsEvent analyticsEvent) => Merge(analyticsEvent, BuildContextParams());

    /// <summary>Pure merge: event params first, then context params whose key the event did not set.</summary>
    public static AnalyticsEvent Merge(AnalyticsEvent analyticsEvent, IReadOnlyList<AnalyticsParam> context)
    {
        var merged = new List<AnalyticsParam>(analyticsEvent.Parameters.Count + context.Count);
        var keys = new HashSet<string>();
        foreach (AnalyticsParam p in analyticsEvent.Parameters)
            if (keys.Add(p.Key))
                merged.Add(p);
        foreach (AnalyticsParam p in context)
            if (keys.Add(p.Key))
                merged.Add(p);
        return new AnalyticsEvent(analyticsEvent.Name, merged.ToArray());
    }
}
