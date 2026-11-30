using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Key/value persistence for device-level analytics counters (PlayerPrefs in game, memory in tests).</summary>
public interface IAnalyticsKeyValueStore
{
    int GetInt(string key, int fallback);
    void SetInt(string key, int value);
    string GetString(string key, string fallback);
    void SetString(string key, string value);
    void Save();
}

public sealed class PlayerPrefsAnalyticsStore : IAnalyticsKeyValueStore
{
    public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
    public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
    public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);
    public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
    public void Save() => PlayerPrefs.Save();
}

public sealed class InMemoryAnalyticsStore : IAnalyticsKeyValueStore
{
    private readonly Dictionary<string, int> _ints = new();
    private readonly Dictionary<string, string> _strings = new();
    public int GetInt(string key, int fallback) => _ints.TryGetValue(key, out int v) ? v : fallback;
    public void SetInt(string key, int value) => _ints[key] = value;
    public string GetString(string key, string fallback) => _strings.TryGetValue(key, out string v) ? v : fallback;
    public void SetString(string key, string value) => _strings[key] = value;
    public void Save() { }
}

/// <summary>
/// D-125 device-level analytics state: install date, session count, first-touch acquisition,
/// one-shot milestones/features, boss attempts and defeats. Device-level on purpose: GA4 counts
/// users per client_id (device), not per save slot. Never part of a save slot.
/// </summary>
public sealed class AnalyticsDeviceState
{
    private const string Prefix = "Analytics_";
    private readonly IAnalyticsKeyValueStore _store;
    private readonly Func<DateTime> _utcNow;

    public AnalyticsDeviceState(IAnalyticsKeyValueStore store, Func<DateTime> utcNow = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public int SessionNumber => _store.GetInt(Prefix + "SessionCount", 0);
    public bool IsFirstSession => SessionNumber <= 1;

    public DateTime InstallDateUtc
    {
        get
        {
            long unix = long.TryParse(_store.GetString(Prefix + "InstallUnix", string.Empty), out long v) ? v : 0;
            return unix > 0 ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : _utcNow();
        }
    }

    public int DaysSinceInstall => Math.Max(0, (int)(_utcNow().Date - InstallDateUtc.Date).TotalDays);
    public string InstallDate => InstallDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public string InstallCohortWeek
    {
        get
        {
            DateTime d = InstallDateUtc;
            int week = ISOWeek.GetWeekOfYear(d);
            return $"{ISOWeek.GetYear(d)}-W{week:00}";
        }
    }

    public string AcquisitionSource => _store.GetString(Prefix + "AcqSource", "unknown");
    public string AcquisitionCampaign => _store.GetString(Prefix + "AcqCampaign", "none");

    /// <summary>Counts a new session; returns hours since the previous one ended (-1 on first launch).</summary>
    public double BeginSession()
    {
        DateTime now = _utcNow();
        if (string.IsNullOrEmpty(_store.GetString(Prefix + "InstallUnix", string.Empty)))
            _store.SetString(Prefix + "InstallUnix", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));

        _store.SetInt(Prefix + "SessionCount", SessionNumber + 1);

        double hours = -1;
        if (long.TryParse(_store.GetString(Prefix + "LastActiveUnix", string.Empty), out long lastUnix) && lastUnix > 0)
            hours = Math.Max(0, (new DateTimeOffset(now).ToUnixTimeSeconds() - lastUnix) / 3600.0);
        MarkActive();
        return hours;
    }

    /// <summary>Updated at quit and periodically, so a crash still gives a usable gap.</summary>
    public void MarkActive()
    {
        _store.SetString(Prefix + "LastActiveUnix", new DateTimeOffset(_utcNow()).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        _store.Save();
    }

    /// <summary>First-touch attribution: only the first non-empty source/campaign is kept.</summary>
    public void RecordAcquisition(string source, string campaign)
    {
        if (!string.IsNullOrWhiteSpace(source) && _store.GetString(Prefix + "AcqSource", string.Empty).Length == 0)
            _store.SetString(Prefix + "AcqSource", Clip(source));
        if (!string.IsNullOrWhiteSpace(campaign) && _store.GetString(Prefix + "AcqCampaign", string.Empty).Length == 0)
            _store.SetString(Prefix + "AcqCampaign", Clip(campaign));
        _store.Save();
    }

    /// <summary>True only the first time a given one-shot key is claimed on this device.</summary>
    public bool TryClaimOnce(string kind, string id)
    {
        string key = $"{Prefix}{kind}_{id}";
        if (_store.GetInt(key, 0) == 1)
            return false;
        _store.SetInt(key, 1);
        _store.Save();
        return true;
    }

    public int NextBossAttempt(string bossId)
    {
        string key = $"{Prefix}BossAttempts_{bossId}";
        int next = _store.GetInt(key, 0) + 1;
        _store.SetInt(key, next);
        _store.Save();
        return next;
    }

    /// <summary>Records a distinct boss defeat; returns the number of distinct bosses defeated.</summary>
    public int RecordBossDefeated(string bossId)
    {
        if (TryClaimOnce("BossDefeated", bossId))
            _store.SetInt(Prefix + "BossesDefeated", BossesDefeated + 1);
        _store.Save();
        return BossesDefeated;
    }

    public int BossesDefeated => _store.GetInt(Prefix + "BossesDefeated", 0);

    public int RecordLevel(int level)
    {
        int highest = Math.Max(level, _store.GetInt(Prefix + "HighestLevel", 0));
        _store.SetInt(Prefix + "HighestLevel", highest);
        return highest;
    }

    public int HighestLevel => _store.GetInt(Prefix + "HighestLevel", 0);

    private static string Clip(string value)
    {
        value = value.Trim();
        return value.Length <= AnalyticsEventValidator.MaxUserPropertyValueLength
            ? value
            : value.Substring(0, AnalyticsEventValidator.MaxUserPropertyValueLength);
    }
}
