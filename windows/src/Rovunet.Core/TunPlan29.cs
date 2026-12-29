using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Rovunet.Core;
// Separate privileged-broker contract. Never add these fields to native feed v1.
public sealed class TunRequest29
{
    public int Version{get;set;}=1;
    public string Action{get;set;}="status";
    public Guid Session{get;set;}
    public int SocksPort{get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ExtraEnginePid{get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int FreeEnginePid{get;set;}
    public string[] Peers{get;set;}=[];
    public bool KillSwitch{get;set;}
    public bool EnableUdp{get;set;}
    public int Mtu { get; set; }
    public bool ExperimentalAcknowledged{get;set;}
    /// <summary>Keep on-link LAN destinations reachable even when the kill switch is on.</summary>
    public bool BypassLan{get;set;}=true;
    /// <summary>Pin the TUN adapter's DNS to the tunnel resolver.</summary>
    public bool DnsProtection{get;set;}=true;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ipv4DnsOnly{get;set;}
    /// <summary>Allow-list of executable names that use the tunnel; empty means all traffic.</summary>
    public string[] SplitApps{get;set;}=[];
    public override string ToString()=>"NetworkBrokerRequest(redacted)";
}
public sealed class TunReply29
{
    public Guid Session{get;set;}
    public string State{get;set;}="inactive";
    public string Error{get;set;}="";
    public bool TunReady{get;set;}
    public bool ProtectionInstalled{get;set;}
    public bool TrafficVerified{get;set;}
    public bool UdpForwarding{get;set;}
    public int Mtu { get; set; }
}
public static class TunPlan29
{
    // Wire v3 belongs to the managed Free engine. Only the lab uses v4.
    public const int DefaultMtu = 1400;
    public static ReadOnlySpan<int> MtuCandidates => [DefaultMtu, 1360, 1280];
    public static int EffectiveMtu(int mtu) => mtu == 0 ? DefaultMtu
        : MtuCandidates.Contains(mtu) ? mtu : throw new SafeError("BROKER_REQUEST_REJECTED");
    public const string Adapter="Rovunet-TUN";
    // Largest broker request frame: 64 app names of up to 260 characters plus
    // the fixed fields. The pipe reader refuses anything larger before allocating.
    public const int MaxFrame=32768;
    // Match the pinned Xray adapter-name identifier (tun_windows.go). This is
    // an identifier, never a cryptographic trust or authentication primitive.
    public static Guid AdapterGuid=>new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(Adapter)));
    public const string Gateway4="172.31.255.1";
    public const string Gateway6="fdab:726f:7675::1";
    // Keep Windows DNS on the virtual subnet. A public resolver can also be
    // the upstream tunnel peer, whose host route deliberately bypasses TUN.
    public const string Resolver4="172.31.255.2";
    public const string Resolver6="fdab:726f:7675::2";
    public static async Task<IPAddress[]> ResolvePeerAddresses(Profile profile,CancellationToken stop)
    {
        var target=CollectionActions.ServerTarget(profile,tcpOnly:false)??throw new SafeError("TUN_PEER_REQUIRED");
        if(IPAddress.TryParse(target.Host,out var ip))return [ip];
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try{
            var addresses=await Dns.GetHostAddressesAsync(target.Host,timeout.Token);
            if(addresses.Length>0)return addresses;
        }catch(System.Net.Sockets.SocketException){}
        catch(OperationCanceledException)when(!stop.IsCancellationRequested){}
        throw new SafeError("TUN_PEER_UNRESOLVED");
    }
    public static IPAddress[] Validate(TunRequest29 request)=>ValidateInternal(request,false);
    public static IPAddress[] ValidateLab(TunRequest29 request)=>ValidateInternal(request,true);
    static IPAddress[] ValidateInternal(TunRequest29 request,bool lab)
    {
        if(request.Ipv4DnsOnly&&(lab||request.Action!="start"||!request.DnsProtection||request.SplitApps?.Length!=0))
            throw new SafeError("BROKER_REQUEST_REJECTED");
        // v4 is reserved for NetworkLab. v5 is the installed broker with explicit MTU and pinned peers.
        if(lab ? request.Version is 3 or 5||request.FreeEnginePid!=0||request.ExtraEnginePid!=0||request.SplitApps?.Length!=0||!request.DnsProtection||!request.BypassLan : request.Version==4)
            throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.Version==5&&(request.FreeEnginePid!=0||request.SplitApps?.Length!=0||request.KillSwitch||!request.DnsProtection))throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.ExtraEnginePid<0 || request.ExtraEnginePid!=0 && (request.Action!="start"||!request.KillSwitch))throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.FreeEnginePid<0||request.FreeEnginePid!=0&&(request.Version!=3||request.Action!="start"||request.ExtraEnginePid!=0||request.Peers?.Length!=0)||request.Version==3&&request.FreeEnginePid==0)throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.Version is 4 or 5 ? request.Mtu==0||request.Action!="start" : request.Mtu!=0)throw new SafeError("BROKER_REQUEST_REJECTED");
        _=EffectiveMtu(request.Mtu);
        if(request.Version is not(1 or 2 or 3 or 4 or 5)||request.Version==1&&request.EnableUdp||request.Session==Guid.Empty||request.Peers==null||request.Action is not("start" or "stop" or "status" or "recover"))throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.Action!="start"){if(request.Peers.Length!=0||request.SocksPort!=0||request.KillSwitch||request.EnableUdp||request.SplitApps.Length!=0||!request.BypassLan||!request.DnsProtection)throw new SafeError("BROKER_REQUEST_REJECTED");return [];}
        if(request.ExperimentalAcknowledged!=true||request.SocksPort is <1024 or >65535||(request.FreeEnginePid==0?request.Peers.Length is <1 or >16:request.Peers.Length!=0))throw new SafeError("BROKER_REQUEST_REJECTED");
        // Kill switch blocks every non-tunnel path; split tunnelling deliberately
        // keeps non-selected apps on the physical path. Combining them would
        // silently cut those apps off, so the combination is refused.
        // A kill switch without tunnel DNS would block name resolution entirely.
        if(request.KillSwitch&&!request.DnsProtection)throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.KillSwitch&&request.SplitApps.Length>0)throw new SafeError("BROKER_REQUEST_REJECTED");
        if(request.SplitApps.Length>64)throw new SafeError("BROKER_REQUEST_REJECTED");
        foreach(string app in request.SplitApps){
            if(string.IsNullOrWhiteSpace(app)||app.Length>260||app.Any(c=>char.IsControl(c)||c is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))throw new SafeError("BROKER_REQUEST_REJECTED");
        }
        var peers=new HashSet<IPAddress>();foreach(string text in request.Peers){
            if(text==null||text.Length>45||!IPAddress.TryParse(text,out var ip)||ip.Equals(IPAddress.Parse(Resolver4))||ip.Equals(IPAddress.Parse(Resolver6))||ip.IsIPv4MappedToIPv6||IPAddress.IsLoopback(ip)||ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any)||ip.IsIPv6Multicast||ip.IsIPv6LinkLocal||ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&ip.GetAddressBytes()[0]>=224||ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetworkV6&&ip.ScopeId!=0)throw new SafeError("BROKER_REQUEST_REJECTED");
            if(!peers.Add(ip))throw new SafeError("BROKER_REQUEST_REJECTED");
        }return peers.ToArray();
    }
    // Reachability probe for the installed service. The frame contract rejects an
    // empty Session for every action, a bare status included, and the broker drops
    // such a client without answering, which the caller can only read as "service
    // unavailable". Status ignores the session, so a throwaway one satisfies the
    // contract without claiming ownership of a tunnel.
    public static TunRequest29 Probe()=>new(){Action="status",Session=Guid.NewGuid()};
    public static bool PreferIpv4(bool v4a,bool v6a,bool v4b,bool v6b)=>(v4a||v4b)&&!v6a&&!v6b;

    public static string Config(int socksPort,bool enableUdp=false,string[]? splitApps=null,bool dnsProtection=true,int mtu=0,bool ipv4DnsOnly=false)
    {
        splitApps??=[];
        if(socksPort is <1024 or >65535)throw new SafeError("BROKER_REQUEST_REJECTED");
        // Routing/DNS ownership and persistent WFP are managed by the broker.
        // Xray's dynamic autoSystemWfpBlockLeak is not a crash-safe kill switch.
        var outbounds=new JsonArray(
            new JsonObject{["tag"]="selected-tunnel",["protocol"]="socks",["settings"]=new JsonObject{["servers"]=new JsonArray(new JsonObject{["address"]="127.0.0.1",["port"]=socksPort})}},
            new JsonObject{["tag"]="dns-query",["protocol"]="dns",["settings"]=new JsonObject{["network"]="tcp",["nonIPQuery"]="drop"}});
        if(!enableUdp)outbounds.Add(new JsonObject{["tag"]="unsupported-udp",["protocol"]="blackhole",["settings"]=new JsonObject()});
        var rules=new JsonArray(
            new JsonObject{["type"]="field",["inboundTag"]=new JsonArray("resolver"),["outboundTag"]="selected-tunnel"},
            new JsonObject{["type"]="field",["inboundTag"]=new JsonArray("system-tun"),["port"]="53",["outboundTag"]="dns-query"});
        if(splitApps.Length>0)
        {
            // Allow-list: only the selected executables enter the tunnel, and
            // everything else keeps the physical path.
            var names=new JsonArray();foreach(string app in splitApps)names.Add(app);
            if(!enableUdp)rules.Add(new JsonObject{["type"]="field",["process"]=names.DeepClone(),["network"]="udp",["outboundTag"]="unsupported-udp"});
            rules.Add(new JsonObject{["type"]="field",["process"]=names,["outboundTag"]="selected-tunnel"});
            rules.Add(new JsonObject{["type"]="field",["network"]="tcp,udp",["outboundTag"]="direct"});
            outbounds.Add(new JsonObject{["tag"]="direct",["protocol"]="freedom",["settings"]=new JsonObject()});
        }
        else if(!enableUdp)rules.Add(new JsonObject{["type"]="field",["network"]="udp",["outboundTag"]="unsupported-udp"});
        var tunSettings=new JsonObject{
            ["name"]=Adapter,["desc"]="Rovunet experimental TCP and DNS tunnel",["mtu"]=EffectiveMtu(mtu),
            ["gateway"]=new JsonArray(Gateway4+"/30",Gateway6+"/126"),
            // Split mode has a freedom outbound. Bind it to the physical NIC
            // so its own connection cannot be captured by the TUN routes.
            ["autoOutboundsInterface"]=splitApps.Length>0?"auto":""
        };
        // The Windows TUN engine sets DNS for both families during startup,
        // even with an empty list. Give it the intended values from the start.
        if(dnsProtection)tunSettings["dns"]=new JsonArray(Resolver4,Resolver6);
        var config=new JsonObject{
            ["log"]=new JsonObject{["loglevel"]="none"},
            // Both resolvers are HTTPS endpoints on the selected SOCKS outbound.
            // No OS lookup of the DoH host, localhost resolver or direct fallback.
            // Queries are sequential: 1.1.1.1 answers first and 1.0.0.1 is only
            // tried after it fails. Parallel DoH opened two TLS/HTTP2 connections
            // through the single-path tunnel at once; slow VLESS/WS routes then
            // starved every inner request until the 18s probe timed out. One
            // sequential server keeps a single keep-alive connection per lookup.
            ["dns"]=new JsonObject{["tag"]="resolver",["enableParallelQuery"]=false,
                ["servers"]=new JsonArray(
                    new JsonObject{["address"]="https://1.1.1.1/dns-query",["timeoutMs"]=8000},
                    new JsonObject{["address"]="https://1.0.0.1/dns-query",["timeoutMs"]=8000})},
            ["inbounds"]=new JsonArray(new JsonObject{["tag"]="system-tun",["protocol"]="tun",["settings"]=tunSettings}),
            ["outbounds"]=outbounds,
            ["routing"]=new JsonObject{["domainStrategy"]="AsIs",["rules"]=rules}
        };
        // Preserve both adapter families, resolver IPs and tunnel routes. Only the
        // protected resolver's answer policy changes for this single session.
        if(ipv4DnsOnly&&dnsProtection&&splitApps.Length==0)
            config["dns"]!["queryStrategy"]="UseIPv4";
        return config.ToJsonString();
    }
}
