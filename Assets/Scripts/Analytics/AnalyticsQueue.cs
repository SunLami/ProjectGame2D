using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>One event waiting to be sent. ParamsJson is the already-built GA4 params object.</summary>
[Serializable]
public sealed class QueuedAnalyticsEvent
{
    public string name;
    public long timestampMicros;
    public string paramsJson;
}

[Serializable]
internal sealed class QueuedAnalyticsEventList
{
    public List<QueuedAnalyticsEvent> events = new();
}

public interface IAnalyticsQueueStore
{
    List<QueuedAnalyticsEvent> Load();
    void Save(IReadOnlyList<QueuedAnalyticsEvent> events);
    void Clear();
}

public sealed class InMemoryAnalyticsQueueStore : IAnalyticsQueueStore
{
    private List<QueuedAnalyticsEvent> _events = new();
    public int SaveCount { get; private set; }

    public List<QueuedAnalyticsEvent> Load() => new(_events);

    public void Save(IReadOnlyList<QueuedAnalyticsEvent> events)
    {
        _events = new List<QueuedAnalyticsEvent>(events);
        SaveCount++;
    }

    public void Clear() => _events.Clear();
}

/// <summary>Offline queue on disk (persistentDataPath, outside save slots). Written temp-then-replace
/// so a crash mid-write never leaves a half file; a corrupt file is discarded, never fatal.</summary>
public sealed class FileAnalyticsQueueStore : IAnalyticsQueueStore
{
    private readonly string _path;

    public FileAnalyticsQueueStore(string path = null)
    {
        _path = path ?? Path.Combine(Application.persistentDataPath, "analytics_queue.json");
    }

    public List<QueuedAnalyticsEvent> Load()
    {
        try
        {
            if (!File.Exists(_path))
                return new List<QueuedAnalyticsEvent>();
            QueuedAnalyticsEventList list = JsonUtility.FromJson<QueuedAnalyticsEventList>(File.ReadAllText(_path));
            return list?.events ?? new List<QueuedAnalyticsEvent>();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Analytics] Discarding unreadable queue file: {exception.Message}");
            Clear();
            return new List<QueuedAnalyticsEvent>();
        }
    }

    public void Save(IReadOnlyList<QueuedAnalyticsEvent> events)
    {
        try
        {
            if (events.Count == 0)
            {
                Clear();
                return;
            }

            var list = new QueuedAnalyticsEventList { events = new List<QueuedAnalyticsEvent>(events) };
            string tempPath = _path + ".tmp";
            File.WriteAllText(tempPath, JsonUtility.ToJson(list));
            if (File.Exists(_path))
                File.Delete(_path);
            File.Move(tempPath, _path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Analytics] Could not persist queue: {exception.Message}");
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
                File.Delete(_path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Analytics] Could not clear queue: {exception.Message}");
        }
    }
}
