using System;
using UnityEngine;

/// <summary>
/// D-125 application-scope service (self-bootstrapped like SettingsService/GameSessionManager, so
/// every scene -- MainMenu, MapNhat, MapDuy, boss arenas, DemoScene -- is tracked without per-scene
/// setup). Owns the active IAnalyticsService, the AnalyticsEventBridge, device-level state and the
/// context appended to every event.
///
/// Provider selection:
/// - Editor without SendFromEditor            → DebugLogAnalyticsService (logs only)
/// - not configured / disabled in builds      → NullAnalyticsService
/// - consent required and not granted         → NullAnalyticsService (nothing sent or queued)
/// - otherwise                                → FirebaseGa4AnalyticsService
/// </summary>
[DefaultExecutionOrder(-900)]
public sealed class AnalyticsManager : MonoBehaviour
{
    private const float PerformanceSampleSeconds = 300f;
    private const float MarkActiveSeconds = 60f;

    public static AnalyticsManager Instance { get; private set; }

    private AnalyticsSettings _settings;
    private IAnalyticsService _service = NullAnalyticsService.Instance;
    private AnalyticsEventBridge _bridge;
    private AnalyticsDeviceState _device;
    private AnalyticsContext _context;
    private string _store;
    private long _sessionId;
    private float _sessionStartRealtime;
    private bool _sessionBegun;
    private bool _launchTracked;
    private bool _quitTracked;
    private double _hoursSinceLastSession;
    private float _perfElapsed;
    private int _perfFrames;
    private float _markActiveElapsed;

    /// <summary>Raised after SetConsent so a future consent popup/Settings toggle can refresh.</summary>
    public event Action<AnalyticsConsentState> ConsentChanged;

    public IAnalyticsService Service => _service;
    public AnalyticsConsentState ConsentState => AnalyticsConsent.State;

    /// <summary>True when the player still has to answer the consent question (UI shows the popup).</summary>
    public bool NeedsConsentDecision =>
        _settings != null && _settings.RequireExplicitConsent && AnalyticsConsent.State == AnalyticsConsentState.Unknown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;
        new GameObject(nameof(AnalyticsManager)).AddComponent<AnalyticsManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        _settings = AnalyticsSettings.LoadOrDefault();
        // Editor log-only mode keeps counters in memory so Play sessions and test runs never pollute
        // the device PlayerPrefs (session_count, boss attempts, one-shot milestones).
        bool editorLogOnly = Application.isEditor && !_settings.SendFromEditor;
        _device = new AnalyticsDeviceState(editorLogOnly ? new InMemoryAnalyticsStore() : new PlayerPrefsAnalyticsStore());
        _store = ResolveStore(_settings);
        _context = new AnalyticsContext(_device, Application.version, _store);
        _sessionId = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _sessionStartRealtime = Time.realtimeSinceStartup;
        _bridge = new AnalyticsEventBridge(Track, SetUserProperty, _device, _context);
        RebuildService();
    }

    private void Start()
    {
        TrackLaunchOnce();
    }

    private void Update()
    {
        _bridge?.RefreshBindings();
        _service.Tick(Time.unscaledDeltaTime);
        SamplePerformance(Time.unscaledDeltaTime);

        _markActiveElapsed += Time.unscaledDeltaTime;
        if (_sessionBegun && _markActiveElapsed >= MarkActiveSeconds)
        {
            _markActiveElapsed = 0f;
            _device.MarkActive();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
            return;
        if (_sessionBegun) _device.MarkActive();
        _service.Shutdown();
    }

    private void OnApplicationQuit()
    {
        if (!_quitTracked && _launchTracked)
        {
            _quitTracked = true;
            Track(new AnalyticsEvent(AnalyticsEventIds.GameQuit,
                AnalyticsParam.Of(AnalyticsEventIds.Params.SessionMinutes,
                    Math.Round(Mathf.Max(0f, Time.realtimeSinceStartup - _sessionStartRealtime) / 60.0, 1)),
                AnalyticsParam.Of(AnalyticsEventIds.Params.LastActivity,
                    string.IsNullOrEmpty(_bridge?.LastActivity) ? "none" : _bridge.LastActivity)));
        }
        if (_sessionBegun) _device.MarkActive();
        _service.Shutdown();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;
        _bridge?.Dispose();
        _service.Shutdown();
        Instance = null;
    }

    /// <summary>Every event goes through here: context is appended, failures are swallowed.</summary>
    public void Track(AnalyticsEvent analyticsEvent)
    {
        try
        {
            _service.Track(_context != null ? _context.Append(analyticsEvent) : analyticsEvent);
        }
        catch (Exception exception)
        {
            // Analytics must never break gameplay (D-125).
            Debug.LogWarning($"[Analytics] Track failed: {exception.Message}");
        }
    }

    public void SetUserProperty(string key, string value)
    {
        try
        {
            _service.SetUserProperty(key, value);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Analytics] SetUserProperty failed: {exception.Message}");
        }
    }

    /// <summary>Called by the consent popup / Settings toggle. Revoking clears the local queue.</summary>
    public void SetConsent(bool granted)
    {
        if (!granted)
            _service.ClearPendingData();
        AnalyticsConsent.Set(granted);
        RebuildService();
        if (granted)
            TrackLaunchOnce();
        ConsentChanged?.Invoke(AnalyticsConsent.State);
    }

    /// <summary>Test seam: replace the provider (e.g. with a recording fake).</summary>
    internal void SetServiceForTests(IAnalyticsService service)
    {
        _service = service ?? NullAnalyticsService.Instance;
        ApplyBaseUserProperties();
    }

    private void RebuildService()
    {
        _service.Shutdown();
        _service = CreateService();
        ApplyBaseUserProperties();
    }

    private IAnalyticsService CreateService()
    {
        bool isEditor = Application.isEditor;
        if (isEditor && !_settings.SendFromEditor)
            return new DebugLogAnalyticsService();

        if (!_settings.IsConfigured || (!isEditor && !_settings.EnabledInBuilds))
            return NullAnalyticsService.Instance;

        bool consentGranted = AnalyticsConsent.State == AnalyticsConsentState.Granted
            || (!_settings.RequireExplicitConsent && AnalyticsConsent.State != AnalyticsConsentState.Denied)
            || (isEditor && _settings.EditorAssumesConsent);
        if (!consentGranted)
            return NullAnalyticsService.Instance;

        bool debugMode = isEditor || Debug.isDebugBuild || _settings.DebugModeInReleaseBuilds;
        return new FirebaseGa4AnalyticsService(
            _settings.MeasurementId, _settings.ApiSecret, AnalyticsConsent.GetOrCreateClientId(), _sessionId,
            new UnityWebRequestAnalyticsTransport(), new FileAnalyticsQueueStore(),
            () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L,
            debugMode, _settings.UseValidationEndpoint, _settings.FlushIntervalSeconds, _settings.MaxQueuedEvents);
    }

    private void ApplyBaseUserProperties()
    {
        SetUserProperty(AnalyticsEventIds.UserProperties.Platform, PlatformName());
        SetUserProperty(AnalyticsEventIds.UserProperties.GameVersion, Application.version);
        SetUserProperty(AnalyticsEventIds.UserProperties.Store, _store);
        if (_sessionBegun)
            ApplyCohortUserProperties();
    }

    private void ApplyCohortUserProperties()
    {
        SetUserProperty(AnalyticsEventIds.UserProperties.InstallDate, _device.InstallDate);
        SetUserProperty(AnalyticsEventIds.UserProperties.InstallCohortWeek, _device.InstallCohortWeek);
        SetUserProperty(AnalyticsEventIds.UserProperties.AcquisitionSource, _device.AcquisitionSource);
        SetUserProperty(AnalyticsEventIds.UserProperties.AcquisitionCampaign, _device.AcquisitionCampaign);
        SetUserProperty(AnalyticsEventIds.UserProperties.HighestLevel, _device.HighestLevel.ToString());
        SetUserProperty(AnalyticsEventIds.UserProperties.BossesDefeated, _device.BossesDefeated.ToString());
    }

    /// <summary>Counts the session only once the player can be tracked (consent), then emits session_begin.</summary>
    private void TrackLaunchOnce()
    {
        if (_launchTracked || _service is NullAnalyticsService)
            return;
        _launchTracked = true;

        if (!_sessionBegun)
        {
            _sessionBegun = true;
            _hoursSinceLastSession = _device.BeginSession();
            AnalyticsAcquisition.Capture(Environment.GetCommandLineArgs(), _device);
            ApplyCohortUserProperties();
        }

        Track(new AnalyticsEvent(AnalyticsEventIds.SessionBegin,
            AnalyticsParam.Of(AnalyticsEventIds.Params.FirstLaunch, _device.IsFirstSession),
            AnalyticsParam.Of(AnalyticsEventIds.Params.HoursSinceLastSession, Math.Round(_hoursSinceLastSession, 1))));
    }

    private void SamplePerformance(float deltaTime)
    {
        if (GameStateManager.Instance == null || GameStateManager.Instance.CurrentState != GameState.Playing)
            return;
        _perfElapsed += deltaTime;
        _perfFrames++;
        if (_perfElapsed < PerformanceSampleSeconds)
            return;

        double fps = _perfFrames / Math.Max(0.001, _perfElapsed);
        _perfElapsed = 0f;
        _perfFrames = 0;
        Track(new AnalyticsEvent(AnalyticsEventIds.PerformanceSample,
            AnalyticsParam.Of(AnalyticsEventIds.Params.FpsBucket, FpsBucket(fps)),
            AnalyticsParam.Of(AnalyticsEventIds.Params.AvgFps, Math.Round(fps, 1))));
    }

    internal static string FpsBucket(double fps) =>
        fps < 20 ? "lt_20" : fps < 30 ? "20_30" : fps < 45 ? "30_45" : fps < 60 ? "45_60" : "60_plus";

    /// <summary>Steam sets SteamAppId/SteamGameId for games it launches; otherwise the build's configured channel.</summary>
    private static string ResolveStore(AnalyticsSettings settings)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamAppId"))
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamGameId")))
            return "steam";
        return string.IsNullOrWhiteSpace(settings.StoreChannel) ? "direct" : settings.StoreChannel.Trim().ToLowerInvariant();
    }

    private static string PlatformName() => Application.platform switch
    {
        RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor => "windows",
        RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor => "macos",
        RuntimePlatform.LinuxPlayer or RuntimePlatform.LinuxEditor => "linux",
        _ => Application.platform.ToString().ToLowerInvariant()
    };
}
