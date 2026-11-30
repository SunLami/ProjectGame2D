using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// D-125: sends events to the GA4 property linked to the Firebase project through the
/// Measurement Protocol. Plain C# (ticked by AnalyticsManager) so it is fully testable with a fake
/// transport, queue store and clock.
///
/// - Every event gets session_id + engagement_time_msec (GA4 needs both for sessions/active users;
///   the Firebase SDK would add them automatically on mobile).
/// - Events are queued (memory + disk) and sent in batches of at most 25. A batch only groups
///   events within BatchWindowMicros of its first event because timestamp_micros is request-level.
/// - Events older than 72 h are dropped (GA4 rejects them); the queue is capped, oldest dropped first.
/// </summary>
public sealed class FirebaseGa4AnalyticsService : IAnalyticsService
{
    public const int MaxEventsPerRequest = 25;
    public const long MaxEventAgeMicros = 72L * 60 * 60 * 1_000_000;
    public const long BatchWindowMicros = 60L * 1_000_000;
    private const long MinEngagementMs = 1;
    private const long MaxEngagementMs = 60_000;
    private const float MaxRetryDelaySeconds = 300f;

    private const string CollectUrl = "https://www.google-analytics.com/mp/collect";
    private const string ValidationUrl = "https://www.google-analytics.com/debug/mp/collect";

    private readonly string _measurementId;
    private readonly string _apiSecret;
    private readonly string _clientId;
    private readonly long _sessionId;
    private readonly bool _debugMode;
    private readonly bool _useValidationEndpoint;
    private readonly float _flushIntervalSeconds;
    private readonly int _maxQueuedEvents;
    private readonly IAnalyticsTransport _transport;
    private readonly IAnalyticsQueueStore _store;
    private readonly Func<long> _nowUnixMicros;

    private readonly List<QueuedAnalyticsEvent> _queue;
    private readonly Dictionary<string, string> _userProperties = new();
    private long _lastEventMicros;
    private float _secondsUntilFlush;
    private float _retryDelaySeconds;
    private int _inFlightCount;
    private bool _queueDirty;

    public FirebaseGa4AnalyticsService(
        string measurementId, string apiSecret, string clientId, long sessionId,
        IAnalyticsTransport transport, IAnalyticsQueueStore store, Func<long> nowUnixMicros,
        bool debugMode = false, bool useValidationEndpoint = false,
        float flushIntervalSeconds = 30f, int maxQueuedEvents = 1000)
    {
        _measurementId = measurementId;
        _apiSecret = apiSecret;
        _clientId = clientId;
        _sessionId = sessionId;
        _transport = transport;
        _store = store;
        _nowUnixMicros = nowUnixMicros;
        _debugMode = debugMode;
        _useValidationEndpoint = useValidationEndpoint;
        _flushIntervalSeconds = Math.Max(1f, flushIntervalSeconds);
        _maxQueuedEvents = Math.Max(MaxEventsPerRequest, maxQueuedEvents);
        _secondsUntilFlush = _flushIntervalSeconds;

        _queue = _store.Load();
        DropExpired();
        _lastEventMicros = _nowUnixMicros();
    }

    public int QueuedCount => _queue.Count;
    public bool IsSending => _inFlightCount > 0;

    public void Track(AnalyticsEvent analyticsEvent)
    {
        string error = AnalyticsEventValidator.Validate(analyticsEvent);
        if (error != null)
        {
            UnityEngine.Debug.LogWarning($"[Analytics] Dropped invalid event: {error}");
            return;
        }

        long now = _nowUnixMicros();
        long engagementMs = Math.Clamp((now - _lastEventMicros) / 1000, MinEngagementMs, MaxEngagementMs);
        _lastEventMicros = now;

        _queue.Add(new QueuedAnalyticsEvent
        {
            name = analyticsEvent.Name,
            timestampMicros = now,
            paramsJson = BuildParamsJson(analyticsEvent, engagementMs)
        });
        // Drop the oldest event that is not part of the request currently in flight.
        while (_queue.Count > _maxQueuedEvents && _queue.Count > _inFlightCount)
            _queue.RemoveAt(_inFlightCount);
        _queueDirty = true;

        if (_queue.Count - _inFlightCount >= MaxEventsPerRequest)
            _secondsUntilFlush = 0f;
    }

    public void SetUserProperty(string key, string value)
    {
        string error = AnalyticsEventValidator.ValidateUserProperty(key, value);
        if (error != null)
        {
            UnityEngine.Debug.LogWarning($"[Analytics] Dropped invalid user property: {error}");
            return;
        }
        _userProperties[key] = value ?? string.Empty;
    }

    public void Tick(float unscaledDeltaTime)
    {
        _secondsUntilFlush -= unscaledDeltaTime;
        if (_secondsUntilFlush > 0f)
            return;

        PersistIfDirty();
        _secondsUntilFlush = _retryDelaySeconds > 0f ? _retryDelaySeconds : _flushIntervalSeconds;
        Flush();
    }

    /// <summary>Sends the next batch now (one request in flight at a time).</summary>
    public void Flush()
    {
        if (_inFlightCount > 0)
            return;

        DropExpired();
        if (_queue.Count == 0)
            return;

        long first = _queue[0].timestampMicros;
        int count = 0;
        while (count < _queue.Count && count < MaxEventsPerRequest
               && _queue[count].timestampMicros - first <= BatchWindowMicros)
            count++;

        _inFlightCount = count;
        string body = BuildRequestJson(_queue, count, first);
        string url = $"{(_useValidationEndpoint ? ValidationUrl : CollectUrl)}?measurement_id={Uri.EscapeDataString(_measurementId)}&api_secret={Uri.EscapeDataString(_apiSecret)}";
        _transport.Post(url, body, HandleSendComplete);
    }

    public void Shutdown() => PersistIfDirty(force: true);

    public void ClearPendingData()
    {
        _queue.Clear();
        _inFlightCount = 0;
        _queueDirty = false;
        _store.Clear();
    }

    private void HandleSendComplete(AnalyticsSendResult result, string detail)
    {
        int sent = Math.Min(_inFlightCount, _queue.Count);
        _inFlightCount = 0;

        if (result == AnalyticsSendResult.RetryLater)
        {
            _retryDelaySeconds = _retryDelaySeconds <= 0f ? _flushIntervalSeconds : Math.Min(_retryDelaySeconds * 2f, MaxRetryDelaySeconds);
            _secondsUntilFlush = _retryDelaySeconds;
            return;
        }

        if (result == AnalyticsSendResult.Rejected)
            UnityEngine.Debug.LogWarning($"[Analytics] GA4 rejected a batch of {sent} events: {detail}");
        else if (_useValidationEndpoint && !string.IsNullOrEmpty(detail))
            UnityEngine.Debug.Log($"[Analytics] GA4 validation: {detail}");

        _retryDelaySeconds = 0f;
        _queue.RemoveRange(0, sent);
        _queueDirty = true;
        PersistIfDirty();

        if (_queue.Count > 0)
            _secondsUntilFlush = 0f;
    }

    private void DropExpired()
    {
        long cutoff = _nowUnixMicros() - MaxEventAgeMicros;
        int expired = 0;
        while (expired < _queue.Count && _queue[expired].timestampMicros < cutoff)
            expired++;
        if (expired > 0 && _inFlightCount == 0)
        {
            _queue.RemoveRange(0, expired);
            _queueDirty = true;
        }
    }

    private void PersistIfDirty(bool force = false)
    {
        if (!_queueDirty && !force)
            return;
        _store.Save(_queue);
        _queueDirty = false;
    }

    private string BuildParamsJson(AnalyticsEvent analyticsEvent, long engagementMs)
    {
        var sb = new StringBuilder(128);
        sb.Append('{');
        foreach (AnalyticsParam p in analyticsEvent.Parameters)
            sb.Append(AnalyticsJson.Quote(p.Key)).Append(':').Append(p.ToJsonValue()).Append(',');
        sb.Append("\"session_id\":").Append(_sessionId).Append(',');
        sb.Append("\"engagement_time_msec\":").Append(engagementMs);
        if (_debugMode)
            sb.Append(",\"debug_mode\":true");
        sb.Append('}');
        return sb.ToString();
    }

    internal string BuildRequestJson(IReadOnlyList<QueuedAnalyticsEvent> events, int count, long timestampMicros)
    {
        var sb = new StringBuilder(256 + count * 128);
        sb.Append("{\"client_id\":").Append(AnalyticsJson.Quote(_clientId));
        sb.Append(",\"timestamp_micros\":").Append(timestampMicros);

        if (_userProperties.Count > 0)
        {
            sb.Append(",\"user_properties\":{");
            bool firstProperty = true;
            foreach (KeyValuePair<string, string> property in _userProperties)
            {
                if (!firstProperty) sb.Append(',');
                firstProperty = false;
                sb.Append(AnalyticsJson.Quote(property.Key)).Append(":{\"value\":").Append(AnalyticsJson.Quote(property.Value)).Append('}');
            }
            sb.Append('}');
        }

        sb.Append(",\"events\":[");
        for (int i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append("{\"name\":").Append(AnalyticsJson.Quote(events[i].name))
              .Append(",\"params\":").Append(string.IsNullOrEmpty(events[i].paramsJson) ? "{}" : events[i].paramsJson)
              .Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }
}
