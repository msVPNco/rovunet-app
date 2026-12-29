using System.IO;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    // Only called by the isolated CI command, before actual user data is opened.
    internal bool RunFreeCheckpoint23(string report)
    {
        var checks=new Dictionary<string,bool>();
        string dir=Path.GetDirectoryName(report)!;Directory.CreateDirectory(dir);
        string store=Path.Combine(dir,"private-fixture");
        string error="";
        try{
            checks["official_free_enabled"]=RovunetFreeCatalog.Enabled&&PublicFeed.Presets.Any(p=>p.Key=="rovunet");
            var uri=SubscriptionUrls.Validate(RovunetFreeCatalog.Url);
            var first=new FreeCatalogCheckpoint(DateTimeOffset.UtcNow.AddMinutes(-2),new string('a',64));
            var later=new FreeCatalogCheckpoint(first.GeneratedAt.AddSeconds(1),new string('b',64));
            var older=new FreeCatalogCheckpoint(first.GeneratedAt.AddSeconds(-1),new string('c',64));
            var conflicting=new FreeCatalogCheckpoint(first.GeneratedAt,new string('d',64));
            string linkA="socks5://127.0.0.1:19021#SyntheticA",linkB="socks5://127.0.0.1:19022#SyntheticB";
            CompatibleImport Batch(string link)=>PublicFeed.PreviewUpdate(uri.AbsoluteUri,link,true);
            var manual=Importer.Single("socks5://127.0.0.1:19023#Manual");
            data.Profiles=[manual];data.Subscriptions=[];data.OfficialFreeCheckpoint=null;
            storeSaveFixture28=()=>PrivateStore.SaveIn(store,"profiles.dpapi",data);
            CommitPublicBatch28(uri,Batch(linkA),"Free fixture",officialCheckpoint:first);
            string id=data.Subscriptions.Single().Id;
            var saved=PrivateStore.LoadFrom<UserData>(store,"profiles.dpapi")!;
            checks["checkpoint_and_members_commit_together"]=saved.OfficialFreeCheckpoint==first&&saved.Profiles.Count==2;
            string initial=JsonSerializer.Serialize(data.Profiles);
            bool Rejected(Action action,string code){
                try{action();return false;}catch(SafeError e){return e.Code==code;}
            }
            checks["older_commit_refused"]=Rejected(()=>CommitPublicBatch28(uri,Batch(linkB),"Free fixture",id,older),"ROVUNET_FREE_UNVERIFIED");
            checks["conflicting_commit_refused"]=Rejected(()=>CommitPublicBatch28(uri,Batch(linkB),"Free fixture",id,conflicting),"ROVUNET_FREE_UNVERIFIED");
            checks["missing_commit_refused"]=Rejected(()=>CommitPublicBatch28(uri,Batch(linkB),"Free fixture",id),"ROVUNET_FREE_UNVERIFIED");
            var partial=PublicFeed.Preview(linkA+"\nfuture-protocol://example.invalid",true);
            checks["partial_manual_import_refused"]=Rejected(()=>CommitPublicBatch28(uri,partial,"Free fixture",id,later),"INVALID_IMPORT");
            checks["rejections_leave_collection_and_checkpoint"]=data.OfficialFreeCheckpoint==first&&JsonSerializer.Serialize(data.Profiles)==initial;
            storeSaveFixture28=()=>throw new IOException("synthetic save failure");
            bool failed=false;try{CommitPublicBatch28(uri,Batch(linkB),"Free fixture",id,later);}catch(IOException){failed=true;}
            checks["failed_nonempty_save_rolls_back"]=failed&&data.OfficialFreeCheckpoint==first&&JsonSerializer.Serialize(data.Profiles)==initial;
            failed=false;try{CommitPublicBatch28(uri,new CompatibleImport(),"Free fixture",id,later);}catch(IOException){failed=true;}
            checks["failed_empty_save_rolls_back"]=failed&&data.OfficialFreeCheckpoint==first&&JsonSerializer.Serialize(data.Profiles)==initial;
            storeSaveFixture28=()=>PrivateStore.SaveIn(store,"profiles.dpapi",data);
            CommitPublicBatch28(uri,new CompatibleImport(),"Free fixture",id,later);
            saved=PrivateStore.LoadFrom<UserData>(store,"profiles.dpapi")!;
            checks["authenticated_empty_keeps_source_and_manual_profile"]=saved.OfficialFreeCheckpoint==later&&saved.Subscriptions.Single().Id==id&&saved.Profiles.Single().Id==manual.Id;
            // The real DPAPI writer must not allow queued older view preferences
            // to overwrite the later protected transaction, even if they run last.
            var queued=new List<Task>();
            for(int i=0;i<32;i++)
                queued.Add(PrivateStore.SaveInBackground(store,"ordering.dpapi",new UserData{OfficialFreeCheckpoint=first,SelectedId="old-view-"+i}));
            PrivateStore.SaveIn(store,"ordering.dpapi",new UserData{OfficialFreeCheckpoint=later,SelectedId="committed-new"});
            Task.WhenAll(queued).Wait(TimeSpan.FromSeconds(60));
            var finalOrder=PrivateStore.LoadFrom<UserData>(store,"ordering.dpapi")!;
            checks["queued_views_cannot_overwrite_committed_checkpoint"]=queued.All(t=>t.IsCompletedSuccessfully)&&finalOrder.OfficialFreeCheckpoint==later&&finalOrder.SelectedId=="committed-new";
            checks["retired_members_cannot_return_from_stale_preview"]=Rejected(()=>CommitPublicBatch28(uri,Batch(linkA),"Free fixture",id,first),"ROVUNET_FREE_UNVERIFIED")&&data.Profiles.Count==1;
            var restarted=new MainWindow(saved,true);
            try{
                restarted.storeSaveFixture28=()=>{};
                checks["reloaded_store_rejects_replayed_catalog"]=Rejected(()=>restarted.CommitPublicBatch28(uri,Batch(linkA),"Free fixture",id,first),"ROVUNET_FREE_UNVERIFIED")&&saved.Profiles.Count==1;
            }finally{restarted.Close();}
            var a=new Uri("https://a.example.test/sub/a.json");var b=new Uri("https://b.example.test/sub/b.json");
            List<Profile> Fixture(int start,int count)=>Enumerable.Range(start,count).Select(n=>Importer.Single($"socks5://127.0.0.1:{20000+n}#Synthetic{n}")).ToList();
            CommitSubscription20(a,Fixture(20,5),"Private A");
            CommitSubscription20(b,Fixture(40,2),"Private B");
            string aid=Importer.Fingerprint(a.AbsoluteUri),bid=Importer.Fingerprint(b.AbsoluteUri);
            var priorA=data.Profiles.Where(p=>p.SourceId==aid).ToArray();
            string erased=priorA.Last().Id;
            data.SelectedId=erased;data.PingMeasurements[erased]=new();data.Measurements[erased]=new();
            var changed=Fixture(20,3);changed[0].ItemId=priorA[0].ItemId;changed[0].Name="Renamed";
            CommitSubscription20(a,changed,"Private A");
            checks["private_5_to_3_same_id_renamed"]=data.Profiles.Count(p=>p.SourceId==aid)==3&&data.Profiles.Any(p=>p.Id==priorA[0].Id&&p.Name=="Renamed");
            checks["retired_caches_and_selection_clean"]=data.SelectedId!=erased&&!data.PingMeasurements.ContainsKey(erased)&&!data.Measurements.ContainsKey(erased);
            checks["private_partial_preserved"]=Rejected(()=>CommitPublicBatch28(a,partial,"Private A",aid),"INVALID_IMPORT")&&data.Profiles.Count(p=>p.SourceId==aid)==3;
            CompatibleImport Snapshot(int start,int count)=>Batch(string.Join("\n",Fixture(start,count).Select(p=>p.Raw)));
            FreeCatalogCheckpoint At(int n)=>new(later.GeneratedAt.AddSeconds(n),new string((char)('a'+n),64));
            CommitPublicBatch28(uri,Snapshot(100,6),"Free",id,At(1));
            CommitPublicBatch28(uri,Snapshot(100,12),"Free",id,At(2));
            checks["free_grows_6_to_12"]=data.Profiles.Count(p=>p.SourceId==id)==12;
            data.Subscriptions.Add(new(){Id="duplicate-official",Url=uri.AbsoluteUri,PublicSource="rovunet",Name="Legacy"});
            var retired=Fixture(400,1).Single();retired.SourceId="duplicate-official";data.Profiles.Add(retired);
            CommitPublicBatch28(uri,Snapshot(106,6),"Free",id,At(3));
            CommitPublicBatch28(uri,Snapshot(106,6),"Free",id,At(3));
            var final=PrivateStore.LoadFrom<UserData>(store,"profiles.dpapi")!;
            checks["free_12_to_6_repeat_reload_no_alias"]=final.Subscriptions.Count==3&&final.Profiles.Count==12&&final.Profiles.Where(p=>p.SourceId==id).Select(p=>p.Raw).ToHashSet().SetEquals(Fixture(106,6).Select(p=>p.Raw))&&final.Profiles.All(p=>p.Id!=retired.Id);
            checks["independent_private_and_manual_untouched"]=final.Profiles.Any(p=>p.Id==manual.Id)&&final.Profiles.Count(p=>p.SourceId==bid)==2&&final.Profiles.Count(p=>p.SourceId==aid)==3;
            foreach(var preset in PublicFeed.Presets.Where(p=>p.Key is "mahsa" or "anonymous")){
                var address=new Uri(preset.Url);
                var sid=Importer.Fingerprint(address.AbsoluteUri);
                var start=preset.Key=="mahsa"?1000:2000;
                CommitPublicBatch28(address,Snapshot(start,5),preset.Key);
                var partialUpdate=Snapshot(start+4,3);
                partialUpdate.Reject("UNSUPPORTED_PROTOCOL");
                CommitPublicBatch28(address,partialUpdate,preset.Key,sid);
                CommitPublicBatch28(address,Snapshot(start+5,2),preset.Key,sid);
                var actual=PrivateStore.LoadFrom<UserData>(store,"profiles.dpapi")!;
                checks[preset.Key+"_5_partial_3_then_2"]=actual.Profiles.Where(p=>p.SourceId==sid).Select(p=>p.Raw)
                    .SequenceEqual(Fixture(start+5,2).Select(p=>p.Raw))&&actual.Subscriptions.Count(s=>s.Id==sid)==1;
                checks[preset.Key+"_other_sources_unchanged"]=actual.Profiles.Count(p=>p.SourceId==id)==6&&actual.Profiles.Count(p=>p.SourceId==aid)==3&&actual.Profiles.Any(p=>p.Id==manual.Id);
            }
        }catch(Exception e){error=e is SafeError safe?safe.Code:e.GetType().Name;checks["unexpected_exception"]=false;}
        finally{storeSaveFixture28=null;}
        bool passed=checks.Count>=12&&checks.Values.All(x=>x);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,error,synthetic=true,privateFixture=true,realCatalogSignatureTestedSeparately=true}));
        return passed;
    }
}
