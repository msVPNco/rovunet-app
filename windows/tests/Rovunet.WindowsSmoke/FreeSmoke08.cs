using System.Net;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Desktop;
namespace Rovunet.WindowsSmoke;
internal static class FreeSmoke08
{
    internal static async Task<int> Run(string report)
    {
        if(!Path.IsPathFullyQualified(report)||File.Exists(report))return 12;
        var results=new List<object>();bool all=true;
        foreach(var kind in new[]{"free-warp","free-psiphon","free-warp-psiphon"}){
            string error="";bool connected=false,https=false,stopped=false;
            await using(var client=new AgentClient(probeOnly:true)){
                try{
                    await client.Start();
                    var reply=await client.Send(new(){Action="connect",Profile=Importer.Single(FreeRoutes08.Create(kind,"")),SystemProxy=false});
                    connected=reply.State=="connected";error=reply.Error;
                    if(connected){
                        using var http=new HttpClient(new SocketsHttpHandler{UseProxy=true,Proxy=new WebProxy("http://127.0.0.1:"+reply.HttpPort),AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
                        using var response=await http.GetAsync("https://example.com/",HttpCompletionOption.ResponseHeadersRead);
                        https=response.IsSuccessStatusCode;
                    }
                }catch(SafeError e){error=e.Code;}catch(Exception e){error=e.GetType().Name;}
                finally{try{stopped=(await client.Send(new(){Action="disconnect"})).State=="disconnected";}catch{}}
            }
            all&=connected&&https&&stopped;
            results.Add(new{kind,connected,https,stopped,error});
        }
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed=all,systemProxy=false,checks=results},new JsonSerializerOptions{WriteIndented=true}));
        return all?0:1;
    }
}
