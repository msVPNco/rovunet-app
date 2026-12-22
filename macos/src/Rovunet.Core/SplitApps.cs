namespace Rovunet.Core;

// macOS split tunnelling allow-list. Values are process names (as shown by the
// system, e.g. "Google Chrome"), not paths or .exe names. Commas are rejected
// because they separate the helper's rule fields. An empty list tunnels all.
public static class SplitApps
{
    public const int MaxApps = 64;
    public static string[] Parse(string text)
    {
        if (text.Length > 16384) throw new SafeError("SPLIT_TUNNEL_LIMIT");
        var apps = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(StripQuotes).Distinct(StringComparer.Ordinal).ToArray();
        if (apps.Length > MaxApps) throw new SafeError("SPLIT_TUNNEL_LIMIT");
        foreach (string app in apps)
            if (app.Length is 0 or > 128 || app is "." or ".." || app.Contains(',') || app.Any(char.IsControl))
                throw new SafeError("SPLIT_TUNNEL_INVALID");
        return apps;
    }
    static string StripQuotes(string value) => value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;
}
