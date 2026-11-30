using UnityEngine;

/// <summary>
/// D-125 configuration, loaded from Resources/Analytics/AnalyticsSettings. Credentials come from
/// the GA4 property linked to the Firebase project: Admin → Data streams → (Web stream) →
/// Measurement ID, and Measurement Protocol API secrets. Missing asset or empty credentials means
/// analytics stays off (NullAnalyticsService) -- never an error.
/// </summary>
[CreateAssetMenu(menuName = "ProjectGame2D/Analytics/Analytics Settings", fileName = "AnalyticsSettings")]
public sealed class AnalyticsSettings : ScriptableObject
{
    public const string ResourcesPath = "Analytics/AnalyticsSettings";

    [Header("GA4 (Firebase-linked property, Web data stream)")]
    [SerializeField] private string _measurementId = string.Empty;
    [SerializeField] private string _apiSecret = string.Empty;

    [Header("Distribution")]
    [Tooltip("Store/channel this build ships on (steam, itch, direct...). Steam launches are detected automatically.")]
    [SerializeField] private string _storeChannel = "direct";

    [Header("Behaviour")]
    [SerializeField] private bool _enabledInBuilds = true;
    [Tooltip("When false, nothing is sent or queued until the player grants consent.")]
    [SerializeField] private bool _requireExplicitConsent = true;
    [Tooltip("Send real requests from the Editor (otherwise the Editor only logs events).")]
    [SerializeField] private bool _sendFromEditor;
    [Tooltip("Treat consent as granted inside the Editor so DebugView can be tested before the consent UI exists.")]
    [SerializeField] private bool _editorAssumesConsent = true;
    [Tooltip("Adds debug_mode so events show in GA4 DebugView. Always on in the Editor and development builds.")]
    [SerializeField] private bool _debugModeInReleaseBuilds;
    [Tooltip("Use /debug/mp/collect, which validates and logs but does NOT record events.")]
    [SerializeField] private bool _useValidationEndpoint;
    [SerializeField, Min(5f)] private float _flushIntervalSeconds = 30f;
    [SerializeField, Min(25)] private int _maxQueuedEvents = 1000;

    public string MeasurementId => _measurementId?.Trim() ?? string.Empty;
    public string ApiSecret => _apiSecret?.Trim() ?? string.Empty;
    public bool IsConfigured => MeasurementId.Length > 0 && ApiSecret.Length > 0;
    public string StoreChannel => _storeChannel;
    public bool EnabledInBuilds => _enabledInBuilds;
    public bool RequireExplicitConsent => _requireExplicitConsent;
    public bool SendFromEditor => _sendFromEditor;
    public bool EditorAssumesConsent => _editorAssumesConsent;
    public bool DebugModeInReleaseBuilds => _debugModeInReleaseBuilds;
    public bool UseValidationEndpoint => _useValidationEndpoint;
    public float FlushIntervalSeconds => _flushIntervalSeconds;
    public int MaxQueuedEvents => _maxQueuedEvents;

    public static AnalyticsSettings LoadOrDefault()
    {
        AnalyticsSettings settings = Resources.Load<AnalyticsSettings>(ResourcesPath);
        return settings != null ? settings : CreateInstance<AnalyticsSettings>();
    }
}
