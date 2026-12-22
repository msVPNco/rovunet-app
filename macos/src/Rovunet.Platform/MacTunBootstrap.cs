using System.Net;
using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

// Resolve only the outer proxy endpoint, on the network in place before this
// lease. Keep the configured hostname for TLS, REALITY, WS and XHTTP. Xray's
// Darwin system dialer receives the session-local IPs via its own DNS hosts.
public static class MacTunBootstrap
{
    public static async Task<string> Prepare(string generated, CancellationToken cancellation,
        Func<string,CancellationToken,Task<IPAddress[]>>? resolve = null)
    {
        var (config,_) = await PrepareWithPeers(generated,cancellation,resolve).ConfigureAwait(false);
        return config;
    }

    // The same resolution that pins the outer endpoint is the kill switch's
    // permit list, so both must come from one DNS answer.
    public static async Task<(string Config,IPAddress[] Peers)> PrepareWithPeers(string generated, CancellationToken cancellation,
        Func<string,CancellationToken,Task<IPAddress[]>>? resolve = null)
    {
        var root = JsonNode.Parse(generated)!.AsObject();
        var outbound = root["outbounds"]!.AsArray().OfType<JsonObject>().Single(o => o["tag"]?.ToString() == "proxy");
        var settings = outbound["settings"] as JsonObject;
        string? host = outbound["protocol"]?.ToString() switch {
            "vless" or "vmess" => settings?["vnext"]?[0]?["address"]?.ToString(),
            "trojan" or "shadowsocks" or "socks" => settings?["servers"]?[0]?["address"]?.ToString(),
            "hysteria" => settings?["address"]?.ToString(),
            _ => null
        };
        if (string.IsNullOrEmpty(host)) return (generated,[]);
        if (IPAddress.TryParse(host.Trim('[',']'), out var literal))
            return (generated,IsRoutable(literal)?[literal]:[]);
        var ips=await Resolve(host,cancellation,resolve);
        var peers=ips.Where(IsRoutable).ToArray();
        var stream = outbound["streamSettings"] as JsonObject;
        if (stream == null) { stream = new JsonObject(); outbound["streamSettings"] = stream; }
        var sockopt = stream["sockopt"] as JsonObject;
        if (sockopt == null) { sockopt = new JsonObject(); stream["sockopt"] = sockopt; }
        sockopt["domainStrategy"] = "ForceIP";
        var dns = root["dns"] as JsonObject;
        if (dns == null) { dns = new JsonObject(); root["dns"] = dns; }
        var hosts = dns["hosts"] as JsonObject;
        if (hosts == null) { hosts = new JsonObject(); dns["hosts"] = hosts; }
        hosts["full:" + host] = new JsonArray(ips.Select(a => (JsonNode?)JsonValue.Create(a.ToString())).ToArray());
        return (root.ToJsonString(),peers);
    }
    static bool IsRoutable(IPAddress address)=>!IPAddress.IsLoopback(address)&&!address.Equals(IPAddress.Any)&&!address.Equals(IPAddress.IPv6Any);
    // Resolve the native WS peer before the TUN replaces the system resolver.
    // Preserve all profile fields, including Host and TLS SNI. The bounded,
    // session-only address list is consumed by the matching native helper.
    public static async Task<string> PrepareNativeTransport(string generated,CancellationToken cancellation,
        Func<string,CancellationToken,Task<IPAddress[]>>? resolve=null)
    {
        var root=JsonNode.Parse(generated)!.AsObject();
        var fields=root["fields"]!.AsArray();
        if(fields.Count!=88 || fields[1]?.ToString()!="vless")return generated;
        string host=fields[66]?.ToString()??"";
        if(host.Length==0)host=fields[3]?.ToString()??"";
        if(IPAddress.TryParse(host.Trim('[',']'),out _))return generated;
        var addresses=await Resolve(host,cancellation,resolve);
        root["endpointIPs"]=new JsonArray(addresses.Select(a=>(JsonNode?)JsonValue.Create(a.ToString())).ToArray());
        return root.ToJsonString();
    }

    static async Task<IPAddress[]> Resolve(string host,CancellationToken cancellation,
        Func<string,CancellationToken,Task<IPAddress[]>>? resolve)
    {
        if (Uri.CheckHostName(host) != UriHostNameType.Dns) throw new SafeError("MAC_TUN_BOOTSTRAP_FAILED");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        IPAddress[] addresses;
        try { addresses = await (resolve ?? Dns.GetHostAddressesAsync)(host,deadline.Token).ConfigureAwait(false); }
        catch (Exception error) when (error is System.Net.Sockets.SocketException or OperationCanceledException) {
            cancellation.ThrowIfCancellationRequested(); throw new SafeError("MAC_TUN_BOOTSTRAP_FAILED");
        }
        var ips = addresses.Where(a => !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.IPv6Any) && !(a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetworkV6 && a.ScopeId!=0)).Distinct().Take(16).ToArray();
        if (ips.Length == 0) throw new SafeError("MAC_TUN_BOOTSTRAP_FAILED");
        return ips;
    }

}
