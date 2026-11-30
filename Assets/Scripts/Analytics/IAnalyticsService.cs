/// <summary>
/// D-125 provider boundary. Implementations must never throw into gameplay and must tolerate
/// being called with no network.
/// </summary>
public interface IAnalyticsService
{
    void Track(AnalyticsEvent analyticsEvent);
    void SetUserProperty(string key, string value);

    /// <summary>Called every frame by AnalyticsManager with unscaled delta time.</summary>
    void Tick(float unscaledDeltaTime);

    /// <summary>Persist anything pending (application pause/quit).</summary>
    void Shutdown();

    /// <summary>Remove anything stored locally (consent revoked).</summary>
    void ClearPendingData();
}

public sealed class NullAnalyticsService : IAnalyticsService
{
    public static readonly NullAnalyticsService Instance = new();
    public void Track(AnalyticsEvent analyticsEvent) { }
    public void SetUserProperty(string key, string value) { }
    public void Tick(float unscaledDeltaTime) { }
    public void Shutdown() { }
    public void ClearPendingData() { }
}

/// <summary>Editor default: validates and logs, sends nothing.</summary>
public sealed class DebugLogAnalyticsService : IAnalyticsService
{
    public void Track(AnalyticsEvent analyticsEvent)
    {
        string error = AnalyticsEventValidator.Validate(analyticsEvent);
        if (error != null)
            UnityEngine.Debug.LogWarning($"[Analytics] Dropped invalid event: {error}");
        else
            UnityEngine.Debug.Log($"[Analytics] {analyticsEvent}");
    }

    public void SetUserProperty(string key, string value)
    {
        string error = AnalyticsEventValidator.ValidateUserProperty(key, value);
        if (error != null)
            UnityEngine.Debug.LogWarning($"[Analytics] Dropped invalid user property: {error}");
        else
            UnityEngine.Debug.Log($"[Analytics] user_property {key}={value}");
    }

    public void Tick(float unscaledDeltaTime) { }
    public void Shutdown() { }
    public void ClearPendingData() { }
}
