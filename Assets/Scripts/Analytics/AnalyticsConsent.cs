using System;
using UnityEngine;

public enum AnalyticsConsentState
{
    Unknown = -1,
    Denied = 0,
    Granted = 1
}

/// <summary>Device-level analytics consent and anonymous client id (PlayerPrefs, never in a save slot).</summary>
public static class AnalyticsConsent
{
    private const string ConsentKey = "Analytics_Consent";
    private const string ClientIdKey = "Analytics_ClientId";

    public static AnalyticsConsentState State
    {
        get
        {
            int value = PlayerPrefs.GetInt(ConsentKey, (int)AnalyticsConsentState.Unknown);
            return Enum.IsDefined(typeof(AnalyticsConsentState), value) ? (AnalyticsConsentState)value : AnalyticsConsentState.Unknown;
        }
    }

    public static void Set(bool granted)
    {
        PlayerPrefs.SetInt(ConsentKey, granted ? (int)AnalyticsConsentState.Granted : (int)AnalyticsConsentState.Denied);
        if (!granted)
            PlayerPrefs.DeleteKey(ClientIdKey); // a later opt-in starts a new anonymous identity
        PlayerPrefs.Save();
    }

    /// <summary>Random, anonymous, stable per device until consent is revoked.</summary>
    public static string GetOrCreateClientId()
    {
        string id = PlayerPrefs.GetString(ClientIdKey, string.Empty);
        if (!string.IsNullOrEmpty(id))
            return id;

        id = $"{(uint)Guid.NewGuid().GetHashCode()}.{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        PlayerPrefs.SetString(ClientIdKey, id);
        PlayerPrefs.Save();
        return id;
    }
}
