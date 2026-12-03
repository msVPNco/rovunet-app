using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

// The OpenVPN document is handed verbatim to the pinned userspace gateway,
// which accepts only the directives it implements. Nothing here starts a
// privileged process, writes a key file or installs a route.
public static class MacOpenVpn
{
    public const int MaxDocument=1_000_000;
    public static string Runtime(Profile profile,int port)
    {
        if(profile.Protocol!="OpenVPN"||profile.OvpnConfig.Length==0||profile.OvpnConfig.Length>MaxDocument)throw new SafeError("INVALID_IMPORT");
        if(port is <1 or >65535)throw new SafeError("LOCAL_PROXY_PORT_INVALID");
        return new JsonObject{["port"]=port,["document"]=profile.OvpnConfig}.ToJsonString();
    }
    public static string SafeCode(string marker)
    {
        const string prefix="ROVUNET_OPENVPN_FAILED:";
        string code=marker.StartsWith(prefix,StringComparison.Ordinal)?marker[prefix.Length..]:"";
        return code is "OVPN_DOCUMENT_INVALID" or "OVPN_DIRECTIVE_UNSUPPORTED" or "OVPN_CREDENTIALS_REQUIRED" or "OVPN_REMOTE_REQUIRED" or "OVPN_CA_REQUIRED" or "OVPN_CONFIG_INVALID" ? code : "OVPN_START_FAILED";
    }
}
