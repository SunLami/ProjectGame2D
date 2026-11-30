/// <summary>
/// First-touch acquisition for PC builds (D-125 v2). Steam has no install-attribution SDK, so the
/// campaign reaches the game only when a launcher/shortcut/download link passes it on the command
/// line, e.g. <c>Game.exe -utm_source=youtube -utm_campaign=launch_trailer</c>
/// (also accepts <c>--utm_source=x</c> and <c>-utm_source x</c>). Store-page campaigns are measured in
/// Steamworks UTM Analytics instead.
/// </summary>
public static class AnalyticsAcquisition
{
    public static (string source, string campaign) Parse(string[] args)
    {
        string source = null, campaign = null;
        if (args == null)
            return (null, null);

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i]?.TrimStart('-') ?? string.Empty;
            string key = arg, value = null;
            int eq = arg.IndexOf('=');
            if (eq >= 0)
            {
                key = arg.Substring(0, eq);
                value = arg.Substring(eq + 1);
            }
            else if (i + 1 < args.Length && args[i + 1] != null && !args[i + 1].StartsWith("-"))
            {
                value = args[i + 1];
            }

            key = key.ToLowerInvariant();
            if (key == "utm_source") source = value;
            else if (key == "utm_campaign") campaign = value;
        }
        return (source, campaign);
    }

    public static void Capture(string[] args, AnalyticsDeviceState device)
    {
        (string source, string campaign) = Parse(args);
        device.RecordAcquisition(source, campaign);
    }
}
