using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    // Runner-only explicit fixture: real installed broker, real Agent and adapter.
    internal async Task<bool> RunFreeTun11(string report)
    {
        var rows=new List<object>();bool all=true;
        var proxyBefore=new WinInetProxy().Read();
        string networkBefore=NetworkEnvironment30.Read();
        IPAddress? stun=null;try{stun=(await Dns.GetHostAddressesAsync("stun.cloudflare.com")).First(a=>a.AddressFamily==AddressFamily.InterNetwork);}catch{}
        async Task<byte[]> Datagram(IPAddress destination,int port,byte[] payload)
        {
            var adapter=NetworkInterface.GetAllNetworkInterfaces().Single(n=>n.OperationalStatus==OperationalStatus.Up&&Guid.TryParse(n.Id,out var id)&&id==TunPlan29.AdapterGuid);
            using var udp=new UdpClient(AddressFamily.InterNetwork);
            udp.Client.SetSocketOption(SocketOptionLevel.IP,(SocketOptionName)31,IPAddress.HostToNetworkOrder(adapter.GetIPProperties().GetIPv4Properties().Index));
            udp.Client.Bind(new IPEndPoint(IPAddress.Parse(TunPlan29.Gateway4),0));udp.Connect(destination,port);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            await udp.SendAsync(payload,timeout.Token);return (await udp.ReceiveAsync(timeout.Token)).Buffer;
        }
        networkFixtureMode=true;
        foreach(var test in new[]{("free-warp",false),("free-warp",true),("free-psiphon",false),("free-warp-psiphon",false)}){
            var checks=new Dictionary<string,bool>();string error="";
            try{
                data.Profiles=[Importer.Single(FreeRoutes08.Create(test.Item1,""))];data.SelectedId=data.Profiles[0].Id;
                data.UseSystemProxy=false;data.SystemTun=true;data.TunUdp=test.Item2;data.TunKillSwitch=false;data.DnsLeakProtection=true;data.BypassLan=true;data.SplitTunnelApps.Clear();
                Build();
                checks["broker_available"]=await NetworkTunClient.Available(CancellationToken.None);
                await Run(Connect);
                error=state.Error.Length>0?state.Error:lastError;
                checks["connected"]=state.State=="connected";
                checks["adapter_ready"]=tunSession?.IsActive==true;
                checks["https_bound_to_tun"]=state.Verified;
                if(tunSession?.IsActive==true){
                    var q=SocksDatagram11.DnsQuery();checks["dns_via_virtual_resolver"]=SocksDatagram11.DnsAnswer(q,await Datagram(IPAddress.Parse(TunPlan29.Resolver4),53,q));
                    if(test.Item2){
                        q=SocksDatagram11.StunQuery();
                        checks["non_dns_udp"]=stun!=null&&SocksDatagram11.StunAnswer(q,await Datagram(stun,3478,q));
                    }
                }
            }catch(SafeError e){error=e.Code;}catch(Exception e){error=e.GetType().Name;}
            finally{
                try{await Run(Disconnect);checks["stopped"]=state.State=="disconnected"&&tunSession==null;}catch{checks["stopped"]=false;}
                checks["adapter_removed"]=!NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up&&Guid.TryParse(n.Id,out var id)&&id==TunPlan29.AdapterGuid);
                checks["proxy_unchanged"]=new WinInetProxy().Read()==proxyBefore;
                checks["physical_network_unchanged"]=NetworkEnvironment30.Read()==networkBefore;
            }
            bool passed=error.Length==0&&checks.Count==(test.Item2?10:9)&&checks.Values.All(v=>v);
            all&=passed;rows.Add(new{kind=test.Item1,udp=test.Item2,passed,checks,error});
            File.WriteAllText(report,JsonSerializer.Serialize(new{passed=all,checks=rows,realAdapter=true,killSwitchTested=false},new JsonSerializerOptions{WriteIndented=true}));
        }
        networkFixtureMode=false;return all;
    }
}
