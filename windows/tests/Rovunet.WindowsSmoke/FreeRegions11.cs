using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

namespace Rovunet.WindowsSmoke;
internal static class FreeRegions11
{
    static async Task<string> Country(HttpClient http,string target,bool trace)
    {
        try{
            using var response=await http.GetAsync(target,HttpCompletionOption.ResponseHeadersRead);
            if(!response.IsSuccessStatusCode)return "";
            using var stream=await response.Content.ReadAsStreamAsync();
            using var reader=new StreamReader(stream);char[] chars=new char[4096];int n=await reader.ReadBlockAsync(chars.AsMemory());
            string value=new(chars,0,n);
            if(trace)value=value.Split('\n').FirstOrDefault(line=>line.StartsWith("loc=",StringComparison.Ordinal))?[4..].Trim()??"";
            else value=value.Trim();
            return value.Length==2&&value.All(c=>c is >= 'A' and <= 'Z')?value:"";
        }catch{return "";}
    }

    internal static async Task<int> Run(string report)
    {
        if(!Path.IsPathFullyQualified(report)||File.Exists(report))return 12;
        var entries=FreeRoutes08.Regions.Where(r=>r.Length==2).SelectMany(region=>new[]{"free-psiphon","free-warp-psiphon"}.Select(kind=>(kind,region))).ToArray();
        using var limit=new SemaphoreSlim(3);
        async Task<object> Check(string kind,string region)
        {
            await limit.WaitAsync();
            try{
                var attempts=new List<object>();
                bool passed=false;
                for(int round=1;round<=2&&!passed;round++){
                    string error="",primary="",secondary="";bool connected=false,stopped=false;
                    try{
                        await using var agent=new AgentClient(probeOnly:true);
                        try{
                            await agent.Start();
                            var reply=await agent.Send(new(){Action="connect",Profile=Importer.Single(FreeRoutes08.Create(kind,region)),SystemProxy=false});
                            connected=reply.State=="connected";error=reply.Error;
                            if(connected){
                                using var http=new HttpClient(new SocketsHttpHandler{UseProxy=true,Proxy=new WebProxy("http://127.0.0.1:"+reply.HttpPort),AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
                                primary=await Country(http,"https://www.cloudflare.com/cdn-cgi/trace",true);
                                secondary=await Country(http,"https://ipinfo.io/country",false);
                            }
                        }catch(SafeError e){error=e.Code;}catch(Exception e){error=e.GetType().Name;}
                        finally{try{stopped=(await agent.Send(new(){Action="disconnect"})).State=="disconnected";}catch{}}
                    }catch(SafeError e){error=e.Code;stopped=false;}
                    passed=connected&&stopped&&primary==region&&(secondary.Length==0||secondary==region);
                    attempts.Add(new{round,connected,stopped,primary,secondary,error,passed});
                    if(!passed&&round==1)await Task.Delay(1500);
                }
                return new{kind,region,passed,attempts};
            }finally{limit.Release();}
        }
        var results=await Task.WhenAll(entries.Select(x=>Check(x.kind,x.region)));
        File.WriteAllText(report,JsonSerializer.Serialize(new{requested=entries.Length,checks=results,actualEgress=true,systemProxy=false},new JsonSerializerOptions{WriteIndented=true}));
        return 0; // The report, not this process code, is country acceptance evidence.
    }

    internal static async Task<int> RunUdp(string report)
    {
        var checks=new Dictionary<string,bool>();string error="";
        try{
            var addresses=await Dns.GetHostAddressesAsync("stun.cloudflare.com");
            var target=addresses.First(a=>a.AddressFamily==AddressFamily.InterNetwork);
            await using var agent=new AgentClient(probeOnly:true);
            await agent.Start();
            try{
                var reply=await agent.Send(new(){Action="connect",EnableUdp=true,Profile=Importer.Single(FreeRoutes08.Create("free-warp","")),SystemProxy=false});
                checks["warp_connected"]=reply.State=="connected";error=reply.Error;
                if(reply.State=="connected"){
                    checks["warp_dns_payload"]=await SocksDatagram11.VerifyDns(reply.SocksPort,CancellationToken.None);
                    var q=SocksDatagram11.StunQuery();
                    checks["warp_non_dns_stun_payload"]=SocksDatagram11.StunAnswer(q,await SocksDatagram11.Exchange(reply.SocksPort,target,3478,q,CancellationToken.None));
                }
            }finally{checks["warp_stopped"]=(await agent.Send(new(){Action="disconnect"})).State=="disconnected";}
            foreach(var kind in new[]{"free-psiphon","free-warp-psiphon"}){
                await using var blocked=new AgentClient(probeOnly:true);await blocked.Start();
                var result=await blocked.Send(new(){Action="connect",EnableUdp=true,Profile=Importer.Single(FreeRoutes08.Create(kind,"")),SystemProxy=false});
                checks[kind+"_udp_explicitly_rejected"]=result.State!="connected"&&result.Error=="UDP_UPSTREAM_NOT_VERIFIED";
            }
        }catch(SafeError e){error=e.Code;}catch(Exception e){error=e.GetType().Name;}
        bool pass=error.Length==0&&checks.Count==6&&checks.Values.All(x=>x);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed=pass,checks,error,psiphonRawUdpSupported=false},new JsonSerializerOptions{WriteIndented=true}));
        return pass?0:1;
    }
}
