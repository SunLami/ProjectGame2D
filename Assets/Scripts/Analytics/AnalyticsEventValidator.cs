using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>
/// GA4 Measurement Protocol limits (D-125). Invalid events are dropped by the service with a
/// warning instead of being sent and silently discarded by Google.
/// </summary>
public static class AnalyticsEventValidator
{
    public const int MaxNameLength = 40;
    public const int MaxParamsPerEvent = 25;
    public const int MaxStringValueLength = 100;
    public const int MaxUserPropertyNameLength = 24;
    public const int MaxUserPropertyValueLength = 36;

    private static readonly Regex NamePattern = new("^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private static readonly string[] ReservedPrefixes = { "google_", "ga_", "firebase_" };

    private static readonly HashSet<string> ReservedEventNames = new()
    {
        "ad_activeview", "ad_click", "ad_exposure", "ad_query", "ad_reward", "adunit_exposure",
        "app_background", "app_clear_data", "app_exception", "app_remove", "app_store_refund",
        "app_store_subscription_cancel", "app_store_subscription_convert", "app_store_subscription_renew",
        "app_update", "app_upgrade", "dynamic_link_app_open", "dynamic_link_app_update",
        "dynamic_link_first_open", "error", "first_open", "first_visit", "in_app_purchase",
        "notification_dismiss", "notification_foreground", "notification_open", "notification_receive",
        "os_update", "session_start", "session_start_with_rollout", "user_engagement"
    };

    /// <summary>Parameter names GA4 reserves for its own dimensions (custom definitions refuse them).</summary>
    private static readonly HashSet<string> Ga4ReservedParams = new()
    {
        "session_number", "ga_session_id", "ga_session_number", "firebase_conversion"
    };

    /// <summary>Parameter names the GA4 service adds itself; callers must not use them.</summary>
    private static readonly HashSet<string> ServiceOwnedParams = new()
    {
        "session_id", "engagement_time_msec", "debug_mode"
    };

    public static bool IsValidName(string name, int maxLength = MaxNameLength) =>
        !string.IsNullOrEmpty(name) && name.Length <= maxLength && NamePattern.IsMatch(name) && !HasReservedPrefix(name);

    public static bool IsReservedEventName(string name) => name != null && ReservedEventNames.Contains(name);

    /// <summary>Returns null when valid, otherwise a human-readable reason.</summary>
    public static string Validate(AnalyticsEvent analyticsEvent)
    {
        if (analyticsEvent == null)
            return "Event is null.";
        if (!IsValidName(analyticsEvent.Name))
            return $"Invalid event name '{analyticsEvent.Name}'.";
        if (IsReservedEventName(analyticsEvent.Name))
            return $"Event name '{analyticsEvent.Name}' is reserved by GA4.";
        if (analyticsEvent.Parameters.Count > MaxParamsPerEvent - ServiceOwnedParams.Count)
            return $"Event '{analyticsEvent.Name}' has too many parameters.";

        var seen = new HashSet<string>();
        foreach (AnalyticsParam p in analyticsEvent.Parameters)
        {
            if (!IsValidName(p.Key))
                return $"Invalid parameter name '{p.Key}' on '{analyticsEvent.Name}'.";
            if (Ga4ReservedParams.Contains(p.Key))
                return $"Parameter '{p.Key}' is reserved by GA4.";
            if (ServiceOwnedParams.Contains(p.Key))
                return $"Parameter '{p.Key}' is set by the analytics service.";
            if (!seen.Add(p.Key))
                return $"Duplicate parameter '{p.Key}' on '{analyticsEvent.Name}'.";
            if (!p.IsNumber && p.StringValue.Length > MaxStringValueLength)
                return $"Parameter '{p.Key}' on '{analyticsEvent.Name}' exceeds {MaxStringValueLength} characters.";
        }
        return null;
    }

    public static string ValidateUserProperty(string key, string value)
    {
        if (!IsValidName(key, MaxUserPropertyNameLength))
            return $"Invalid user property name '{key}'.";
        if (value != null && value.Length > MaxUserPropertyValueLength)
            return $"User property '{key}' exceeds {MaxUserPropertyValueLength} characters.";
        return null;
    }

    private static bool HasReservedPrefix(string name)
    {
        foreach (string prefix in ReservedPrefixes)
            if (name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
