using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Rovunet.Core;

namespace Rovunet.Platform;

public sealed record QuickPingTarget(string Host,int Port,bool Tcp)
{
    public override string ToString()=>"QuickPingTarget(redacted)";
}

// TCP endpoint ping; UDP requires its own authenticated protocol handshake.
// Neither branch changes OS routes/proxy/TUN or performs a destination HTTPS GET.
public static class QuickPing
{
    public static readonly TimeSpan Budget=TimeSpan.FromSeconds(3);
    public static bool IsQuickStage(string stage)=>stage is "tcp" or "icmp" or "ping-unavailable"||stage.StartsWith("udp-",StringComparison.Ordinal);
    public static QuickPingTarget? Target(Profile profile)
    {
        try {
            if(ProfileEditing.IsNative(profile.Raw)){
                var f=TransportPlan.Normalize(Importer.Fields(profile.Raw));
                if(f[1]=="xray")return Target(MacProtocols.Single(Importer.Decode(f[84])));
                if(ProfileEditing.IsDns(profile)){
                    var ep=DnsProbe.Endpoint(TransportPlan.SlipResolver(f[4].Split(',')[0]).Address);
                    bool tcp=ResolverScan.TransportChoices(f).Contains("tcp")&&(f[22]=="tcp"||ResolverScan.Family(f)=="soar"&&f[81]=="only");
                    return new(ep.Address.ToString(),ep.Port,tcp);
                }
                if(f[1]=="doh"&&Uri.TryCreate(f[21],UriKind.Absolute,out var doh))return new(doh.IdnHost,doh.Port,true);
                if(CollectionActions.TcpTarget(profile) is {} native)return new(native.Host,native.Port,true);
            }
            if(profile.OvpnConfig.Length>0&&CollectionActions.TcpTarget(profile) is {} remote)
                return new(remote.Host.Trim('"','[',']'),remote.Port,MacOpenVpn.FirstRemoteUsesTcp(profile.OvpnConfig));
            var ext=MacProtocols.Extended(profile.Raw);
            if(ext==null&&CollectionActions.TcpTarget(profile) is {} tcpEndpoint)return new(tcpEndpoint.Host,tcpEndpoint.Port,true);
            var outbound=(ext??CoreLinks.Parse(profile.Raw)).Outbound;
            var settings=outbound["settings"];
            if(settings?["peers"]?[0]?["endpoint"]?.ToString() is {} peer&&Uri.TryCreate("udp://"+peer,UriKind.Absolute,out var wire))return new(wire.IdnHost.Trim('[',']'),wire.Port,false);
            var server=settings?["servers"]?[0]??settings?["vnext"]?[0]??settings;
            string? host=(server?["address"]??server?["server"])?.ToString();
            if(string.IsNullOrWhiteSpace(host)||server?["port"] is not {} portNode||!int.TryParse(portNode.ToString(),out int port)||port is <1 or >65535)return null;
            string network=outbound["streamSettings"]?["network"]?.ToString()??"";
            string protocol=outbound["protocol"]?.ToString()??"";
            bool udp=(ext?.Protocol=="TrustTunnel"&&settings?["quic"]?.GetValue<bool>()==true)||ext?.Protocol is "AmneziaWG" or "WireGuard"||network is "quic" or "kcp" or "hysteria" or "hysteria2"||protocol is "wireguard" or "hysteria2" or "tuic"||settings?["transport"]?.ToString().Equals("UDP",StringComparison.OrdinalIgnoreCase)==true;
            return new(host.Trim('[',']'),port,!udp);
        }catch{return null;}
    }
    // A DNS tunnel's resolver, Tor bridge and a chain's outer hop are not
    // evidence of the server country. Never resolve a name for presentation.
    public static string ServerHost(Profile profile)
    {
        try{
            if(ChainProfiles.IsChain(profile.Raw))return "";
            if(ProfileEditing.IsNative(profile.Raw)){
                if(ProfileEditing.IsDns(profile)||Importer.Fields(profile.Raw)[1] is "doh" or "snowflake" or "tor")return "";
            }
            return Target(profile)?.Host.Trim('[',']').TrimEnd('.')??"";
        }catch{return "";}
    }

    public static Task<Measurement> Run(Profile profile,CancellationToken cancellation)=>Run(profile,cancellation,null);
    public static async Task<Measurement> Run(Profile profile,CancellationToken cancellation,Action<IPAddress>? connected)
    {
        cancellation.ThrowIfCancellationRequested();
        var target=Target(profile);
        if(target==null)return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);deadline.CancelAfter(Budget);
        string kind=target.Tcp?"tcp":"udp-handshake-failed";var clock=Stopwatch.StartNew();
        Measurement Result(bool pass,long ms)=>new(false,ms,DateTimeOffset.UtcNow,kind,pass?1:0,1);
        try {
            if(target.Tcp){
                using var tcp=new TcpClient();await tcp.ConnectAsync(target.Host,target.Port,deadline.Token);
                var measurement=Result(true,Math.Max(1,clock.ElapsedMilliseconds));
                if(connected!=null && tcp.Client.RemoteEndPoint is IPEndPoint peer)connected(peer.Address);
                return measurement;
            }
            return await UdpHandshake.Run(profile,cancellation);
        }catch(OperationCanceledException)when(cancellation.IsCancellationRequested){throw;}
        catch(PlatformNotSupportedException){return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);}
        catch{return Result(false,clock.ElapsedMilliseconds);}
    }
}
