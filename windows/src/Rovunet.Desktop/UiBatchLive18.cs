using System.Diagnostics;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunBatchLive18(string report)
    {
        var samples=new List<object>();var checks=new Dictionary<string,bool>();int count=0,agreement=0;
        var before=new WinInetProxy().Read();string error="";
        try{
            networkFixtureMode=true;benchmarkActual18=true;storeSaveFixture28=()=>{};
            using var fetch=new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var body=await PublicFeed.Fetch(RovunetFreeCatalog.Url,fetch.Token);
            var batch=PublicFeed.PreviewUpdate(RovunetFreeCatalog.Url,body.Body,true);
            var members=batch.Profiles.Where(SharedProbe18.Supports).Take(12).ToList();count=members.Count;
            checks["signed_catalog_read"]=batch.Profiles.Count>0;
            if(count<2)throw new SafeError("NO_SUPPORTED_IMPORT");
            foreach(var p in members){p.CollectionId="live18";p.CollectionName="Live proof";}
            data.OpenCollectionId="live18";data.LatencyUrl="https://www.gstatic.com/generate_204";data.ProbeFallbacks=false;data.SelectedId=members[0].Id;
            HashSet<string>? previous=null;
            foreach(bool legacy in new[]{true,false}){
                benchmarkLegacy18=legacy;data.Profiles=members.ToList();data.PingMeasurements.Clear();data.Measurements.Clear();collectionRuns.Clear();Build();await Idle18();
                var watch=Stopwatch.StartNew();StartCollectionTest(members,1,false);await collectionTask!.WaitAsync(TimeSpan.FromMinutes(5));watch.Stop();
                var result=collectionRuns["live18"];var verified=result.Results.Where(x=>x.Value.Verified).Select(x=>x.Key).ToHashSet();
                string name=legacy?"preview17":"preview18";
                checks[name+"_complete"]=result.Completed==count&&!result.Cancelled&&result.Error.Length==0;
                checks[name+"_real_https"]=result.Passed>0;
                if(!legacy)checks["shared_core_used"]=result.SharedCores>0;
                if(previous==null)previous=verified;else {agreement=members.Count(p=>previous.Contains(p.Id)==verified.Contains(p.Id));checks["all_previously_verified_recovered"]=previous.IsSubsetOf(verified);}
                samples.Add(new{name,ms=watch.Elapsed.TotalMilliseconds,firstVerifiedMs=result.FirstPassMs,verified=result.Passed,completed=result.Completed,result.SharedCores,result.LegacyProbes,result.SequentialRetries});
            }
            checks["system_proxy_unchanged"]=new WinInetProxy().Read()==before;
        }catch(SafeError e){error=e.Code;checks["exception"]=false;}
        catch(Exception e){error=e.GetType().Name;checks["exception"]=false;}
        finally{
            if(currentCollection is{Running:true}){CancelCollectionTest();try{await collectionTask!.WaitAsync(TimeSpan.FromSeconds(20));}catch{checks["cleanup"]=false;}}
            benchmarkLegacy18=benchmarkActual18=false;networkFixtureMode=false;storeSaveFixture28=null;
        }
        // Report observed agreement; additionally require the candidate to recover
        // all preceding positive samples on this real network round.
        bool passed=checks.Count>=7&&checks.Values.All(x=>x);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,count,agreement,samples,error,scope="signed Rovunet Free / real remote TLS / same catalog and destination, no raw links or credentials"},new JsonSerializerOptions{WriteIndented=true}));
        return passed;
    }
}
