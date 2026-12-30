using System.Diagnostics;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    sealed record SubscriptionPlan(string Basis,AppState Next,List<string> Removed,bool Authoritative,string? TimedSource=null);
    string SubscriptionBasis(){
        var basis=data.Copy();basis.Measurements.Clear();basis.QuickMeasurements.Clear();basis.RecentDiagnostics.Clear();
        return Importer.Fingerprint(JsonSerializer.Serialize(basis));
    }

    static ImportReview ReadSnapshot(Uri uri,SubscriptionClient.Payload payload){
        if(payload.FreeItems is {Length:0}&&payload.FreeGeneratedAt!=null&&payload.Body=="")return new();
        // An explicitly empty, complete v1 array is distinct from a truncated document or a blank body.
        if(payload.Body.TrimStart().StartsWith('{')){
            using var doc=JsonDocument.Parse(payload.Body.TrimStart('\uFEFF'),new(){MaxDepth=16});
            var root=doc.RootElement;
            if(root.TryGetProperty("items",out var items)&&items.ValueKind==JsonValueKind.Array&&items.GetArrayLength()==0){
                Importer.Keys(root,"version","items","name");
                if(root.GetProperty("version").GetInt32()!=1||payload.Date==null||
                    root.TryGetProperty("name",out var title)&&(title.ValueKind!=JsonValueKind.String||title.GetString()!.Length>120)||
                    uri.AbsolutePath.StartsWith("/v2/sub/",StringComparison.Ordinal)&&!MacPanelStatus.IsV2Feed(uri))
                    throw new SafeError("LAB_PARTIAL");
                return new();
            }
        }
        var review=MacPanelStatus.ReadFeed(uri,payload.Body);
        if(review.Profiles.Count==0)throw new SafeError("NO_SUPPORTED_IMPORT");
        return review;
    }

    static string? TerminalReason(Uri uri,SubscriptionClient.Payload? status,SubscriptionUsage20? usage)
    {
        if(status?.Date is {} date){
            string state; DateTimeOffset generated;
            if(MacPanelStatus.IsV2Feed(uri)){
                var account=PanelAccount2.Read(status.Body);
                state=account.State;generated=account.GeneratedAt;
            }else{
                var account=MacLegacyAccountStatus.Read(status.Body);
                state=account.State;generated=account.GeneratedAt;
            }
            if((date-generated).TotalSeconds is >=-5 and <=900)
                return state switch{"expired"=>"LAB_EXPIRED","limit_reached"=>"LAB_QUOTA","archived"=>"LAB_MISSING",_=>null};
        }
        // Never infer exhaustion from a partial panel counter or from a device clock.
        if(MacPanelStatus.StatusUri(uri)==null&&usage?.ServerDate is {} server){
            if(usage.Expire is >0&&usage.Expire<=server.ToUnixTimeSeconds())return "LAB_EXPIRED";
            if(usage.Total is >0&&usage.Upload is >=0&&usage.Download is >=0&&usage.Upload>=usage.Total-usage.Download)return "LAB_QUOTA";
        }
        return null;
    }

    SubscriptionPlan PrepareSubscription(Uri uri,ImportReview review,string name,SubscriptionUsage20? usage,string provider,SubscriptionClient.Payload? status,SubscriptionClient.Payload? feed=null)=>
        PlanSource(uri,review,name,usage,provider,status,feed,null);
    SubscriptionPlan PlanSource(Uri uri,ImportReview review,string name,SubscriptionUsage20? usage,string provider,SubscriptionClient.Payload? status,SubscriptionClient.Payload? feed=null,string? editing=null)
    {
        var existing=data.Subscriptions.FirstOrDefault(s=>s.Url==uri.AbsoluteUri);
        string? stableSource=null;
        if(MacPanelStatus.IsV2Feed(uri)){
            var account=status==null?null:PanelAccount2.Read(status.Body);
            // After a restart the feed may be ready before status. A different token on
            // this panel could be a rotation or a second account. Do not guess which.
            if(existing==null&&data.Subscriptions.Any(s=>Uri.TryCreate(s.Url,UriKind.Absolute,out var prior)&&
                MacPanelStatus.SameAuthority(uri,prior)&&(MacPanelStatus.IsV2Feed(prior)||s.StatusBody.Length>0))&&
                (account==null||status?.Date is not {} date||(date-account.GeneratedAt).TotalSeconds is < -5 or > 900))
                throw new SafeError("FETCH_STATUS_UNAVAILABLE");
            if(account!=null){
                stableSource=PanelAccountStore2.ExistingSource(data,uri,account);
                if(stableSource!=null&&existing!=null&&existing.Id!=stableSource)throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
                existing??=data.Subscriptions.FirstOrDefault(s=>s.Id==stableSource);
            }
        }
        if(!MacPanelStatus.IsV2Feed(uri)&&status is {} legacyPayload&&MacPanelStatus.StatusUri(uri)!=null){
            var legacy=MacLegacyAccountStatus.Read(legacyPayload.Body);
            var prior=data.Subscriptions.Where(s=>s.StatusBody.Length>0&&MacPanelStatus.SameAuthority(uri,new Uri(s.Url)))
                .Where(s=>{
                    if(PanelAccount2.IsV2(s.StatusBody)){
                        var v2=PanelAccount2.Read(s.StatusBody);
                        if(v2.ServerId==legacy.ServerId&&v2.AccountId==legacy.AccountId)throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
                        return false;
                    }
                    var old=MacLegacyAccountStatus.Read(s.StatusBody);
                    return old.ServerId.Equals(legacy.ServerId,StringComparison.OrdinalIgnoreCase)&&old.AccountId.Equals(legacy.AccountId,StringComparison.OrdinalIgnoreCase);
                }).ToList();
            if(prior.Count>1||prior.Count==1&&existing!=null&&existing.Id!=prior[0].Id)throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
            if(prior.Count==1&&existing==null){
                if(legacyPayload.Date is not {} clock||(clock-legacy.GeneratedAt).TotalSeconds is < -5 or > 900)
                    throw new SafeError("FETCH_STATUS_UNAVAILABLE");
                existing=prior[0];stableSource=existing.Id;
            }
        }
        if(editing!=null){
            var original=data.Subscriptions.SingleOrDefault(x=>x.Id==editing)??throw new SafeError("SOURCE_CHANGED");
            if(existing!=null&&existing.Id!=editing)throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
            if(original.Url!=uri.AbsoluteUri&&stableSource!=editing&&
                (original.StatusBody.Length>0||PublicFeed.IsKnown(original.Url)||PublicFeed.IsKnown(uri.AbsoluteUri)||
                 MacPanelStatus.StatusUri(uri)!=null||!MacPanelStatus.SameAuthority(uri,new Uri(original.Url))))
                throw new SafeError("MAC_PANEL_STATUS_CONFLICT");
            stableSource=editing;
            existing=original;
        }
        bool free=PublicFeed.KeyOf(uri.AbsoluteUri)=="rovunet";
        if(review.Profiles.Any(p=>p.Protocol=="OpenVPN"||p.OvpnConfig.Length>0)){
            // Panel OpenVPN is only offered to local, unlimited, undated accounts.
            if(free||usage?.Total>0||usage?.Expire>0)throw new SafeError("LAB_PARTIAL");
            if(MacPanelStatus.StatusUri(uri)!=null){
                bool allowed=status!=null&&(MacPanelStatus.IsV2Feed(uri)?
                    PanelAccount2.Read(status.Body) is { State:"active",LimitKind:"unlimited",ExpiryKind:"none" }:
                    MacLegacyAccountStatus.Read(status.Body) is { State:"active",Metering:"not_metered",LimitBytes:null,ExpiresAt:null,ExpiryKnown:true });
                if(!allowed)throw new SafeError("LAB_PARTIAL");
            }
        }
        if(existing!=null&&!free&&feed?.CrossOrigin==true)throw new SafeError("LAB_PARTIAL");
        if(review.Rejected>0&&(existing!=null||free))throw new SafeError("LAB_PARTIAL");
        if(free){
            if(feed?.FreeGeneratedAt is not {} generation||feed.FreeItems==null||feed.FreeItems.Length!=review.Profiles.Count)
                throw new SafeError("ROVUNET_FREE_UNVERIFIED");
            RovunetFreeCatalog.VerifyGeneration(generation,feed.FreeCatalogDigest,data.FreeCatalogGeneratedAt,data.FreeCatalogDigest);
            for(int i=0;i<review.Profiles.Count;i++)review.Profiles[i].ItemId=feed.FreeItems[i].Item;
        }
        string? terminal=free?null:TerminalReason(uri,status,usage);
        bool authoritative=free||terminal!=null&&status?.Date!=null||feed?.Date!=null&&(status!=null||MacPanelStatus.StatusUri(uri)==null);
        bool empty=terminal!=null||review.Profiles.Count==0;
        if(empty&&(!authoritative||existing==null))throw new SafeError("LAB_PARTIAL");
        string digest=free?feed!.FreeCatalogDigest:Importer.Fingerprint(feed?.Body??"");
        if(!free&&feed!=null&&existing!=null&&data.Refreshes.GetValueOrDefault(existing.Id) is {Server:{} last} old&&
            (feed?.Date==null||feed.Date<last||feed.Date==last&&old.Digest!=digest))throw new SafeError("LAB_PARTIAL");
        var next=SubscriptionMerge.Apply(data,uri,empty?[]:review.Profiles,name,usage,provider,stableSource,empty);
        StorePanelStatus(next,uri,status);
        string source=next.Subscriptions.Single(s=>s.Url==uri.AbsoluteUri).Id;
        var before=data.Profiles.Where(p=>p.SourceId==source).ToDictionary(p=>p.Id);
        var after=next.Profiles.Where(p=>p.SourceId==source).ToDictionary(p=>p.Id);
        var removed=before.Values.Where(p=>!after.ContainsKey(p.Id)).Select(p=>p.Name).ToList();
        if(removed.Count>0&&MacPanelStatus.StatusUri(uri)!=null&&(MacPanelStatus.IsV2Feed(uri)||status!=null||existing is {StatusBody.Length:>0})){
            if(status?.Date is not {} stamp||status.CrossOrigin)throw new SafeError("LAB_PARTIAL");
            var generated=MacPanelStatus.IsV2Feed(uri)?PanelAccount2.Read(status.Body).GeneratedAt:MacLegacyAccountStatus.Read(status.Body).GeneratedAt;
            if((stamp-generated).TotalSeconds is < -5 or > 900)throw new SafeError("LAB_PARTIAL");
        }
        if(free){
            next.FreeCatalogGeneratedAt=feed!.FreeGeneratedAt;next.FreeCatalogDigest=digest;
            var items=feed.FreeItems!.ToDictionary(i=>i.Item);
            foreach(var prior in data.DonationPaths.Values.Where(v=>v.Sample!=null).DistinctBy(v=>v.Donation))
                if(!next.DonationReadings.ContainsKey(prior.Donation))next.ObserveDonation(prior);
            foreach(var item in items.Values.DistinctBy(v=>v.Donation))next.ObserveDonation(item);
            foreach(var p in after.Values){
                var item=items[p.ItemId];
                if(data.DonationPaths.GetValueOrDefault(p.Id) is {} prior&&
                    (prior.Donation!=item.Donation||prior.Sample.HasValue&&!item.Sample.HasValue||item.Sample<prior.Sample||item.Used<prior.Used))
                    throw new SafeError("ROVUNET_FREE_UNVERIFIED");
                next.DonationPaths[p.Id]=item;
            }
        }
        string reason=terminal??(feed?.FreeExhausted==true?"LAB_QUOTA":feed?.FreeExpired==true?"LAB_EXPIRED":"LAB_MISSING");
        next.Refreshes[source]=new(DateTimeOffset.UtcNow,feed?.Date??status?.Date,digest,
            after.Keys.Count(id=>!before.ContainsKey(id)),
            after.Values.Count(row=>before.TryGetValue(row.Id,out var prior)&&(prior.Raw!=row.Raw||prior.Name!=row.Name||prior.CountryCode!=row.CountryCode)),
            removed.Count,reason);
        return new(SubscriptionBasis(),next,removed,authoritative,free?source:null);
    }

    // Third-party lists frequently mix usable links and unsupported options.
    // Such a response is never authoritative for replacement or removal.
    // Accept only new, independently valid links from an already saved public
    // source. Keep every old row, override, approval and selection untouched.
    int AddPublicPaths(Subscription sub,SubscriptionClient.Payload payload,ImportReview strict)
    {
        if(PublicFeed.KeyOf(sub.Url) is not ("mahsa" or "anonymous")||payload.CrossOrigin||
           payload.Date is not {} date||strict.TlsAdjustedCount!=0)throw new SafeError("LAB_PARTIAL");
        string source=sub.Id,digest=Importer.Fingerprint(payload.Body);
        if(data.Refreshes.GetValueOrDefault(source) is {Server:{} last} old&&
            (date<last||date==last&&old.Digest!=digest))throw new SafeError("LAB_PARTIAL");
        var next=data.Copy();
        var rows=next.Profiles.Where(p=>p.SourceId==source).ToArray();
        if(rows.Length==0)throw new SafeError("LAB_PARTIAL");
        static string Identity(string raw)=>Importer.Fingerprint(raw.Split('#')[0]);
        var known=rows.SelectMany(p=>new[]{p.ItemId,Identity(p.Raw),Identity(next.OverrideSources.GetValueOrDefault(p.Id,p.Raw))}).ToHashSet();
        var extra=new List<Profile>();
        foreach(var p in strict.Profiles){
            if(!p.CanConnect||p.ItemId.Length!=0||ProfileEditing.IsNative(p.Raw)||ChainProfiles.IsChain(p.Raw)||
               MacTlsPolicy.Normalize(p.Raw).Adjusted!=0)continue;
            string id=Identity(p.Raw);
            if(!known.Add(id))continue;
            p.Id=Guid.NewGuid().ToString("N");p.ItemId=id;p.SourceId=source;
            p.CollectionId="sub:"+source;p.CollectionName=sub.Name;
            extra.Add(p);
        }
        if(rows.Length+extra.Count>10000)throw new SafeError("IMPORT_TOO_LARGE");
        next.Profiles.InsertRange(next.Profiles.LastIndexOf(rows[^1])+1,extra);
        next.Refreshes[source]=new(DateTimeOffset.UtcNow,date,digest,extra.Count,0,0,"LAB_PARTIAL");
        Install(next);return extra.Count;
    }

    async Task<bool> ApplySubscription(SubscriptionPlan plan,CancellationToken cancellation)
    {
        void Validate(){
            cancellation.ThrowIfCancellationRequested();
            if(exiting||plan.Basis!=SubscriptionBasis())throw new SafeError("MAC_IMPORT_REVIEW_REQUIRED");
        }
        Validate();
        if(plan.Removed.Count>0&&!plan.Authoritative){
            if(backgroundRefresh)throw new SafeError("LAB_PARTIAL");
            if(!await Confirm(string.Format(L.Text("MAC_REVIEW_REMOVALS"),plan.Removed.Count)+"\n"+string.Join("\n",plan.Removed.Take(12)),cancellation))return false;
        }
        Validate();
        var rows=plan.Next.Profiles.ToDictionary(p=>p.Id);
        var retired=data.Profiles.Where(p=>!rows.TryGetValue(p.Id,out var row)||row.Raw!=p.Raw||plan.Next.RetiredLayer(p)&&!data.RetiredLayer(p)).ToList();
        var invalid=retired.Select(p=>p.Id).ToHashSet();
        plan.Next.Measurements=data.Measurements.Where(pair=>rows.ContainsKey(pair.Key)&&!invalid.Contains(pair.Key)).ToDictionary();
        plan.Next.QuickMeasurements=data.QuickMeasurements.Where(pair=>rows.ContainsKey(pair.Key)&&!invalid.Contains(pair.Key)).ToDictionary();
        plan.Next.RecentDiagnostics=data.RecentDiagnostics.ToList();
        var active=retired.FirstOrDefault(p=>p.Id==activeId||p.Id==connectingId);
        var mode=active==null?PathSelectionMode.Manual:SelectionMode(active);
        Install(plan.Next);
        if(plan.TimedSource is {} source&&data.Refreshes.TryGetValue(source,out var stamp)){
            if(stamp.Server is {} server)donationClocks[source]=(server,Stopwatch.GetTimestamp());
            else donationClocks.Remove(source);
        }
        foreach(var id in invalid)ForgetSample(id);
        if(invalid.Count>0){collectionStop?.Cancel();scanStop?.Cancel();tunnelScanStop?.Cancel();}
        if(active!=null){
            await Disconnect();
            if(mode!=PathSelectionMode.Manual&&!stopNeedsReview&&!recoveryPending&&state.State=="disconnected"&&
                data.Profiles.FirstOrDefault(p=>p.SourceId==active.SourceId&&p.CanConnect&&!DonationClosed(p)) is {} replacement)
                pendingRecovery=(replacement,mode);
        }
        return true;
    }

    (Profile Profile,PathSelectionMode Mode)? pendingRecovery;
    bool backgroundRefresh;
    readonly Dictionary<string,DateTimeOffset> refreshAttempts=[];
    readonly Dictionary<string,(DateTimeOffset Server,long Tick)> donationClocks=[];
    bool DonationClosed(Profile p){
        if(data.RetiredLayer(p))return true;
        if(!data.DonationPaths.TryGetValue(p.Id,out var item))return false;
        if(item.Used>=RovunetFreeCatalog.QuotaBytes)return true;
        if(item.Expires is not {} deadline)return false;
        // A wall clock may block a dated connection conservatively, but never authorizes deletion.
        return donationClocks.TryGetValue(p.SourceId,out var clock)
            ?clock.Server+Stopwatch.GetElapsedTime(clock.Tick)>=deadline
            :DateTimeOffset.UtcNow>=deadline;
    }

    bool retiring;
    async Task RetireDonations(){
        if(retiring||busy||exiting||data.DonationPaths.Count==0)return;
        if(!data.DonationPaths.Any(e=>e.Value.Expires!=null||e.Value.Used>=RovunetFreeCatalog.QuotaBytes))return;
        // Confirmed quota exhaustion needs no wall clock. Dated legacy
        // entries still require a fresh server clock before deletion.
        var exhausted=data.Profiles.Where(p=>data.DonationPaths.GetValueOrDefault(p.Id)
            is { Used:RovunetFreeCatalog.QuotaBytes,Sample:not null })
            .Select(p=>(p.SourceId,data.DonationPaths[p.Id].Donation)).ToHashSet();
        var ids=data.Profiles.Where(p=>donationClocks.ContainsKey(p.SourceId)&&
            data.DonationPaths.GetValueOrDefault(p.Id)?.Expires!=null&&DonationClosed(p))
            .Select(p=>(p.SourceId,data.DonationPaths[p.Id].Donation)).ToHashSet();
        ids.UnionWith(exhausted);
        if(ids.Count==0)return;
        retiring=true;
        try{
            var next=data.Copy();
            var retired=next.Profiles.Where(p=>next.DonationPaths.TryGetValue(p.Id,out var item)&&ids.Contains((p.SourceId,item.Donation))).ToArray();
            foreach(var group in retired.GroupBy(p=>p.SourceId))
                if(next.Refreshes.TryGetValue(group.Key,out var receipt))
                    next.Refreshes[group.Key]=receipt with{Removed=receipt.Removed+group.Count(),Reason=exhausted.Any(pair=>pair.SourceId==group.Key)?"LAB_QUOTA":"LAB_EXPIRED"};
            SubscriptionMerge.Retire(next,retired);
            await ApplySubscription(new(SubscriptionBasis(),next,retired.Select(p=>p.Name).ToList(),true),CancellationToken.None);
            BuildCards();UpdateStatus();
            if(pendingRecovery is {} recovery){pendingRecovery=null;if(!exiting&&state.State=="disconnected")BeginAutomatic(recovery.Profile,recovery.Mode);}
        }finally{retiring=false;}
    }

    readonly Dictionary<string,(DateTimeOffset Due,int Attempts)> pendingOpenRefresh=[];
    CancellationTokenSource? refreshStop;
    DateTimeOffset lastOpenRefresh;
    void QueueOpenRefresh(DateTimeOffset now)
    {
        if(exiting||!storeHealthy||now-lastOpenRefresh<TimeSpan.FromMinutes(2))return;
        lastOpenRefresh=now;
        foreach(var sub in data.Subscriptions)
            if(!data.SkipRefreshOnOpen.Contains(sub.Id))pendingOpenRefresh.TryAdd(sub.Id,(now,0));
    }
    void ResumeOpenRefresh(DateTimeOffset now)
    {
        foreach(var (id,item) in pendingOpenRefresh.ToArray())
            if(item.Attempts>0 && item.Due>now)pendingOpenRefresh[id]=(now,item.Attempts);
    }
    bool CanRefreshInBackground()=>storeHealthy&&!exiting&&!busy&&!retiring&&!recoveryPending&&
        collectionStop==null&&scanStop==null&&tunnelScanStop==null&&automaticStop==null&&connectStop==null&&
        route=="HOME"&&state.State=="disconnected"&&activeId.Length==0&&connectingId.Length==0;

    // One source per tick. No background dialog, connection or write to an
    // active profile. Offline sources go to the back of the queue.
    async Task RunDueRefresh(DateTimeOffset now)
    {
        if(backgroundRefresh||updatingSource.Length>0||!CanRefreshInBackground())return;
        var due=data.Subscriptions.FirstOrDefault(s=>!data.SkipRefreshOnOpen.Contains(s.Id)&&
            pendingOpenRefresh.TryGetValue(s.Id,out var work)&&work.Due<=now);
        bool opening=due!=null;
        due??=data.Subscriptions.FirstOrDefault(s=>data.ScheduledSources.Contains(s.Id)&&
            !pendingOpenRefresh.ContainsKey(s.Id)&&now-refreshAttempts.GetValueOrDefault(s.Id)>=TimeSpan.FromMinutes(30)&&
            now-(data.Refreshes.GetValueOrDefault(s.Id)?.At??DateTimeOffset.MinValue)>=TimeSpan.FromHours(6));
        if(due==null)return;
        string id=due.Id;
        int previous=pendingOpenRefresh.GetValueOrDefault(id).Attempts;
        backgroundRefresh=true;refreshAttempts[id]=now;
        try{
            await RefreshSource(id,true);
        }catch(Exception e){
            if(exiting)return;
            subscriptionUpdates[id]="stale";
            if(opening && previous<2 && !data.SkipRefreshOnOpen.Contains(id) &&
               data.Subscriptions.Any(s=>s.Id==id&&s.Url==due.Url) &&
               e is not SafeError{Code:"LAB_PARTIAL" or "ROVUNET_FREE_UNVERIFIED" or "MAC_IMPORT_REVIEW_REQUIRED"}){
                pendingOpenRefresh[id]=(now.AddSeconds(previous==0?60:300),previous+1);
                return;
            }
        }finally{
            backgroundRefresh=false;
        }
        pendingOpenRefresh.Remove(id);
    }
    async Task ScheduledRefresh(){
        if(fixture||!storeHealthy||exiting)return;
        await Guard(RetireDonations);
        await RunDueRefresh(DateTimeOffset.UtcNow);
    }
}
