using System.IO;
using System.Text.Json;
using System.Windows;
using Rovunet.Core;
using Rovunet.Platform;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunCardActivity30(string report)
    {
        var checks=new Dictionary<string,bool>();string phase="start",folder=Path.GetDirectoryName(report)!;Directory.CreateDirectory(folder);var proxy=new WinInetProxy().Read();const string source="activity30";
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var checkpoints=new Dictionary<string,long>();
        void Mark(string name){phase=name;checkpoints[name]=clock.ElapsedMilliseconds;}
        try{
            storeSaveFixture28=()=>{};L.Language=data.Language="en";data.Theme="dark";Width=480;Height=900;ApplyTheme();
            var p=Importer.Single("hy2://fixture@127.0.0.1:19499#Activity");p.SourceId=source;p.CollectionId="sub:"+source;p.CollectionName="Activity";
            var other=Importer.Single("socks5://127.0.0.1:19498#Other");other.CollectionId="other30";data.Profiles=[p,other];data.Subscriptions=[new(){Id=source,Name="Activity",Url="https://feed.example.invalid/activity.txt"}];data.SelectedId=p.Id;data.OpenCollectionId=null;data.CollectionExpansionRevision=1;
            Build();Mark("runtime");await StartHtml29();Mark("first_card");await WaitForFixtureHome21();Mark("interactive");Activate();html29!.Focus();
            string card="document.querySelector('[data-group=\"sub:activity30\"]')";
            string text=card+"?.querySelector('.collection-activity')?.textContent";
            string running=card+"?.querySelector('.collection-activity')?.dataset.busy";
            async Task<bool> Wait(string expression){for(int i=0;i<150;i++){if(htmlReady29&&await html29.CoreWebView2.ExecuteScriptAsync("Boolean("+expression+")").WaitAsync(TimeSpan.FromSeconds(4))=="true")return true;await Task.Delay(35);}return false;}
            async Task Click(string expression){if(!await Wait(expression+"!=null"))throw new InvalidOperationException("Missing control at "+phase);await html29.CoreWebView2.ExecuteScriptAsync("("+expression+").click()");}
            string Menu(string key)=>"[...document.querySelectorAll('.menu button')].find(b=>!b.closest('details:not([open])')&&b.getAttribute('aria-label')==="+JsonSerializer.Serialize(L.Text(key))+")";
            async Task Update(){await Click(card+".querySelector('.collection-top .actions button:last-child')");await Click(Menu("UPDATE"));}
            checks["closed_card_ready"]=await Wait(card+"!=null&&"+card+".querySelector('.profiles')===null");
            phase="update_success";var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var reply=new TaskCompletionSource<SubscriptionClient.Payload>(TaskCreationOptions.RunContinuationsAsynchronously);
            subscriptionFetchFixture28=(_,_,_)=>{ready.TrySetResult();return reply.Task;};await Update();await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            checks["updating_stays_on_closed_target_card_until_fetch_finishes"]=await Wait(text+"==="+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATING"))+"&&"+running+"==='true'");
            await Task.Delay(700);Notify("Unrelated fixture notice");QueueHtml29();checks["updating_is_not_replaced_by_footer_or_telemetry"]=await Wait(text+"==="+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATING")));
            await Click(card+".querySelector('.collection-top .actions button[aria-expanded]')");checks["updating_remains_when_card_is_opened"]=await Wait(card+".querySelector('.profiles')!==null&&"+running+"==='true'");
            HtmlCommand30("language","","fa");checks["running_update_relabels_with_language"]=await Wait("document.documentElement.lang==='fa'&&"+text+"==="+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATING")));
            Mark("update_success");reply.SetResult(new("hy2://fixture@127.0.0.1:19499#Updated",null,""));checks["successful_update_ends_with_card_completion"]=await Wait(running+"==='false'&&"+text+".startsWith("+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATED")+" · ")+")")&&
                !updatingSubscriptions20.Contains(source)&&latestChanges21.TryGetValue(source,out var changes)&&
                changes.Added+changes.Changed==1&&changes.Removed==changes.Added&&
                await Wait(text+"==="+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATED")+$" · +{changes.Added}  ↻{changes.Changed}  −{changes.Removed} · {subscriptionOutcomes30[source].At.ToLocalTime():HH:mm}"));
            Mark("completion_visible");
            checks["update_visible_within_four_seconds"]=checkpoints["completion_visible"]-checkpoints["update_success"]<4000;
            checks["update_preserves_other_collection"]=data.Profiles.Any(x=>ReferenceEquals(x,other));
            phase="update_error";string before=JsonSerializer.Serialize(data.Profiles);ready=new(TaskCreationOptions.RunContinuationsAsynchronously);reply=new(TaskCreationOptions.RunContinuationsAsynchronously);subscriptionFetchFixture28=(_,_,_)=>{ready.TrySetResult();return reply.Task;};await Update();await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            checks["retry_shows_updating_instead_of_old_completion"]=await Wait(running+"==='true'");reply.SetException(new SafeError("FETCH_FAILED"));checks["failure_replaces_updating_and_preserves_profiles"]=await Wait(text+"==="+JsonSerializer.Serialize(L.Text("FETCH_FAILED"))+"&&"+running+"==='false'")&&before==JsonSerializer.Serialize(data.Profiles)&&CardActivity30(groups.Single(g=>g.Key=="sub:"+source))!.Ink==Red;
            phase="quick_test";var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource<QuickProbe30>(TaskCreationOptions.RunContinuationsAsynchronously);handshakeFixture30=(_,plan,stop)=>{gate.TrySetResult();return release.Task.WaitAsync(stop);};
            await Click(card+".querySelector('.collection-top .actions button[aria-expanded]')");await Click(card+".querySelector('[data-test=quick-ping]')");await gate.Task.WaitAsync(TimeSpan.FromSeconds(5));checks["quick_test_has_persistent_closed_card_activity"]=await Wait(running+"==='true'&&"+text+".includes('0/1')");
            release.SetResult(new(true,400,"","hysteria2-auth"));await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));checks["completed_quick_test_replaces_previous_update_failure"]=await Wait(running+"==='false'&&"+text+".includes("+JsonSerializer.Serialize(L.Text("GROUP_DONE"))+")")&&CardActivity30(groups.Single(g=>g.Key=="sub:"+source))!.Ink==Green;
            phase="cancel_test";gate=new(TaskCreationOptions.RunContinuationsAsynchronously);handshakeFixture30=async(_,plan,stop)=>{gate.TrySetResult();await Task.Delay(Timeout.Infinite,stop);return new(false,0,"CANCELLED",plan.Mechanism);};await Click(card+".querySelector('[data-test=quick-ping]')");await gate.Task.WaitAsync(TimeSpan.FromSeconds(5));await Click(card+".querySelector('[data-test=quick-ping]')");await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));checks["cancel_finishes_card_activity"]=await Wait(running+"==='false'&&"+text+".includes("+JsonSerializer.Serialize(L.Text("CANCELLED"))+")");
            phase="accurate_test";networkFixtureMode=true;gate=new(TaskCreationOptions.RunContinuationsAsynchronously);var https=new TaskCompletionSource<AgentReply>(TaskCreationOptions.RunContinuationsAsynchronously);collectionProbeFixture=(_,stop)=>{gate.TrySetResult();return https.Task.WaitAsync(stop);};await Click(card+".querySelector('.collection-top .actions button:last-child')");await Click(Menu("DETAILED_HTTPS"));await gate.Task.WaitAsync(TimeSpan.FromSeconds(5));checks["accurate_test_has_explicit_https_activity_until_completion"]=await Wait(running+"==='true'&&"+text+".includes("+JsonSerializer.Serialize(L.Text("DETAILED_HTTPS"))+")");https.SetResult(new(){Verified=true,ElapsedMs=450});await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));checks["accurate_completion_is_displayed_after_result_is_saved"]=await Wait(running+"==='false'&&"+text+".includes("+JsonSerializer.Serialize(L.Text("GROUP_DONE"))+")")&&data.Measurements.Values.Any(m=>m.Verified);networkFixtureMode=false;collectionProbeFixture=null;
            foreach(var language in new[]{"en","fa","ru","zh-CN"}){L.Language=data.Language=language;Build();QueueHtml29();checks["completed_activity_translates_"+language]=await Wait("document.documentElement.lang==="+JsonSerializer.Serialize(language)+"&&"+text+".includes("+JsonSerializer.Serialize(L.Text("GROUP_DONE"))+")");}
            Mark("capture");using(var image=File.Create(Path.Combine(folder,"closed-card-activity.png")))await html29.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image).WaitAsync(TimeSpan.FromSeconds(10));
            Mark("startup_cards");
            L.Language=data.Language="en";
            int calls=0;
            subscriptionFetchFixture28=(_,_,_)=>{
                calls++;
                return Task.FromResult(new SubscriptionClient.Payload("hy2://fixture@127.0.0.1:19499#Auto",null,""));
            };
            await RefreshStartupCards23();await RefreshStartupCards23();
            var updated=data.Profiles.Single(p=>p.SourceId==source);
            checks["startup_refresh_once_keeps_order"]=calls==1 && updated.Name=="Auto" &&
                data.Profiles[0]==updated && data.Profiles[1]==other;
            checks["startup_result_visible"]=await Wait(running+"==='false'&&"+text+".startsWith("+JsonSerializer.Serialize(L.Text("SUBSCRIPTION_UPDATED"))+")");
            checks["private_row_has_no_donation_quota"]=!ProfileHost(updated).Contains("GiB");
            updated.FreeDonation="synthetic";updated.FreeQuotaGiB=50;updated.FreeUsedBytes=3L<<30;updated.FreeUsageAt=DateTimeOffset.UtcNow;updated.FreeDeadline=null;
            data.OpenCollectionId="sub:"+source;BuildCards();QueueSubscriptionResult22();
            string limit=card+"?.querySelector('.profile-host')?.textContent";
            checks["shared_quota_and_remaining_visible_on_row"]=await Wait(limit+"?.includes('50 GiB shared')&&"+limit+"?.includes('47 GiB')&&"+limit+"?.includes('No expiry')");
            checks["shared_progress_shows_sample_time"]=await Wait("document.querySelector('.donation-usage progress')?.value===6&&document.querySelector('.donation-stamp')?.textContent.includes('UTC')");
            updated.FreeUsedBytes=49L<<30;
            BuildCards();QueueSubscriptionResult22();
            checks["49_of_50_leaves_one"]=await Wait(limit+"?.includes('1 GiB remaining')&&document.querySelector('.donation-usage progress')?.value===98");
            Mark("quota_languages");
            foreach(var lang in Languages.All)foreach(string theme in new[]{"light","dark","amoled"}){
                L.Language=data.Language=lang.Code;data.Theme=theme;ApplyTheme();Build();QueueSubscriptionResult22();
                checks["free_"+lang.Code+"_"+theme]=await Wait("document.documentElement.lang==="+JsonSerializer.Serialize(lang.Code)+
                    "&&document.querySelector('.donation-usage progress')?.value===98&&"+limit+"?.includes("+JsonSerializer.Serialize(FreeView24(updated).balance)+")");
            }
            L.Language=data.Language="en";data.Theme="dark";ApplyTheme();Build();
            updated.FreeUsedBytes=0;
            BuildCards();QueueSubscriptionResult22();
            checks["zero_report_is_not_unknown"]=await Wait(limit+"?.includes('50 GiB remaining')&&document.querySelector('.donation-usage progress')?.value===0");
            updated.FreeUsedBytes=null;updated.FreeUsageAt=null;
            BuildCards();QueueSubscriptionResult22();
            checks["unknown_usage_not_assumed_unused"]=await Wait(limit+"?.includes('50 GiB shared')&&"+limit+"?.includes('Remaining unknown')&&!document.querySelector('.donation-usage progress')");
            var second=new Profile{FreeDonation="synthetic",FreeQuotaGiB=50};
            var another=new Profile{FreeDonation="other",FreeQuotaGiB=50};
            checks["shared_quota_rendered_once_per_donation"]=FreeViews24(new[]{updated,second,another}).Count()==2;
            var random=new Random(724);int chosen=0;
            for(int i=0;i<1200;i++)if(DonationOrder24(new[]{updated,second,another},random)[0][0].FreeDonation=="other")chosen++;
            checks["donations_not_weighted_by_paths"]=chosen>520&&chosen<680;
            updated.CountryCode="DE";
            L.Language="fa";search.Text="آلمان";RefreshCards();
            checks["country_lookup_uses_ui_language"]=CountryName("DE").Contains("آلمان") &&
                rows.Any(r=>r.Profile.Id==updated.Id&&r.Tile.Visibility==Visibility.Visible);
            L.Language="en";search.Clear();
            checks["country_unknown_remains_unknown"]=CountryTag.From("cdn.example.invalid")==""&&CountryName("DE")=="Germany";
            Mark("quota_ui");
            checks["country_reference_labels"]=CountryTag.From("🇺🇸 [US] Alpha")=="US"&&CountryTag.From("[US] Beta")=="US"&&
                CountryTag.From("آمریکا | Gamma")=="US"&&CountryTag.From("United States Delta")=="US"&&
                CountryTag.From("🇩🇪 Berlin")=="DE"&&CountryTag.From("Unknown")=="";
            var a=new Uri("https://a.example.test/sub/a.json");var b=new Uri("https://b.example.test/sub/b.json");
            List<Profile> Fixture(int start,int count)=>Enumerable.Range(start,count).Select(n=>Importer.Single($"socks5://127.0.0.1:{20000+n}#Synthetic{n}")).ToList();
            var store=Path.Combine(folder,"fixture24");
            storeSaveFixture28=()=>PrivateStore.SaveIn(store,"profiles.dpapi",data);
            CommitSubscription20(a,Fixture(20,5),"Private A");
            CommitSubscription20(b,Fixture(40,2),"Private B");
            string aid=Importer.Fingerprint(a.AbsoluteUri),bid=Importer.Fingerprint(b.AbsoluteUri);
            var priorA=data.Profiles.Where(p=>p.SourceId==aid).ToArray();
            var doomed=priorA.Last();data.SelectedId=doomed.Id;
            data.PinnedProfileIds.Add(doomed.Id);data.LocalOverrideSources[doomed.Id]=doomed.Raw;
            data.LocalOverrideNames[doomed.Id]=doomed.Name;doomed.Name="Edited locally";
            var chain=Importer.Single(ChainProfiles.Create("Protected chain",new[]{doomed,other}));data.Profiles.Add(chain);
            data.CollectionCountryFilters["sub:"+aid]="DE";
            activeProfile=doomed;SetState(new(){State="connected"});networkFixtureMode=false;
            Mark("retirement");
            var changed=Fixture(20,3);
            await PrepareManagedReplacement(data.Subscriptions.Single(s=>s.Id==aid),changed,false);
            checks["active_member_retired_disconnects"]=state.State=="disconnected";
            CommitSubscription20(a,changed,"Private A");
            var saved=PrivateStore.LoadFrom<UserData>(store,"profiles.dpapi")!;
            checks["private_5_to_3_filtered_after_reload"]=saved.Profiles.Count(p=>p.SourceId==aid)==3&&saved.SelectedId!=doomed.Id&&
                saved.Profiles.All(p=>p.Id!=doomed.Id&&p.Id!=priorA[3].Id);
            checks["manual_and_other_sources_preserved"]=saved.Profiles.Count(p=>p.SourceId==bid)==2&&saved.Profiles.Any(p=>p.Id==other.Id)&&saved.Profiles.Any(p=>p.Id==updated.Id);
            checks["retired_override_preserved_inactive"]=saved.RetiredCustomizations.TryGetValue(doomed.Id,out var backup)&&backup.Pinned&&backup.Profile.Name=="Edited locally";
            checks["retired_chain_preserved_inactive"]=saved.Profiles.Any(p=>p.Id==chain.Id&&p.RetiredLayer&&!p.CanConnect);
            Mark("retirement_complete");
            checks["no_network_or_owner_store_changed"]=client==null&&testing==null&&proxy==new WinInetProxy().Read();
        }catch(Exception error){checks["exception_at_"+phase]=false;File.WriteAllText(report+".error",error.ToString());}
        finally{htmlPageTimer29.Stop();durationTimer.Stop();routingTimer28.Stop();subscriptionFetchFixture28=null;handshakeFixture30=null;storeSaveFixture28=null;networkFixtureMode=false;collectionProbeFixture=null;}
        bool passed=checks.Count>0&&checks.Values.All(x=>x);File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,checkpoints,realHtmlCommands=true,delayedFetchAndProbeAdapters=true,liveRemoteNetwork=false,ownerStoreTouched=false},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
}
