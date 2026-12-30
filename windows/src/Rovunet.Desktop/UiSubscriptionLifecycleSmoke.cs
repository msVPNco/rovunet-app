using System.IO;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Controls;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    internal async Task<bool> RunSubscriptionLifecycle(string report)
    {
        var store = Directory.CreateTempSubdirectory("rovunet-subscription-");
        const string filename = "profiles.dpapi";
        const string old = "socks5://127.0.0.1:8001#old";
        const string dismissed = "socks5://127.0.0.1:8002#dismissed";
        const string fresh = "socks5://127.0.0.1:8003#fresh";
        const string anonymous = "anonymous-card";
        const string alias = "anonymous-alias";
        const string official = "old-rovunet";
        const string retiredUrl = "https://raw.githubusercontent.com/msVPNco/rovunet-app/feature/free-v2-encrypted-single-configs/free/rotation-2026-12/v2/catalog.json";
        var feed = PublicFeed.Presets.Single(p => p.Key == "anonymous");
        var checks = new Dictionary<string,bool>();
        UserData Read() => PrivateStore.LoadFrom<UserData>(store.FullName, filename)!;
        Profile Row(string raw, string source)
        {
            var profile = Importer.Single(raw);
            profile.SourceId = source;
            profile.CollectionId = "sub:" + source;
            profile.ItemId = Importer.Fingerprint(profile.Raw);
            return profile;
        }
        storeSaveFixture28 = () => PrivateStore.SaveIn(store.FullName, filename, data);
        MainWindow? restarted = null;
        try {
            var manual = Importer.Single("socks5://127.0.0.1:8004#Rovunet-Free");
            var dismissedRow = Row(dismissed, alias);
            data.Profiles = [Row(old, anonymous), dismissedRow, Row(old, official), manual];
            data.Subscriptions = [
                new(){Id=anonymous, Name="Anonymous", Url=feed.Url},
                new(){Id=alias, Name="Legacy Anonymous", Url="https://github.com/4n0nymou3/multi-proxy-config-fetcher/blob/main/configs/proxy_configs.txt"},
                new(){Id=official, Name="Old free", Url=retiredUrl}
            ];
            DeleteSavedProfile(dismissedRow.Id);
            checks["path_deletion_saved"] = Read().DeletedSubscriptionItems[alias].Contains(dismissedRow.ItemId);
            RetireOfficialFree();
            checks["official_free_removed_by_identity"] = Read().Profiles.All(p => p.SourceId != official)
                && Read().Subscriptions.All(s => s.Id != official) && Read().Profiles.Any(p => p.Id == manual.Id)
                && PublicFeed.IsRemoved(retiredUrl) && PublicFeed.Presets.All(p => p.Key != "rovunet");

            var persisted = Read();
            restarted = new MainWindow(persisted, true);
            restarted.storeSaveFixture28 = () => PrivateStore.SaveIn(store.FullName, filename, persisted);
            var current = new SubscriptionClient.Payload("socks5://127.0.0.1:8002#renamed" + "\n" + fresh + "\nfuture-protocol://ignored", null, "");
            restarted.subscriptionFetchFixture28 = (_, _, _) => Task.FromResult(current);
            await restarted.UpdateCollection20(anonymous);
            var saved = Read();
            checks["partial_refresh_replaces_card_and_respects_dismissal_after_restart"] =
                saved.Profiles.Count == 2 && saved.Profiles.Single(p => p.SourceId == anonymous).Raw == fresh
                && saved.Profiles.Any(p => p.Id == manual.Id) && saved.Subscriptions.Count == 1
                && saved.DeletedSubscriptionItems[anonymous].Contains(dismissedRow.ItemId);

            restarted.subscriptionFetchFixture28 = (_, _, _) => Task.FromException<SubscriptionClient.Payload>(new SafeError("FETCH_FAILED"));
            await restarted.UpdateCollection20(anonymous);
            checks["failed_refresh_keeps_valid_membership"] = Read().Profiles.Any(p => p.SourceId == anonymous && p.Raw == fresh);

            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var response = new TaskCompletionSource<SubscriptionClient.Payload>(TaskCreationOptions.RunContinuationsAsynchronously);
            restarted.subscriptionFetchFixture28 = (_, _, _) => { started.SetResult(); return response.Task; };
            var pending = restarted.UpdateCollection20(anonymous);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            restarted.DeleteSavedCollection(persisted.Profiles.Where(p => p.SourceId == anonymous).ToList());
            response.SetResult(current);
            await pending;
            await restarted.UpdateCollection20(anonymous);
            saved = Read();
            checks["card_deletion_cancels_inflight_apply_and_persists"] = saved.Subscriptions.Count == 0
                && saved.DeletedSubscriptionItems.Count == 0 && saved.Profiles.Count == 1 && saved.Profiles[0].Id == manual.Id;

            var last = Row(dismissed, anonymous);
            persisted.Profiles.Add(last);
            persisted.Subscriptions.Add(new(){Id=anonymous, Name="Anonymous", Url=feed.Url});
            restarted.DeleteSavedProfile(last.Id);
            restarted.subscriptionFetchFixture28 = (_, _, _) => Task.FromResult(new SubscriptionClient.Payload(dismissed, null, ""));
            await restarted.UpdateCollection20(anonymous);
            var manager = restarted.BuildCollectionManagement(()=>{});
            Visuals<ComboBox>(manager).Single().SelectedValue = "sub:" + anonymous;
            bool canDelete = Visuals<Button>(manager).Single(b => AutomationProperties.GetAutomationId(b)=="manage:DELETE_COLLECTION").IsEnabled;
            restarted.DeleteSubscription(anonymous);
            checks["empty_card_is_manageable_after_all_paths_dismissed"] = canDelete && Read().Subscriptions.Count == 0;
        }
        catch(Exception error) { checks["completed_without_" + error.GetType().Name] = false; }
        finally {
            restarted?.Close();
            storeSaveFixture28 = null;
            store.Delete(recursive:true);
        }
        bool passed = checks.Count == 6 && checks.Values.All(ok => ok);
        File.WriteAllText(report, JsonSerializer.Serialize(new { passed, checks }, new JsonSerializerOptions{WriteIndented=true}));
        return passed;
    }
}
