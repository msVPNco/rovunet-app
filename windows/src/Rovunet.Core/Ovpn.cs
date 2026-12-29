using System.Text;

namespace Rovunet.Core;

/// <summary>
/// OpenVPN client profiles, as subscription panels publish them in their
/// <c>ovpnConfigs</c> array (<c>ovpn://&lt;base64 profile&gt;[#name]</c>) and as the
/// device hands them over from a <c>.ovpn</c> file. The document is kept
/// verbatim; only the display name and the server host are read from it.
/// Mirrors the Android importer so both clients accept the same input.
/// </summary>
public static class Ovpn
{
    public const string Scheme = "ovpn://";
    /// <summary>The OpenVPN core refuses profiles above 1 MiB; keep a matching bound.</summary>
    public const int MaxChars = 1_000_000;
    /// <summary>Base64 of <see cref="MaxChars"/>, plus the scheme and a name fragment.</summary>
    public const int MaxLinkChars = 1_400_000;

    /// <summary>A whole .ovpn document, as opposed to a list of share links.</summary>
    public static bool LooksLikeDocument(string text)
    {
        if (text.Length == 0 || text.Length > MaxChars) return false;
        var lines = Lines(text);
        if (lines.Count == 0) return false;
        if (lines.Any(line => line.Contains("://", StringComparison.Ordinal))) return false;
        return HasRemote(lines) && HasClient(text, lines);
    }

    /// <summary>A client profile must name a server and carry client-side material.</summary>
    public static bool LooksLikeConfig(string config)
    {
        var lines = Lines(config);
        return HasRemote(lines) && HasClient(config, lines);
    }

    static List<string> Lines(string text) => text.Replace("\r\n", "\n").Split('\n')
        .Select(line => line.Trim())
        .Where(line => line.Length > 0 && !line.StartsWith('#') && !line.StartsWith(';'))
        .ToList();

    static bool HasRemote(List<string> lines) => lines.Any(line =>
        line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is { Length: >= 2 } parts
        && parts[0].Equals("remote", StringComparison.OrdinalIgnoreCase));

    static bool HasClient(string text, List<string> lines) => lines.Any(line =>
            line.Equals("client", StringComparison.OrdinalIgnoreCase) || line.Equals("tls-client", StringComparison.OrdinalIgnoreCase))
        || text.Contains("<ca>", StringComparison.Ordinal) || text.Contains("<cert>", StringComparison.Ordinal)
        || text.Contains("<key>", StringComparison.Ordinal);

    /// <summary>Host from the first <c>remote</c> directive; display and grouping only.</summary>
    public static string RemoteHost(string config) => Lines(config)
        .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        .Where(parts => parts.Length >= 2 && parts[0].Equals("remote", StringComparison.OrdinalIgnoreCase))
        .Select(parts => parts[1].Trim())
        .FirstOrDefault(host => host.Length > 0 && !host.StartsWith('<')) ?? "";

    /// <summary>Port from the first <c>remote</c> directive, or the OpenVPN default.</summary>
    public static int RemotePort(string config)
    {
        var parts = Lines(config)
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(p => p.Length >= 2 && p[0].Equals("remote", StringComparison.OrdinalIgnoreCase));
        return parts is { Length: >= 3 } && int.TryParse(parts[2], out int port) && port is > 0 and <= 65535 ? port : 1194;
    }

    // Keep endpoint, server trust and connection settings bound to the same
    // item. Renewal may replace the inline client identity and display name.
    internal static string SubscriptionBinding(string config)
    {
        var stable = new StringBuilder("openvpn\n");
        string? endOfClientIdentity = null;
        foreach (var line in Lines(config))
        {
            if (endOfClientIdentity != null)
            {
                if (line == endOfClientIdentity) endOfClientIdentity = null;
                else if (line.Contains('<') || line.Contains('>'))
                    return Importer.Fingerprint("openvpn\n" + config);
                continue;
            }

            stable.AppendLine(line);
            if (line is "<cert>" or "<key>")
                endOfClientIdentity = "</" + line[1..];
        }

        return Importer.Fingerprint(endOfClientIdentity == null ? stable.ToString() : "openvpn\n" + config);
    }

    internal static bool FirstRemoteUsesTcp(string config)
    {
        var directives = Lines(config).Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var remote = directives.FirstOrDefault(parts => parts.Length >= 2 && parts[0] == "remote");
        if (remote == null) return false;
        string protocol = remote.Length >= 4 ? remote[3] :
            directives.LastOrDefault(parts => parts.Length == 2 && parts[0] == "proto")?[1] ?? "udp";
        return protocol is "tcp" or "tcp-client" or "tcp4" or "tcp6" or "tcp4-client" or "tcp6-client";
    }

    /// <summary>A raw .ovpn document picked from the device.</summary>
    public static Profile ReadDocument(string text)
    {
        if (text.Length > MaxChars) throw new SafeError("IMPORT_TOO_LARGE");
        var config = text.Replace("\r\n", "\n").Trim().TrimStart('﻿');
        if (!LooksLikeConfig(config)) throw new SafeError("INVALID_IMPORT");
        string host = RemoteHost(config);
        return new Profile
        {
            Raw = Encode(config, host),
            Name = host.Length > 0 ? host : "OpenVPN",
            Protocol = "OpenVPN",
            BlockReason = "",
            OvpnConfig = config,
        };
    }

    /// <summary>ovpn://&lt;base64 profile&gt;[#name], with either base64 alphabet.</summary>
    public static Profile ReadLink(string link)
    {
        var body = link[(link.IndexOf("://", StringComparison.Ordinal) + 3)..];
        int hash = body.IndexOf('#');
        string fragment = hash >= 0 ? body[(hash + 1)..] : "";
        string encoded = (hash >= 0 ? body[..hash] : body).Split('?')[0].Trim();
        if (encoded.Length == 0) throw new SafeError("INVALID_IMPORT");
        var config = Importer.Decode(encoded).Replace("\r\n", "\n").Trim().TrimStart('﻿');
        if (config.Length == 0) throw new SafeError("INVALID_IMPORT");
        if (config.Length > MaxChars) throw new SafeError("IMPORT_TOO_LARGE");
        if (!LooksLikeConfig(config)) throw new SafeError("INVALID_IMPORT");
        string host = RemoteHost(config);
        string name = FragmentName(fragment);
        return new Profile
        {
            Raw = Encode(config, name),
            Name = name.Length > 0 ? name : host.Length > 0 ? host : "OpenVPN",
            Protocol = "OpenVPN",
            BlockReason = "",
            OvpnConfig = config,
        };
    }

    /// <summary>A URI fragment is percent-encoded; a literal '+' is not a space there.</summary>
    static string FragmentName(string fragment)
    {
        if (fragment.Length == 0) return "";
        try { return Uri.UnescapeDataString(fragment.Replace("+", "%2B")).Trim(); }
        catch (UriFormatException) { return ""; }
    }

    /// <summary>The panel form: base64 of the document, with the display name in the fragment.</summary>
    public static string Encode(string config, string name)
    {
        var link = new StringBuilder(Scheme).Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(config)));
        if (name.Length > 0) link.Append('#').Append(Uri.EscapeDataString(name));
        return link.ToString();
    }
}
