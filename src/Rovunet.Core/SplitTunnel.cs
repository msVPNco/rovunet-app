namespace Rovunet.Core;

// Windows split tunnelling allow-list: executable names only (never paths),
// because the engine matches the running image's file name. An empty list
// means "tunnel everything".
public static class SplitTunnel
{
    public const int MaxApps = 64;
    public static string[] Parse(string text)
    {
        if (text.Length > 16384) throw new SafeError("SPLIT_TUNNEL_LIMIT");
        var apps = text.Split(['\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(StripQuotes).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (apps.Length > MaxApps) throw new SafeError("SPLIT_TUNNEL_LIMIT");
        foreach (string app in apps)
            if (app.Length is 0 or > 260 || app.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                app.Any(c => char.IsControl(c) || c is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|') ||
                !app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                throw new SafeError("SPLIT_TUNNEL_INVALID");
        return apps;
    }
    static string StripQuotes(string value) => value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;
}
