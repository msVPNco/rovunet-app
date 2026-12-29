using System.Net;
using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

// The OpenVPN document is handed verbatim to the pinned userspace gateway,
// which accepts only the directives it implements. Nothing here starts a
// privileged process, writes a key file or installs a route.
public static class MacOpenVpn
{
    public const int MaxDocument=1_000_000;
    public static string Runtime(Profile profile,int port,bool requirePeer=false)
    {
        if(profile.Protocol!="OpenVPN"||profile.OvpnConfig.Length==0||profile.OvpnConfig.Length>MaxDocument)throw new SafeError("INVALID_IMPORT");
        if(port is <1 or >65535)throw new SafeError("LOCAL_PROXY_PORT_INVALID");
        return new JsonObject{["port"]=port,["document"]=profile.OvpnConfig,["requirePeer"]=requirePeer}.ToJsonString();
    }
    // Panel v1 item IDs survive certificate renewal. Permit just the embedded
    // client identity to rotate. Every other byte, including CA, control key,
    // verify-x509-name and remote directives, remains part of the binding.
    internal static string SubscriptionIdentity(string document)
    {
        var stable=new System.Text.StringBuilder();
        var seen=new HashSet<string>();
        string? end=null;
        foreach(string line in document.Split('\n')){
            if(end!=null){
                if(line==end){stable.AppendLine(line);end=null;}
                else if(line.Contains('<')||line.Contains('>'))return "opaque:"+Importer.Fingerprint(document);
                continue;
            }
            stable.AppendLine(line);
            if(line is "<cert>" or "<key>"){
                if(!seen.Add(line))return "opaque:"+Importer.Fingerprint(document);
                end="</"+line[1..];
            }
        }
        return end==null&&seen.Count==2?"ovpn:"+Importer.Fingerprint(stable.ToString()):"opaque:"+Importer.Fingerprint(document);
    }

    internal static bool FirstRemoteUsesTcp(string document)
    {
        string proto="udp";
        bool first=true;
        foreach(string line in document.Split('\n')){
            var fields=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(fields.Length==2&&fields[0].Equals("proto",StringComparison.OrdinalIgnoreCase))proto=fields[1];
            if(first&&fields.Length>=2&&fields[0].Equals("remote",StringComparison.OrdinalIgnoreCase)){
                first=false;
                if(fields.Length==4){proto=fields[3];break;}
            }
        }
        return proto.ToLowerInvariant() is "tcp" or "tcp4" or "tcp6" or "tcp-client" or "tcp4-client" or "tcp6-client";
    }
    // Consume this engine-only status line in memory. An unauthenticated
    // loopback SOCKS endpoint must never enter a system kill switch permit.
    public static void CheckReady(string marker)
    {
        if(marker!="ROVUNET_OPENVPN_READY")throw new SafeError(SafeCode(marker));
    }
    public static IPAddress ReadPeer(string marker)
    {
        const string prefix="ROVUNET_OPENVPN_PEER:";
        if(marker.StartsWith("ROVUNET_OPENVPN_FAILED:",StringComparison.Ordinal))throw new SafeError(SafeCode(marker));
        if(marker.StartsWith(prefix,StringComparison.Ordinal)&&marker.Length<=prefix.Length+39){
            string address=marker[prefix.Length..];
            if(IPAddress.TryParse(address,out var ip)&&address==ip.ToString()&&!address.Contains('%')&&
               !ip.IsIPv4MappedToIPv6&&!IPAddress.IsLoopback(ip)&&!ip.Equals(IPAddress.IPv6Any)&&
               !ip.IsIPv6Multicast&&!ip.IsIPv6LinkLocal){
                var bytes=ip.GetAddressBytes();
                if(bytes.Length==16||bytes[0] is >0 and <224&&!(bytes[0]==169&&bytes[1]==254))return ip;
            }
        }
        throw new SafeError("MAC_TUN_KILL_SWITCH_UNAVAILABLE");
    }
    public static string SafeCode(string marker)
    {
        const string prefix="ROVUNET_OPENVPN_FAILED:";
        string code=marker.StartsWith(prefix,StringComparison.Ordinal)?marker[prefix.Length..]:"";
        return code is "OVPN_HANDSHAKE_FAILED" or "OVPN_DOCUMENT_INVALID" or "OVPN_DIRECTIVE_UNSUPPORTED" or "OVPN_CREDENTIALS_REQUIRED" or "OVPN_REMOTE_REQUIRED" or "OVPN_CA_REQUIRED" or "OVPN_CONFIG_INVALID" ? code : "OVPN_START_FAILED";
    }
}
