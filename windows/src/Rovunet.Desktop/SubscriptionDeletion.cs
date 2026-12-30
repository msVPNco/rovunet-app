using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    static string SubscriptionItemKey(Profile profile, string originalRaw) =>
        profile.ItemId.Length > 0 ? profile.ItemId : Importer.Fingerprint(originalRaw);

    static string SubscriptionLinkKey(string raw) =>
        "link:" + Importer.Fingerprint(Uri.TryCreate(raw, UriKind.Absolute, out var address) && address.Fragment.Length > 0
            ? raw[..raw.IndexOf('#')] : raw);

    void DeleteSavedProfile(string id)
    {
        var profile = data.Profiles.FirstOrDefault(p => p.Id == id);
        if(profile == null) return;
        var excluded = new Dictionary<string,HashSet<string>>(data.DeletedSubscriptionItems);
        if(profile.SourceId.Length > 0){
            var keys = new HashSet<string>(excluded.GetValueOrDefault(profile.SourceId) ?? []);
            string original = data.LocalOverrideSources.GetValueOrDefault(id, profile.Raw);
            keys.Add(SubscriptionItemKey(profile, original));
            keys.Add(SubscriptionLinkKey(original));
            excluded[profile.SourceId] = keys;
        }
        RemoveSavedEntries([id], [], excluded);
    }

    void DeleteSavedCollection(List<Profile> members)
    {
        if(members.Count == 0) return;
        var first = members[0];
        if(first.SourceId.Length > 0){DeleteSubscription(first.SourceId);return;}
        var ids = data.Profiles.Where(p => p.SourceId.Length == 0 && p.CollectionId == first.CollectionId)
            .Select(p => p.Id).ToHashSet();
        // A menu can outlive a regroup. Ungrouped paths have no shared identity.
        if(first.SourceId.Length == 0 && first.CollectionId.Length == 0)
            ids = members.Select(p => p.Id).ToHashSet();
        RemoveSavedEntries(ids, []);
    }

    void DeleteSubscription(string source)
    {
        var sources = ManagedOwners(source, false);
        RemoveSavedEntries(data.Profiles.Where(p => sources.Contains(p.SourceId)).Select(p => p.Id).ToHashSet(), sources);
    }

    void RetireOfficialFree()
    {
        var sources = data.Subscriptions.Where(s => s.PublicSource == "rovunet" || PublicFeed.IsRetiredOfficial(s.Url))
            .Select(s => s.Id).Where(id => id.Length > 0).ToHashSet();
        var ids = data.Profiles.Where(p => sources.Contains(p.SourceId) || p.FreeDonation.Length > 0)
            .Select(p => p.Id).ToHashSet();
        var archivedIds = data.RetiredCustomizations.Where(p => sources.Contains(p.Value.Profile.SourceId) || p.Value.Profile.FreeDonation.Length > 0)
            .Select(p => p.Key);
        ids.UnionWith(archivedIds);
        if(sources.Count > 0 || ids.Count > 0) RemoveSavedEntries(ids, sources);
    }

    void RemoveSavedEntries(HashSet<string> ids, HashSet<string> sources,
        Dictionary<string,HashSet<string>>? excluded = null)
    {
        var before = (data.Profiles, data.Subscriptions, data.SelectedId, data.DeletedSubscriptionItems,
            data.RetiredCustomizations, data.OpenCollectionId);
        var dependent = data.Profiles.Where(p => !ids.Contains(p.Id) && !p.RetiredLayer && UsesRetiredLayer24(p, ids)).ToArray();
        data.Profiles = data.Profiles.Where(p => !ids.Contains(p.Id)).ToList();
        data.Subscriptions = data.Subscriptions.Where(s => !sources.Contains(s.Id)).ToList();
        data.DeletedSubscriptionItems = (excluded ?? data.DeletedSubscriptionItems)
            .Where(item => !sources.Contains(item.Key)).ToDictionary();
        data.RetiredCustomizations = data.RetiredCustomizations.Where(item => !ids.Contains(item.Key) &&
            !sources.Contains(item.Value.Profile.SourceId)).ToDictionary();
        if(ids.Contains(data.SelectedId)) data.SelectedId = "";
        if(sources.Any(id => data.OpenCollectionId == "sub:" + id)) data.OpenCollectionId = null;
        foreach(var chain in dependent) chain.RetiredLayer = true;
        try { Save(); }
        catch {
            (data.Profiles, data.Subscriptions, data.SelectedId, data.DeletedSubscriptionItems,
                data.RetiredCustomizations, data.OpenCollectionId) = before;
            foreach(var chain in dependent) chain.RetiredLayer = false;
            throw;
        }
        foreach(string source in sources){
            statuses.Remove(source);
            subscriptionUsage20.Remove(source);
            ownAccountSources20.Remove(source);
            collectionRuns.Remove("sub:" + source);
        }
    }
}
