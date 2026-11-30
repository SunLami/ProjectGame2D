using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>One analytics parameter value: GA4 accepts only strings and numbers.</summary>
public readonly struct AnalyticsParam
{
    private AnalyticsParam(string key, string stringValue, double numberValue, bool isNumber)
    {
        Key = key;
        StringValue = stringValue;
        NumberValue = numberValue;
        IsNumber = isNumber;
    }

    public string Key { get; }
    public string StringValue { get; }
    public double NumberValue { get; }
    public bool IsNumber { get; }

    public static AnalyticsParam Of(string key, string value) => new(key, value ?? string.Empty, 0, false);
    public static AnalyticsParam Of(string key, long value) => new(key, null, value, true);
    public static AnalyticsParam Of(string key, double value) => new(key, null, value, true);
    public static AnalyticsParam Of(string key, bool value) => new(key, null, value ? 1 : 0, true);

    public string ToJsonValue() => IsNumber
        ? NumberValue.ToString("R", CultureInfo.InvariantCulture)
        : AnalyticsJson.Quote(StringValue);
}

/// <summary>Immutable event handed to an IAnalyticsService. Built only by the bridge/manager.</summary>
public sealed class AnalyticsEvent
{
    public AnalyticsEvent(string name, params AnalyticsParam[] parameters)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Parameters = parameters ?? Array.Empty<AnalyticsParam>();
    }

    public string Name { get; }
    public IReadOnlyList<AnalyticsParam> Parameters { get; }

    public override string ToString()
    {
        var parts = new List<string>(Parameters.Count);
        foreach (AnalyticsParam p in Parameters)
            parts.Add($"{p.Key}={(p.IsNumber ? p.NumberValue.ToString(CultureInfo.InvariantCulture) : p.StringValue)}");
        return $"{Name}({string.Join(", ", parts)})";
    }
}
