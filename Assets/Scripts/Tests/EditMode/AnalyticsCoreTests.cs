using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>D-125: catalog/validator rules and FirebaseGa4AnalyticsService queue/batch behaviour.</summary>
public sealed class AnalyticsCoreTests
{
    private sealed class FakeTransport : IAnalyticsTransport
    {
        public readonly List<(string url, string body, Action<AnalyticsSendResult, string> complete)> Requests = new();

        public void Post(string url, string jsonBody, Action<AnalyticsSendResult, string> onComplete) =>
            Requests.Add((url, jsonBody, onComplete));

        public void CompleteLast(AnalyticsSendResult result) => Requests[^1].complete(result, null);
    }

    private long _nowMicros;
    private FakeTransport _transport;
    private InMemoryAnalyticsQueueStore _store;

    [SetUp]
    public void SetUp()
    {
        _nowMicros = 1_800_000_000L * 1_000_000;
        _transport = new FakeTransport();
        _store = new InMemoryAnalyticsQueueStore();
    }

    private FirebaseGa4AnalyticsService CreateService(bool debugMode = false, int maxQueued = 1000) =>
        new("G-TEST123", "secret", "client.1", 42, _transport, _store, () => _nowMicros,
            debugMode, useValidationEndpoint: false, flushIntervalSeconds: 10f, maxQueuedEvents: maxQueued);

    private static AnalyticsEvent Area(string id) =>
        new(AnalyticsEventIds.AreaEnter, AnalyticsParam.Of(AnalyticsEventIds.Params.AreaId, id));

    private static int CountOccurrences(string text, string token)
    {
        int count = 0, index = 0;
        while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += token.Length;
        }
        return count;
    }

    // ---- Catalog / validator ----

    [Test]
    public void Catalog_AllNamesAreValidUniqueAndNotReserved()
    {
        var events = new HashSet<string>();
        foreach (string name in AnalyticsEventIds.AllEvents)
        {
            Assert.IsTrue(events.Add(name), $"Duplicate event '{name}'.");
            Assert.IsTrue(AnalyticsEventValidator.IsValidName(name), $"Invalid event name '{name}'.");
            Assert.IsFalse(AnalyticsEventValidator.IsReservedEventName(name), $"Reserved event name '{name}'.");
        }

        var parameters = new HashSet<string>();
        foreach (string name in AnalyticsEventIds.Params.All)
        {
            Assert.IsTrue(parameters.Add(name), $"Duplicate param '{name}'.");
            Assert.IsTrue(AnalyticsEventValidator.IsValidName(name), $"Invalid param name '{name}'.");
            Assert.IsNull(AnalyticsEventValidator.Validate(new AnalyticsEvent("x_event", AnalyticsParam.Of(name, 1))),
                $"Catalog param '{name}' must not be reserved.");
        }

        foreach (string name in AnalyticsEventIds.UserProperties.All)
            Assert.IsNull(AnalyticsEventValidator.ValidateUserProperty(name, "x"));
    }

    [TestCase("session_start")]
    [TestCase("first_open")]
    [TestCase("google_custom")]
    [TestCase("1starts_with_digit")]
    [TestCase("has-dash")]
    [TestCase("this_event_name_is_definitely_longer_than_forty")]
    public void Validator_RejectsBadEventNames(string name)
    {
        Assert.IsNotNull(AnalyticsEventValidator.Validate(new AnalyticsEvent(name)));
    }

    [Test]
    public void Validator_RejectsServiceOwnedDuplicateAndLongParams()
    {
        Assert.IsNotNull(AnalyticsEventValidator.Validate(new AnalyticsEvent("x_event", AnalyticsParam.Of("session_id", 1))));
        Assert.IsNotNull(AnalyticsEventValidator.Validate(new AnalyticsEvent("x_event", AnalyticsParam.Of("session_number", 1))),
            "GA4 refuses session_number as a custom definition (found while registering metrics).");
        Assert.IsNotNull(AnalyticsEventValidator.Validate(new AnalyticsEvent("x_event", AnalyticsParam.Of("a", 1), AnalyticsParam.Of("a", 2))));
        Assert.IsNotNull(AnalyticsEventValidator.Validate(new AnalyticsEvent("x_event", AnalyticsParam.Of("a", new string('x', 101)))));
        Assert.IsNull(AnalyticsEventValidator.Validate(Area("area.tutorial")));
    }

    // ---- GA4 service ----

    [Test]
    public void Track_ThenTick_PostsOneBatchWithSessionAndEngagement()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        service.SetUserProperty(AnalyticsEventIds.UserProperties.Platform, "macos");
        _nowMicros += 2_000_000;
        service.Track(Area("area.tutorial"));

        service.Tick(9f);
        Assert.AreEqual(0, _transport.Requests.Count, "Must wait for the flush interval.");
        service.Tick(2f);

        Assert.AreEqual(1, _transport.Requests.Count);
        string url = _transport.Requests[0].url;
        string body = _transport.Requests[0].body;
        StringAssert.StartsWith("https://www.google-analytics.com/mp/collect?measurement_id=G-TEST123&api_secret=secret", url);
        StringAssert.Contains("\"client_id\":\"client.1\"", body);
        StringAssert.Contains("\"name\":\"area_enter\"", body);
        StringAssert.Contains("\"area_id\":\"area.tutorial\"", body);
        StringAssert.Contains("\"session_id\":42", body);
        StringAssert.Contains("\"engagement_time_msec\":2000", body);
        StringAssert.Contains("\"platform\":{\"value\":\"macos\"}", body);
        StringAssert.DoesNotContain("debug_mode", body);
    }

    [Test]
    public void DebugMode_AddsDebugModeParam()
    {
        FirebaseGa4AnalyticsService service = CreateService(debugMode: true);
        service.Track(Area("a"));
        service.Flush();
        StringAssert.Contains("\"debug_mode\":true", _transport.Requests[0].body);
    }

    [Test]
    public void Success_RemovesBatch_RetryLater_KeepsIt_Rejected_DropsIt()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        service.Track(Area("a"));

        service.Flush();
        _transport.CompleteLast(AnalyticsSendResult.RetryLater);
        Assert.AreEqual(1, service.QueuedCount, "Offline: keep the event.");

        service.Flush();
        _transport.CompleteLast(AnalyticsSendResult.Rejected);
        Assert.AreEqual(0, service.QueuedCount, "4xx: drop the bad batch.");

        service.Track(Area("b"));
        service.Flush();
        _transport.CompleteLast(AnalyticsSendResult.Success);
        Assert.AreEqual(0, service.QueuedCount);
    }

    [Test]
    public void Flush_SendsAtMost25EventsPerRequest_AndOneRequestInFlight()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        for (int i = 0; i < 30; i++)
            service.Track(Area($"a{i}"));

        service.Flush();
        service.Flush(); // ignored: already in flight
        Assert.AreEqual(1, _transport.Requests.Count);
        Assert.AreEqual(25, CountOccurrences(_transport.Requests[0].body, "\"name\":"));

        _transport.CompleteLast(AnalyticsSendResult.Success);
        Assert.AreEqual(5, service.QueuedCount);
        service.Tick(0f); // remaining events flush immediately
        Assert.AreEqual(2, _transport.Requests.Count);
        Assert.AreEqual(5, CountOccurrences(_transport.Requests[1].body, "\"name\":"));
    }

    [Test]
    public void Flush_SplitsEventsOutsideTheTimestampWindow()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        service.Track(Area("early"));
        _nowMicros += FirebaseGa4AnalyticsService.BatchWindowMicros + 1;
        service.Track(Area("late"));

        service.Flush();

        StringAssert.Contains("early", _transport.Requests[0].body);
        StringAssert.DoesNotContain("late", _transport.Requests[0].body);
    }

    [Test]
    public void QueuedEvents_SurviveRestart_AndExpiredOnesAreDropped()
    {
        FirebaseGa4AnalyticsService first = CreateService();
        first.Track(Area("persisted"));
        first.Shutdown();

        FirebaseGa4AnalyticsService restarted = CreateService();
        Assert.AreEqual(1, restarted.QueuedCount);

        _nowMicros += FirebaseGa4AnalyticsService.MaxEventAgeMicros + 1;
        FirebaseGa4AnalyticsService muchLater = CreateService();
        Assert.AreEqual(0, muchLater.QueuedCount, "GA4 rejects events older than 72 hours.");
    }

    [Test]
    public void Queue_IsCapped_OldestDroppedFirst()
    {
        FirebaseGa4AnalyticsService service = CreateService(maxQueued: 25);
        for (int i = 0; i < 30; i++)
            service.Track(Area($"a{i:00}"));

        Assert.AreEqual(25, service.QueuedCount);
        service.Flush();
        StringAssert.DoesNotContain("\"a04\"", _transport.Requests[0].body);
        StringAssert.Contains("\"a05\"", _transport.Requests[0].body);
    }

    [Test]
    public void ClearPendingData_EmptiesMemoryAndStore()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        service.Track(Area("a"));
        service.Shutdown();

        service.ClearPendingData();

        Assert.AreEqual(0, service.QueuedCount);
        Assert.AreEqual(0, _store.Load().Count);
    }

    [Test]
    public void InvalidEvent_IsDroppedWithWarning()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Dropped invalid event"));

        service.Track(new AnalyticsEvent("session_start"));

        Assert.AreEqual(0, service.QueuedCount);
    }

    [Test]
    public void StringValues_AreJsonEscaped()
    {
        FirebaseGa4AnalyticsService service = CreateService();
        service.Track(Area("quote\"back\\slash"));
        service.Flush();
        StringAssert.Contains("\"area_id\":\"quote\\\"back\\\\slash\"", _transport.Requests[0].body);
    }
}

/// <summary>D-125 v2: context merge, device-level cohort state, acquisition parsing.</summary>
public sealed class AnalyticsV2EditModeTests
{
    private DateTime _now = new(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);

    private AnalyticsDeviceState CreateDevice(InMemoryAnalyticsStore store) => new(store, () => _now);

    [Test]
    public void ContextMerge_EventValuesWin_AndContextIsAppended()
    {
        var analyticsEvent = new AnalyticsEvent("x_event",
            AnalyticsParam.Of(AnalyticsEventIds.Params.SceneName, "FromEvent"));
        var context = new List<AnalyticsParam>
        {
            AnalyticsParam.Of(AnalyticsEventIds.Params.SceneName, "FromContext"),
            AnalyticsParam.Of(AnalyticsEventIds.Params.PlayerLevel, 7)
        };

        AnalyticsEvent merged = AnalyticsContext.Merge(analyticsEvent, context);

        Assert.AreEqual(2, merged.Parameters.Count);
        Assert.AreEqual("FromEvent", merged.Parameters[0].StringValue);
        Assert.AreEqual(7d, merged.Parameters[1].NumberValue);
    }

    [Test]
    public void LargestEvent_WithFullContext_StaysWithinGa4ParamLimit()
    {
        var context = new List<AnalyticsParam>();
        foreach (string key in AnalyticsEventIds.Params.Context)
            context.Add(AnalyticsParam.Of(key, 1));
        var levelEnd = new AnalyticsEvent(AnalyticsEventIds.LevelEnd,
            AnalyticsParam.Of(AnalyticsEventIds.Params.LevelName, "boss.earth_golem"),
            AnalyticsParam.Of(AnalyticsEventIds.Params.Success, false),
            AnalyticsParam.Of(AnalyticsEventIds.Params.Result, "death"),
            AnalyticsParam.Of(AnalyticsEventIds.Params.AttemptNumber, 3),
            AnalyticsParam.Of(AnalyticsEventIds.Params.DurationSeconds, 95));

        Assert.IsNull(AnalyticsEventValidator.Validate(AnalyticsContext.Merge(levelEnd, context)));
    }

    [Test]
    public void DeviceState_CountsSessions_InstallCohort_AndGapBetweenSessions()
    {
        var store = new InMemoryAnalyticsStore();
        AnalyticsDeviceState device = CreateDevice(store);

        Assert.AreEqual(-1d, device.BeginSession(), "First launch has no previous session.");
        Assert.IsTrue(device.IsFirstSession);
        Assert.AreEqual("2026-11-30", device.InstallDate);
        Assert.AreEqual("2026-W49", device.InstallCohortWeek);

        _now = _now.AddDays(1).AddHours(2);
        double gap = device.BeginSession();

        Assert.AreEqual(26d, gap, 0.01);
        Assert.AreEqual(2, device.SessionNumber);
        Assert.IsFalse(device.IsFirstSession);
        Assert.AreEqual(1, device.DaysSinceInstall);
        Assert.AreEqual("2026-11-30", device.InstallDate, "Install date never moves.");
    }

    [Test]
    public void DeviceState_OneShots_BossAttempts_AndDistinctDefeats()
    {
        AnalyticsDeviceState device = CreateDevice(new InMemoryAnalyticsStore());

        Assert.IsTrue(device.TryClaimOnce("Milestone", "first_boss_win"));
        Assert.IsFalse(device.TryClaimOnce("Milestone", "first_boss_win"));
        Assert.AreEqual(1, device.NextBossAttempt("boss.earth_golem"));
        Assert.AreEqual(2, device.NextBossAttempt("boss.earth_golem"));
        Assert.AreEqual(1, device.NextBossAttempt("boss.wind"));
        Assert.AreEqual(1, device.RecordBossDefeated("boss.earth_golem"));
        Assert.AreEqual(1, device.RecordBossDefeated("boss.earth_golem"), "Re-defeating counts once.");
        Assert.AreEqual(2, device.RecordBossDefeated("boss.wind"));
        Assert.AreEqual(12, device.RecordLevel(12));
        Assert.AreEqual(12, device.RecordLevel(3), "Highest level never decreases.");
    }

    [Test]
    public void Acquisition_ParsesCommandLine_AndKeepsFirstTouch()
    {
        Assert.AreEqual(("youtube", "launch"), AnalyticsAcquisition.Parse(new[] { "Game.exe", "-utm_source=youtube", "--utm_campaign=launch" }));
        Assert.AreEqual(("tiktok", (string)null), AnalyticsAcquisition.Parse(new[] { "Game.exe", "-utm_source", "tiktok", "-batchmode" }));

        AnalyticsDeviceState device = CreateDevice(new InMemoryAnalyticsStore());
        Assert.AreEqual("unknown", device.AcquisitionSource);
        AnalyticsAcquisition.Capture(new[] { "-utm_source=youtube", "-utm_campaign=launch" }, device);
        AnalyticsAcquisition.Capture(new[] { "-utm_source=reddit" }, device);

        Assert.AreEqual("youtube", device.AcquisitionSource);
        Assert.AreEqual("launch", device.AcquisitionCampaign);
    }

    [TestCase(15, "lt_20")]
    [TestCase(29.9, "20_30")]
    [TestCase(44, "30_45")]
    [TestCase(59, "45_60")]
    [TestCase(144, "60_plus")]
    public void FpsBucket_Boundaries(double fps, string bucket)
    {
        Assert.AreEqual(bucket, AnalyticsManager.FpsBucket(fps));
    }
}
