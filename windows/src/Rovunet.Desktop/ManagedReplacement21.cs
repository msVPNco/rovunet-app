using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly Dictionary<string,(int Added,int Changed,int Removed)> latestChanges21=[];
    HashSet<string> ManagedOwners(string source,bool official)
    {
        if(string.IsNullOrWhiteSpace(source))throw new SafeError("INVALID_IMPORT");
        var owners=new HashSet<string>(StringComparer.Ordinal){source};
        if(!official){
            // Only verified built-in aliases may be coalesced. A matching title
            // or copied link in a manual collection never establishes ownership.
            var saved=data.Subscriptions.FirstOrDefault(s=>s.Id==source);
            if(saved!=null&&PublicFeed.Resolve(saved.Url) is {Key:"mahsa" or "anonymous"} preset
                &&ManagedSource28(saved)?.Key==preset.Key)
                foreach(var sub in data.Subscriptions)
                    if(sub.Id.Length!=0&&PublicFeed.Resolve(sub.Url)?.Key==preset.Key&&ManagedSource28(sub)?.Key==preset.Key)
                        owners.Add(sub.Id);
            return owners;
        }
        // Never coalesce by display name, country, host or identical link.
        // Old and current official URLs both resolve through the pinned source.
        foreach(var s in data.Subscriptions)
            if(s.Id.Length>0&&ManagedSource28(s)?.Key=="rovunet"&&
               RovunetFreeCatalog.IsOfficialAddress(s.Url))
                owners.Add(s.Id);
        if(data.Subscriptions.Any(s=>owners.Contains(s.Id)&&ManagedSource28(s)?.Key!="rovunet"))
            throw new SafeError("INVALID_IMPORT");
        return owners;
    }

    static bool UsesRetiredLayer24(Profile chain,ISet<string> invalid)
    {
        if(!ChainProfiles.IsChain(chain.Raw)||invalid.Count==0)return false;
        try{return ChainProfiles.Read(chain.Raw).Layers.Any(layer=>invalid.Contains(layer.Id));}
        catch(SafeError){return false;} // A malformed chain is already unconnectable.
    }
    async Task PrepareManagedReplacement(Subscription sub,List<Profile> incoming,bool official)
    {
        var owners=ManagedOwners(sub.Id,official);
        if(incoming.Any(p=>p.FreeExpired||p.FreeDeadline<=DateTimeOffset.UtcNow))
            throw new SafeError("ROVUNET_FREE_EXPIRED");
        if(currentCollection is { Running:true } run&&owners.Any(id=>run.Key=="sub:"+id)){
            CancelCollectionTest();
            if(collectionTask!=null)await collectionTask;
        }
        if(!data.Subscriptions.Contains(sub))throw new SafeError("CANCELLED");
        var active=ConnectionOwner17;
        if(active==null)return;
        var incomingRaw=incoming.Select(p=>p.Raw).ToHashSet(StringComparer.Ordinal);
        bool Staying(Profile p)=>incomingRaw.Contains(data.LocalOverrideSources.GetValueOrDefault(p.Id,p.Raw));
        if(owners.Contains(active.SourceId)){
            if(Staying(active))return;
        }else{
            var invalid=data.Profiles.Where(p=>owners.Contains(p.SourceId)&&!Staying(p)).Select(p=>p.Id).ToHashSet();
            if(!UsesRetiredLayer24(active,invalid))return;
        }
        if(state.State!="connected")throw new SafeError("DISCONNECT_SUBSCRIPTION");
        CancelRouting28(true);
        await DisconnectForSwitch();
    }

    // The disk write commits the new membership, selection, checkpoint and
    // all retired measurements together. The caller restores the source lists.
    void SaveManagedReplacement(string source,HashSet<string> owners,List<Profile> before)
    {
        var previous=before.Where(p=>owners.Contains(p.SourceId)).GroupBy(p=>p.Id).ToDictionary(g=>g.Key,g=>g.First());
        var current=data.Profiles.Where(p=>p.SourceId==source).ToDictionary(p=>p.Id);
        var removed=previous.Keys.Except(current.Keys).ToHashSet();
        var changed=current.Keys.Where(k=>previous.TryGetValue(k,out var old)&&old.Raw!=current[k].Raw).ToHashSet();
        var invalid=removed.Union(changed).ToHashSet();
        if(ConnectionOwner17 is {} active && invalid.Contains(active.Id))throw new SafeError("DISCONNECT_SUBSCRIPTION");
        var dependent=data.Profiles.Where(p=>!p.RetiredLayer&&UsesRetiredLayer24(p,invalid)).ToArray();
        if(ConnectionOwner17 is {} linked&&dependent.Any(p=>p.Id==linked.Id))throw new SafeError("DISCONNECT_SUBSCRIPTION");
        var archiveBefore=data.RetiredCustomizations;
        var old=(data.Measurements,data.PingMeasurements,data.LocalOverrideSources,data.LocalOverrideNames,
            data.RecentProfileIds,data.PinnedProfileIds,data.FastSlipProfiles,data.SubscriptionUpdated,
            data.CollectionCountryFilters,data.OpenCollectionId,data.ExpandedCollections,data.CollectionRoutingModes,
            data.CollectionTestStarted);
        try{
            data.RetiredCustomizations=new(archiveBefore);
            foreach(string id in removed)
                if(data.PinnedProfileIds.Contains(id)||data.LocalOverrideSources.ContainsKey(id)||data.LocalOverrideNames.ContainsKey(id)||
                    data.SlipTrustPins.ContainsKey(id)||data.SlipCertificates.ContainsKey(id))
                    data.RetiredCustomizations[id]=new(){Profile=previous[id],Pinned=data.PinnedProfileIds.Contains(id),
                        OriginalName=data.LocalOverrideNames.GetValueOrDefault(id),OriginalRaw=data.LocalOverrideSources.GetValueOrDefault(id)};
            foreach(var chain in dependent){chain.RetiredLayer=true;invalid.Add(chain.Id);}
            data.Measurements=new(data.Measurements);data.PingMeasurements=new(data.PingMeasurements);
            data.LocalOverrideSources=new(data.LocalOverrideSources);data.LocalOverrideNames=new(data.LocalOverrideNames);
            data.RecentProfileIds=data.RecentProfileIds.Where(id=>!removed.Contains(id)).ToList();
            data.PinnedProfileIds=new(data.PinnedProfileIds.Except(removed));
            data.FastSlipProfiles=new(data.FastSlipProfiles.Except(removed));
            data.SubscriptionUpdated=new(data.SubscriptionUpdated);
            data.CollectionCountryFilters=new(data.CollectionCountryFilters);data.ExpandedCollections=new(data.ExpandedCollections);
            data.CollectionRoutingModes=new(data.CollectionRoutingModes);data.CollectionTestStarted=new(data.CollectionTestStarted);
            foreach(string id in invalid){data.Measurements.Remove(id);data.PingMeasurements.Remove(id);}
            foreach(string id in removed){data.LocalOverrideSources.Remove(id);data.LocalOverrideNames.Remove(id);}
            foreach(string id in owners.Where(x=>x!=source)){
                string key="sub:"+id, kept="sub:"+source;
                if(data.CollectionCountryFilters.Remove(key,out var filter))data.CollectionCountryFilters.TryAdd(kept,filter);
                if(data.OpenCollectionId==key)data.OpenCollectionId=kept;
                data.ExpandedCollections.Remove(key);data.CollectionRoutingModes.Remove(key);
                data.CollectionTestStarted.Remove(key);data.SubscriptionUpdated.Remove(id);
            }
            Save();
        }catch{
            data.RetiredCustomizations=archiveBefore;
            foreach(var chain in dependent)chain.RetiredLayer=false;
            (data.Measurements,data.PingMeasurements,data.LocalOverrideSources,data.LocalOverrideNames,
             data.RecentProfileIds,data.PinnedProfileIds,data.FastSlipProfiles,data.SubscriptionUpdated,
             data.CollectionCountryFilters,data.OpenCollectionId,data.ExpandedCollections,data.CollectionRoutingModes,
             data.CollectionTestStarted)=old;
            throw;
        }
        foreach(string id in invalid){measurements.Remove(id);livePings29.Remove(id);liveMeasurements.Remove(id);}
        foreach(string id in owners)collectionRuns.Remove("sub:"+id);
        latestChanges21[source]=(current.Keys.Except(previous.Keys).Count(),changed.Count,removed.Count);
    }
}
