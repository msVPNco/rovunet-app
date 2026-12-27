using System.Net;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;
namespace Rovunet.Desktop;
// Restricted to the CI command before user data is opened. No links, credentials,
// remote hostnames, catalog ids or trust material are ever written to evidence.
internal static class FreeCatalogProof17
{
    internal static async Task<bool> Run(string report)
    {
        bool enabled=RovunetFreeCatalog.Enabled,preset=false,authenticated=false,verified=false;
        int imported=0,attempted=0;string error="";
        var proxyBefore=new WinInetProxy().Read();
        try{
            preset=PublicFeed.Presets.Any(p=>p.Key=="rovunet");
            if(!enabled||!preset)throw new SafeError("ROVUNET_FREE_UNAVAILABLE");
            using var budget=new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var payload=await PublicFeed.Fetch(RovunetFreeCatalog.Url,budget.Token);
            var batch=PublicFeed.PreviewUpdate(RovunetFreeCatalog.Url,payload.Body,true);
            authenticated=true;imported=batch.Profiles.Count;
            foreach(var p in batch.Profiles.Where(p=>SupportPolicy.Allowed(p,true)&&CollectionProbePlan.IsDirect(p)).Take(3)){
                attempted++;
                try{
                    await using var agent=new AgentClient(probeOnly:true);
                    await agent.Start();
                    var ready=await agent.Send(new(){Action="connect",Profile=p,SystemProxy=false});
                    if(ready.State!="connected")continue;
                    var test=await agent.Send(new(){Action="probe",ProbeUrl="https://www.gstatic.com/generate_204",ProbeFallbacks=false,ProbeTimeoutMs=15000});
                    if(test.Verified){verified=true;break;}
                }catch(SafeError e){error=e.Code;}
            }
        }catch(SafeError e){error=e.Code;}
        catch(OperationCanceledException){error="CATALOG_DEADLINE";}
        catch{error="CATALOG_TEST_FAILED";}
        bool unchanged=new WinInetProxy().Read()==proxyBefore;
        bool passed=enabled&&preset&&authenticated&&imported>0&&verified&&unchanged;
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,enabled,preset,authenticated,imported,attempted,verified,unchanged,error}));
        return passed;
    }
}
