using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace Rovunet.Core;

// Resolve the outer connection once, while the OS still has its original DNS.
// After the broker installs split defaults, the resolver itself needs this
// connection. Keep the application-layer authority independent of the dial IP.
public static class TunBootstrap25
{
    public static bool Supports(Profile p) =>
        p.Protocol is "VLESS TCP" or "VLESS REALITY" or "VLESS WS" or "VLESS XHTTP";

    public static IPAddress Select(IEnumerable<IPAddress> answers)
    {
        foreach(var ip in answers) {
            if(ip.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6) ||
               ip.IsIPv4MappedToIPv6 || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || IPAddress.IsLoopback(ip) ||
               ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) ||
               ip.Equals(IPAddress.Parse(TunPlan29.Resolver4)) || ip.Equals(IPAddress.Parse(TunPlan29.Resolver6)) ||
               (ip.AddressFamily==AddressFamily.InterNetwork && ip.GetAddressBytes()[0]>=224) ||
               (ip.AddressFamily==AddressFamily.InterNetworkV6 && ip.ScopeId!=0)) continue;
            return ip;
        }
        throw new SafeError("TUN_PEER_UNRESOLVED");
    }

    public static string Bind(string config,Profile profile,IPAddress endpoint)
    {
        var peer=CollectionActions.TcpTarget(profile)??throw new SafeError("TUN_PEER_REQUIRED");
        var root=JsonNode.Parse(config)!.AsObject();
        var outbound=root["outbounds"]?[0];
        if(!Supports(profile)||outbound?["protocol"]?.ToString()!="vless" ||
           outbound["settings"]?["vnext"] is not JsonArray {Count:1} nodes ||
           nodes[0] is not JsonObject node || node["address"]?.ToString()!=peer.Host ||
           node["port"]?.GetValue<int>()!=peer.Port ||
           (IPAddress.TryParse(peer.Host,out var ip)&&!ip.Equals(endpoint)))
            throw new SafeError("TUN_PEER_REQUIRED");
        // TLS / REALITY, WS Host, XHTTP authority, path, port and identity
        // were built from the original profile. Do not edit the URI or store.
        node["address"]=Select([endpoint]).ToString();
        return root.ToJsonString();
    }
}
