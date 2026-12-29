using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly Dictionary<string,SubscriptionUsage20> subscriptionUsage20=[];
    readonly HashSet<string> ownAccountSources20=[];
    readonly HashSet<string> updatingSubscriptions20=[];
    readonly System.Windows.Threading.DispatcherTimer usageRefresh20=new(){Interval=TimeSpan.FromMinutes(10)};
    readonly System.Windows.Threading.DispatcherTimer officialFreeRefresh=new(){Interval=TimeSpan.FromMinutes(10)};
    readonly CancellationTokenSource usageLifetime20=new();
    bool refreshingUsage20, refreshingOfficialFree;
    bool startupCardsStarted23;
    async Task RefreshStartupCards23()
    {
        if(startupCardsStarted23||closing||fixtureMode&&subscriptionFetchFixture28==null)return;
        startupCardsStarted23=true;
        // Only previously subscribed sources. Never add a feed on the user's behalf.
        // Snapshot once: a successful refresh replaces the Subscription instance.
        var saved=data.Subscriptions.DistinctBy(x=>x.Id).ToArray();
        await Task.Yield();
        async Task Lane(IEnumerable<Subscription> subscriptions)
        {
            foreach(var sub in subscriptions)
            {
                if(closing||usageLifetime20.IsCancellationRequested)return;
                if(!data.Subscriptions.Contains(sub)||PublicFeed.IsRemoved(sub.Url))continue;
                if(ManagedSource28(sub)?.Key=="rovunet"&&!RovunetFreeCatalog.Enabled)continue;
                await UpdateCollection20(sub.Id);
            }
        }
        // Independent, bounded lanes. Refresh each known public source once,
        // even in legacy stores with several aliases of the same subscription.
        var feeds=saved.Where(s=>ManagedSource28(s)!=null)
            .GroupBy(s=>ManagedSource28(s)!.Key)
            .Select(g=>Lane(g.Take(1))).ToList();
        feeds.Add(Lane(saved.Where(s=>ManagedSource28(s)==null)));
        await Task.WhenAll(feeds);
    }
    // Periodic refresh applies only to the owner's signed feed.
    async Task RefreshOfficialFree()
    {
        if(refreshingOfficialFree||fixtureMode||closing||busy||state.State is not ("disconnected" or "connected")||!RovunetFreeCatalog.Enabled)return;
        refreshingOfficialFree=true;
        try{
            foreach(var sub in data.Subscriptions.ToArray()){
                if(usageLifetime20.IsCancellationRequested)return;
                if(!data.Subscriptions.Contains(sub)||ManagedSource28(sub)?.Key!="rovunet")continue;
                await UpdateCollection20(sub.Id);
            }
        }finally{refreshingOfficialFree=false;}
    }
    async Task RefreshAllUsage20()
    {
        if(refreshingUsage20||fixtureMode||closing)return;refreshingUsage20=true;
        try{
            foreach(var sub in data.Subscriptions.ToArray()){
                if(usageLifetime20.IsCancellationRequested)return;if(updatingSubscriptions20.Contains(sub.Id)||ManagedSource28(sub)!=null||PublicFeed.IsRemoved(sub.Url))continue;
                try{
                    var uri=SubscriptionUrls.Validate(sub.Url);
                    if(SubscriptionUrls.Status(uri)!=null){
                        await RefreshStatus(uri,sub,usageLifetime20.Token);
                        if(data.Subscriptions.Contains(sub)&&IsRetiredAccount21(sub)&&
                           data.Profiles.Any(p=>p.SourceId==sub.Id)&&updatingSubscriptions20.Add(sub.Id)){
                            try{
                                await PrepareManagedReplacement(sub,[],false);
                                usageLifetime20.Token.ThrowIfCancellationRequested();
                                CommitEmptyMembership21(sub,false,data.OfficialFreeCheckpoint,data.OfficialFreeCheckpoint);
                                subscriptionOutcomes30[sub.Id]=new("SUBSCRIPTION_UPDATED",DateTimeOffset.UtcNow);
                            }finally{updatingSubscriptions20.Remove(sub.Id);}
                        }
                    }
                    else{
                        var payload=await SubscriptionClient.Fetch(uri,state.State=="connected"?state.HttpPort:0,cancellation:usageLifetime20.Token);CaptureUsage20(sub.Id,payload);
                        if(subscriptionUsage20.TryGetValue(sub.Id,out var usage)){sub.Usage=usage;Save();}
                    }
                    RefreshCards();
                }catch{ /* Retain the labelled cached snapshot when the network is unavailable. */ }
            }
        }finally{refreshingUsage20=false;}
    }
    void CaptureUsage20(string source,SubscriptionClient.Payload payload)
    {
        var usage=SubscriptionUsage20.Parse(payload.UserInfo,payload.Body,payload.Date);
        if(usage==null){
            if(subscriptionUsage20.TryGetValue(source,out var cached)){cached.CachedOnly=true;if(!ownAccountSources20.Contains(source))statuses[source]=cached.Snapshot(source);}
            return;
        }
        subscriptionUsage20[source]=usage;
        if(!ownAccountSources20.Contains(source))statuses[source]=usage.Snapshot(source);
    }
    void CommitSubscription20(Uri uri,List<Profile> imported,string name,string? retainedSourceId=null,FreeCatalogCheckpoint? officialCheckpoint=null,bool rebuild=true)
    {
        if(imported.Count==0)throw new SafeError("NO_SUPPORTED_IMPORT");uri=SubscriptionUrls.Validate(PublicFeed.CanonicalUrl(uri.AbsoluteUri));var preset=PublicFeed.Resolve(uri.AbsoluteUri);
        var nextFreeCheckpoint=preset?.Key=="rovunet"
            ? FreeCatalogCheckpoint.RequireFresh(data.OfficialFreeCheckpoint,officialCheckpoint)
            : data.OfficialFreeCheckpoint;
        string source=retainedSourceId??(preset!=null?data.Subscriptions.FirstOrDefault(s=>ManagedSource28(s)?.Key==preset.Key)?.Id:null)??Importer.Fingerprint(uri.AbsoluteUri);
        if(statuses.GetValueOrDefault(source)?.Error=="ACCOUNT_BINDING_CHANGED")throw new SafeError("ACCOUNT_BINDING_CHANGED");
        var owners=ManagedOwners(source,preset?.Key=="rovunet");
        if(preset?.Key=="rovunet" && imported.Any(p=>p.FreeDeadline<=DateTimeOffset.UtcNow))throw new SafeError("ROVUNET_FREE_EXPIRED");
        var old=data.Profiles.Where(p=>owners.Contains(p.SourceId)).OrderByDescending(p=>p.SourceId==source).GroupBy(p=>p.ItemId.Length>0?p.ItemId:Importer.Fingerprint(p.Raw)).ToDictionary(g=>g.Key,g=>g.First());
        string collectionName=name.Trim().Length>0?name.Trim():data.Subscriptions.FirstOrDefault(s=>s.Id==source)?.Name??PublicFeed.NameFor(uri.AbsoluteUri);
        var overrides=new Dictionary<string,string>(data.LocalOverrideSources);var names=new Dictionary<string,string>(data.LocalOverrideNames);
        var outsideIds=data.Profiles.Where(p=>!owners.Contains(p.SourceId)).Select(p=>p.Id).ToHashSet();
        // Never allow an older usage snapshot to replace a newer one for the same
        // signed period. The publisher creates fresh member IDs on renewal.
        if(preset?.Key=="rovunet")
            foreach(var next in imported)
                if(old.TryGetValue(next.ItemId, out var saved) && saved.FreeDonation==next.FreeDonation &&
                   saved.FreeUsageAt is {} stamp && next.FreeUsageAt is {} incoming &&
                   (incoming<stamp || next.FreeUsedBytes<saved.FreeUsedBytes ||
                    incoming==stamp && next.FreeUsedBytes!=saved.FreeUsedBytes))
                    throw new SafeError("ROVUNET_FREE_UNVERIFIED");
        var legacyFree=data.Profiles.Where(p=>owners.Contains(p.SourceId)&&p.FreeDonation.Length==0)
            .GroupBy(p=>Importer.Fingerprint(data.LocalOverrideSources.GetValueOrDefault(p.Id,p.Raw))).ToDictionary(g=>g.Key,g=>g.First());
        var incomingIds=new HashSet<string>();
        foreach(var profile in imported){
            profile.SourceId=source;profile.CollectionId="sub:"+source;if(collectionName.Length>0)profile.CollectionName=collectionName;
            if(profile.ItemId.Length==0)profile.ItemId=Importer.Fingerprint(profile.Raw);
            if(outsideIds.Contains(profile.Id))profile.Id=Importer.Fingerprint("subscription/"+source+"/"+profile.ItemId);
            if(!incomingIds.Add(profile.ItemId))throw new SafeError("INVALID_IMPORT");
            if(!old.TryGetValue(profile.ItemId,out var prior)&&
               !(profile.FreeDonation.Length>0&&legacyFree.TryGetValue(Importer.Fingerprint(profile.Raw),out prior)))continue;
            if(outsideIds.Contains(prior.Id))throw new SafeError("INVALID_IMPORT");
            SubscriptionEndpoint.RequireSame(data.LocalOverrideSources.GetValueOrDefault(prior.Id,prior.Raw),profile);
            profile.Id=prior.Id;
            if(data.LocalOverrideSources.TryGetValue(prior.Id,out string? baseline)){
                string incoming=profile.Raw,incomingName=profile.Name;var local=ProfileEditing.MergeSubscription(baseline,prior,profile,data.LocalOverrideNames.GetValueOrDefault(prior.Id));
                profile.Raw=local.Raw;profile.Name=local.Name;profile.Protocol=local.Protocol;profile.BlockReason=local.BlockReason;overrides[prior.Id]=incoming;names[prior.Id]=incomingName;
            }
        }
        if(imported.Select(p=>p.Id).Distinct().Count()!=imported.Count)throw new SafeError("INVALID_IMPORT");
        int cardIndex=data.Profiles.FindIndex(p=>owners.Contains(p.SourceId));
        var profiles=data.Profiles.Where(p=>!owners.Contains(p.SourceId)).ToList();
        profiles.InsertRange(cardIndex<0?profiles.Count:cardIndex,imported);
        var subscriptions=data.Subscriptions.Where(s=>!owners.Contains(s.Id)).ToList();var previousSub=data.Subscriptions.FirstOrDefault(s=>s.Id==source);
        bool rotating=previousSub!=null&&previousSub.Url!=uri.AbsoluteUri&&preset==null&&(V2Feed21(uri.AbsoluteUri)||previousSub.StatusSchemaVersion==1&&previousSub.StatusBody.Length>0);
        if(rotating&&PrivateAlias24(uri)!=source)throw new SafeError("ACCOUNT_BINDING_CHANGED");
        string statusKey=rotating?Importer.Fingerprint(uri.AbsoluteUri):source;
        var preparedStatus=PrepareStatusCommit21(statusKey,previousSub);
        subscriptions.Add(new(){Id=source,Url=uri.AbsoluteUri,PublicSource=preset?.Key??previousSub?.PublicSource??"",Name=imported[0].CollectionName.Length>0?imported[0].CollectionName:L.Text("COLLECTION"),StatusBody=statusBodies.GetValueOrDefault(statusKey,previousSub?.StatusBody??""),StatusSchemaVersion=statusSchemas21.GetValueOrDefault(statusKey,previousSub?.StatusSchemaVersion??0),Status2Authority=statusAuthorities21.GetValueOrDefault(statusKey)??previousSub?.Status2Authority,Usage=subscriptionUsage20.GetValueOrDefault(statusKey)??previousSub?.Usage});
        if(preset==null&&statusOrigins21.TryGetValue(statusKey,out var statusOrigin))subscriptions[^1].StatusOrigin=statusOrigin;
        // A background refresh must not move this card to the end of the list.
        int oldIndex=data.Subscriptions.FindIndex(x=>owners.Contains(x.Id));
        if(preparedStatus is {} prepared){subscriptions[^1].Status2Authority=prepared.Authority;subscriptions[^1].StatusOrigin=prepared.Origin;}
        if(oldIndex>=0&&oldIndex<subscriptions.Count-1)
        {
            var refreshed=subscriptions[^1];
            subscriptions.RemoveAt(subscriptions.Count-1);
            subscriptions.Insert(oldIndex,refreshed);
        }
        var previous=(data.Profiles,data.Subscriptions,data.LocalOverrideSources,data.LocalOverrideNames,data.SelectedId,data.Status2Authorities,data.OfficialFreeCheckpoint);var timestamp=data.SubscriptionUpdated.GetValueOrDefault(source);
        data.Profiles=profiles;data.Subscriptions=subscriptions;data.LocalOverrideSources=overrides;data.LocalOverrideNames=names;data.SubscriptionUpdated[source]=DateTimeOffset.UtcNow;data.OfficialFreeCheckpoint=nextFreeCheckpoint;
        if(preparedStatus is {} state2)data.Status2Authorities=new(data.Status2Authorities){[state2.Scope]=state2.Authority};
        if(data.SelectedId.Length>0&&!profiles.Any(p=>p.Id==data.SelectedId))data.SelectedId="";
        try{SaveManagedReplacement(source,owners,previous.Item1);}catch{(data.Profiles,data.Subscriptions,data.LocalOverrideSources,data.LocalOverrideNames,data.SelectedId,data.Status2Authorities,data.OfficialFreeCheckpoint)=previous;if(timestamp==default)data.SubscriptionUpdated.Remove(source);else data.SubscriptionUpdated[source]=timestamp;throw;}
        if(rotating&&statusKey!=source){
            statuses[source]=statuses[statusKey];statusSchemas21[source]=statusSchemas21[statusKey];statusOrigins21[source]=statusOrigins21[statusKey];
            statusBodies[source]=statusBodies[statusKey];
            if(preparedStatus is {} rotation)statusAuthorities21[source]=rotation.Authority;
            if(subscriptionUsage20.TryGetValue(statusKey,out var usage))subscriptionUsage20[source]=usage;
            statuses.Remove(statusKey);statusSchemas21.Remove(statusKey);statusOrigins21.Remove(statusKey);
            statusBodies.Remove(statusKey);statusAuthorities21.Remove(statusKey);subscriptionUsage20.Remove(statusKey);
            ownAccountSources20.Remove(statusKey);ownAccountSources20.Add(source);
        }
        if(rebuild)BuildCards();
    }
    // A signed and valid empty official catalog must retire expired members
    // without deleting the source itself or touching any private collection.
    // An unsigned, third-party or failed download never enters this path.
    void CommitEmptyOfficialFree20(Subscription sub,FreeCatalogCheckpoint? officialCheckpoint)
    {
        if(ManagedSource28(sub)?.Key!="rovunet")throw new SafeError("INVALID_IMPORT");
        var nextCheckpoint=FreeCatalogCheckpoint.RequireFresh(data.OfficialFreeCheckpoint,officialCheckpoint);
        var oldCheckpoint=data.OfficialFreeCheckpoint;
        CommitEmptyMembership21(sub,true,nextCheckpoint,oldCheckpoint);
    }
    bool IsRetiredAccount21(Subscription sub)
    {
        if(!ownAccountSources20.Contains(sub.Id)||!statuses.TryGetValue(sub.Id,out var snapshot)||snapshot.Error.Length!=0)return false;
        var view=snapshot.Evaluate();
        if(sub.StatusSchemaVersion==1&&sub.StatusBody.Length>0&&CurrentLegacy24(view)&&view is {Trustworthy:true,Status:{} legacy}){
            var stored=AccountStatus.Read(sub.StatusBody);
            if(legacy.Revision!=stored.Revision||!legacy.Accepts(stored))return false;
            return legacy.State=="expired"&&legacy.ExpiresAt<=view.ServerNow||
                   legacy.State=="limit_reached"&&legacy.Metering=="complete"&&legacy.RemainingBytes==0;
        }
        if(sub.StatusSchemaVersion!=2||sub.Status2Authority==null)return false;
        return view is {Fresh:true,Trustworthy:true,Status:{BodyVersion:2,State:"expired" or "limit_reached"} account}
            &&account.ServerId==sub.Status2Authority.ServerId&&account.AccountId==sub.Status2Authority.AccountId
            &&account.PeriodId==sub.Status2Authority.CurrentPeriodId;
    }
    void CommitEmptyMembership21(Subscription sub,bool official,FreeCatalogCheckpoint? nextCheckpoint,FreeCatalogCheckpoint? oldCheckpoint)
    {
        if(!official&&!IsRetiredAccount21(sub))throw new SafeError("INVALID_STATUS");
        var owners=ManagedOwners(sub.Id,official);
        var oldSubscriptions=data.Subscriptions;
        var oldProfiles=data.Profiles;
        var oldSelected=data.SelectedId;
        var oldUpdated=data.SubscriptionUpdated.GetValueOrDefault(sub.Id);
        data.Profiles=data.Profiles.Where(p=>!owners.Contains(p.SourceId)).ToList();
        data.Subscriptions=oldSubscriptions.Where(x=>!owners.Contains(x.Id)||x.Id==sub.Id).ToList();
        if(oldSelected.Length>0&&!data.Profiles.Any(p=>p.Id==oldSelected))data.SelectedId="";
        data.SubscriptionUpdated[sub.Id]=DateTimeOffset.UtcNow;data.OfficialFreeCheckpoint=nextCheckpoint;
        try{SaveManagedReplacement(sub.Id,owners,oldProfiles);}
        catch{
            data.Subscriptions=oldSubscriptions;
            data.Profiles=oldProfiles;data.SelectedId=oldSelected;data.OfficialFreeCheckpoint=oldCheckpoint;
            if(oldUpdated==default)data.SubscriptionUpdated.Remove(sub.Id);
            else data.SubscriptionUpdated[sub.Id]=oldUpdated;
            throw;
        }
        BuildCards();
    }
    async Task UpdateCollection20(string source)
    {
        var sub=data.Subscriptions.FirstOrDefault(s=>s.Id==source);if(sub==null||!updatingSubscriptions20.Add(source))return;
        subscriptionOutcomes30.Remove(source);
        bool rebuild=false;
        string validationSummary="";
        try{
            RefreshCards();Notify(L.Text("SUBSCRIPTION_UPDATING"));var uri=SubscriptionUrls.Validate(SubscriptionUrl28(sub));bool publicFeed=PublicFeed.IsKnown(uri.AbsoluteUri);int port=state.State=="connected"?state.HttpPort:0;var stop=usageLifetime20.Token;
            if(!publicFeed && subscriptionFetchFixture28==null)await RefreshStatus(uri,sub,stop);
            if(!publicFeed)RequireV2StatusReady21(uri,source);
            if(!publicFeed&&IsRetiredAccount21(sub)){
                await PrepareManagedReplacement(sub,[],false);
                stop.ThrowIfCancellationRequested();
                CommitEmptyMembership21(sub,false,data.OfficialFreeCheckpoint,data.OfficialFreeCheckpoint);
                subscriptionOutcomes30[source]=new("SUBSCRIPTION_UPDATED",DateTimeOffset.UtcNow);
                Notify(L.Text("SUBSCRIPTION_UPDATED"));return;
            }
            var payload=publicFeed?await FetchPublic28(uri.AbsoluteUri,stop,port):subscriptionFetchFixture28!=null?await subscriptionFetchFixture28(uri,stop,port):await SubscriptionClient.Fetch(uri,port,cancellation:stop);
            if(!publicFeed)CaptureUsage20(source,payload);
            // Only work on the response snapshot away from the dispatcher. The
            // selected source, its freshness and the final commit stay on UI.
            bool experimental=data.IncludeExperimental;
            var batch=await Task.Run(()=>{
                var parsed=publicFeed?PublicFeed.PreviewUpdate(uri.AbsoluteUri,payload.Body,experimental)
                    :Importer.ReadCompatible(SubscriptionUsage20.ConfigBody(payload.Body),experimental);
                payload.BindMembers(parsed);
                return parsed;
            },stop);
            if(data.IncludeExperimental!=experimental)throw new SafeError("CANCELLED");
            validationSummary=ImportSummary(batch);
            stop.ThrowIfCancellationRequested();
            if(!data.Subscriptions.Contains(sub))throw new SafeError("CANCELLED");
            if(!publicFeed&&PublicFeed.IsPartial(batch))throw new SafeError("INVALID_IMPORT");
            {
                var official=ManagedSource28(sub)?.Key=="rovunet";
                if(official)FreeCatalogCheckpoint.RequireFresh(data.OfficialFreeCheckpoint,payload.OfficialFreeCheckpoint);
                if(!official||batch.Total!=0)PublicFeed.ValidateForApply(uri.AbsoluteUri,batch);
                if(batch.Profiles.Count>0||official&&batch.Total==0)
                    await PrepareManagedReplacement(sub,batch.Profiles,official);
                if(!data.Subscriptions.Contains(sub))throw new SafeError("CANCELLED");
            }
            if(publicFeed && PublicFeed.Resolve(uri.AbsoluteUri)?.Key=="rovunet" && batch.Profiles.Count==0 && batch.Total==0)
            {
                CommitEmptyOfficialFree20(sub,payload.OfficialFreeCheckpoint);
                subscriptionOutcomes30[source]=new("SUBSCRIPTION_UPDATED",DateTimeOffset.UtcNow);
                Notify(L.Text("SUBSCRIPTION_UPDATED"));
            }
            else if(publicFeed&&PublicFeed.IsPartial(batch)){
                int added=CommitPublicBatch28(uri,batch,sub.Name,sub.Id);
                subscriptionOutcomes30[source]=new("PUBLIC_PARTIAL_ADDED",DateTimeOffset.UtcNow,added,batch.Skipped.Values.Sum());
                Notify(string.Format(L.Text("PUBLIC_PARTIAL_ADDED"),added,batch.Skipped.Values.Sum())+" · "+ImportSummary(batch),Amber);
            }else{
                CommitSubscription20(uri,batch.Profiles,sub.Name,sub.Id,payload.OfficialFreeCheckpoint,rebuild:false);
                rebuild=true;
                subscriptionOutcomes30[source]=new("SUBSCRIPTION_UPDATED",DateTimeOffset.UtcNow);
                Notify(L.Text("SUBSCRIPTION_UPDATED")+" · "+validationSummary);
            }
        }catch(Exception error){string code=error is SafeError safe?safe.Code:error is OperationCanceledException?"CANCELLED":"FETCH_FAILED";subscriptionOutcomes30[source]=new(code,DateTimeOffset.UtcNow);Notify(L.Text(code)+(code=="MAHSA_VALIDATION_FAILED"?" · "+validationSummary:""),MessageInk28(code));}
        finally{
            updatingSubscriptions20.Remove(source);
            // Render once with the final activity and membership. Posting a
            // busy card first could leave the completion behind other work.
            if(rebuild)BuildCards();else RefreshCards();
            QueueSubscriptionResult22();
        }
    }
}
