using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    static void RemoveSource(AppState next,string id)
    {
        if(id.Length==0)return;
        SubscriptionMerge.Retire(next,next.Profiles.Where(p=>p.SourceId==id).ToArray());
        next.Subscriptions.RemoveAll(s=>s.Id==id);
        next.ScheduledSources.Remove(id);
        next.SkipRefreshOnOpen.Remove(id);
        next.Refreshes.Remove(id);
        next.CollectionCountryFilters.Remove("sub:"+id);
        next.Expanded.Remove("sub:"+id);
        foreach(var entry in next.RetiredEdits.Where(x=>x.Value.Row.SourceId==id&&!x.Value.Referenced).ToArray())
            next.RetiredEdits.Remove(entry.Key);
    }

    static bool RemoveRetiredSources(AppState next)
    {
        var ids=next.Subscriptions.Where(s=>PublicFeed.Retired(s.Url)).Select(s=>s.Id).ToHashSet();
        if(ids.Count==0)return false;
        foreach(var id in ids)RemoveSource(next,id);
        next.FreeCatalogGeneratedAt=null;
        next.FreeCatalogDigest="";
        next.DonationReadings.Clear();
        return true;
    }

    async Task DeleteSource(string id)
    {
        RequireIdle();
        if(!await Confirm(L.Text("DELETE_CONFIRM")))return;
        RequireIdle();
        collectionStop?.Cancel();
        if(updatingSource==id)refreshStop?.Cancel();
        Commit(next=>RemoveSource(next,id));
        pendingOpenRefresh.Remove(id);
        subscriptionUpdates.Remove(id);
        GoHome();
    }
}
