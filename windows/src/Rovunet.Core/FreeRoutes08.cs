using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Rovunet.Core;

public static class FreeRoutes08
{
    static readonly string[] Regions08=["","DE","NL","GB","FR","SE","FI","CH","AT","CA","US","JP","SG"];
    public static IReadOnlyList<string> Regions=>Array.AsReadOnly(Regions08);
    public static IReadOnlyList<string> WarpHealthTargets { get; } = Array.AsReadOnly(new[]{
        "https://www.gstatic.com/generate_204", "https://cp.cloudflare.com/generate_204"});
    public static bool IsKind(string kind)=>kind is "free-warp" or "free-psiphon" or "free-warp-psiphon";
    public static string Kind(string raw)=>ProfileEditing.IsNative(raw)?Importer.Fields(raw)[1]:"";
    public static bool Handles(string raw)=>IsKind(Kind(raw));
    public static bool UsesWarp(string kind)=>kind is "free-warp" or "free-warp-psiphon";
    public static string Title(string kind)=>kind switch{"free-warp"=>"Aether · WARP","free-psiphon"=>"Psiphon","free-warp-psiphon"=>"WARP + Psiphon",_=>throw new SafeError("INVALID_IMPORT")};
    public static string Region(string raw)
    {
        var fields=Importer.Fields(raw);string kind=fields[1],region=fields[21];
        if(!IsKind(kind)||!Regions08.Contains(region)||(kind=="free-warp"&&region.Length!=0))throw new SafeError("INVALID_IMPORT");
        return region;
    }
    public static string Create(string kind,string region)
    {
        if(!IsKind(kind)||!Regions08.Contains(region)||(kind=="free-warp"&&region.Length!=0))throw new SafeError("INVALID_IMPORT");
        var fields=Enumerable.Repeat("",88).ToArray();
        fields[0]="33";fields[1]=kind;fields[2]=Title(kind)+(region.Length>0?" · "+region:"");fields[21]=region;
        fields[31]=fields[33]=fields[36]="0";fields[34]="1";
        fields[87]=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new{sshUser="",sshPass="",socksUser="",socksPass=""}));
        return "rovunet://"+Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join('|',fields)));
    }
    public static ParsedLink Descriptor(Profile profile)
    {
        _=Region(profile.Raw);
        return new(profile.Name,Title(Kind(profile.Raw)),new JsonObject{["protocol"]="rovunet-free",["settings"]=new JsonObject()});
    }
    // The broker authenticates established TCP remote peers before changing routes.
    // Standalone Psiphon can otherwise select a QUIC outer tunnel for which Windows
    // UDP endpoint tables expose no remote address. Restrict only the TUN session;
    // normal local-proxy and country-selection sessions retain upstream defaults.
    public static string? TunPsiphonConfig(string raw,bool requireTunPeers)
        =>requireTunPeers&&Kind(raw)=="free-psiphon"?JsonSerializer.Serialize(new{
            LimitTunnelProtocols=new[]{"SSH","OSSH","TLS-OSSH","UNFRONTED-MEEK-OSSH","UNFRONTED-MEEK-HTTPS-OSSH","UNFRONTED-MEEK-SESSION-TICKET-OSSH","SHADOWSOCKS-OSSH","FRONTED-MEEK-OSSH","FRONTED-MEEK-CDN-OSSH","FRONTED-MEEK-HTTP-OSSH","FRONTED-MEEK-CDN-HTTP-OSSH"},
            DisableTactics=true}):null;
    public static string[] Arguments(string raw,int warpPort,int exitPort,string state,string psiphon,string? tunPsiphonConfig=null)
    {
        string region=Region(raw),kind=Kind(raw);
        if(warpPort is <1 or >65535||exitPort is <1 or >65535||warpPort==exitPort)throw new SafeError("LOCAL_PROXY_PORT_INVALID");
        List<string> args=["--bind","127.0.0.1:"+(kind=="free-psiphon"?exitPort:warpPort),
            "--config",Path.Combine(state,"aether.toml"),"--masque-config",Path.Combine(state,"masque.toml")];
        if(UsesWarp(kind))args.AddRange(["--masque","--h2","--turbo","-4","--tls-verify"]);
        if(kind!="free-warp"){
            args.AddRange([kind=="free-psiphon"?"--psiphon-only":"--psiphon","--psiphon-bind","127.0.0.1:"+exitPort,"--psiphon-dir",Path.Combine(state,"psiphon"),"--psiphon-bin",psiphon]);
            if(region.Length>0)args.AddRange(["--psiphon-region",region]);
            if(kind=="free-psiphon"&&!string.IsNullOrEmpty(tunPsiphonConfig))args.AddRange(["--psiphon-config",tunPsiphonConfig]);
        }
        return args.ToArray();
    }
}
