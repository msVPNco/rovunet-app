using System.IO;
using System.Text.Json;
using System.Windows;
using Rovunet.Core;
using Rovunet.Platform;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunFilteredProbeReview12(string report)
    {
        var checks=new Dictionary<string,bool>();
        var actualStarts=new List<string>();var firstBatch=new List<string>();
        var proxyBefore=new WinInetProxy().Read();
        try{
            storeSaveFixture28=()=>{};networkFixtureMode=true;
            // No real peer is ever contacted. Quick probes use only the fixture.
            var ca=Enumerable.Range(0,11).Select(i=>Importer.Single("hy2://fixture@server.example.invalid:443#CA-"+i)).ToArray();
            var other=Enumerable.Range(0,589).Select(i=>Importer.Single("hy2://fixture@server.example.invalid:443#DE-"+i)).ToArray();
            foreach(var p in ca.Concat(other)){p.CollectionId="review12";p.CollectionName="Synthetic scope";p.CountryCode=ca.Contains(p)?"CA":"DE";}
            data.Profiles=other.Concat(ca).ToList();data.SelectedId=other[0].Id;data.OpenCollectionId="review12";data.CollectionExpansionRevision=1;
            data.CollectionCountryFilters["review12"]="CA";L.Language=data.Language="en";Build();await Idle18();
            var latencies=ca.Select((p,i)=>(p.Id,Ms:(long)(11-i)*10)).ToDictionary(x=>x.Id,x=>x.Ms);
            latencies[other[0].Id]=1;
            var quickStarts=new List<string>();
            handshakeFixture30=(p,plan,stop)=>{quickStarts.Add(p.Id);return Task.FromResult(new QuickProbe30(true,latencies.GetValueOrDefault(p.Id,999),"",plan.Mechanism));};
            var oldAt=DateTimeOffset.UtcNow.AddMinutes(-1);data.CollectionTestStarted["review12"]=oldAt;
            data.Measurements[other[0].Id]=new(){Verified=true,ElapsedMs=1,SampledAt=DateTimeOffset.UtcNow};
            var oldOther=JsonSerializer.Serialize(data.Measurements[other[0].Id]);
            checks["active_or_selected_foreign_row_stays_visible_but_outside_scope"]=groups.Single().Members.Any(p=>p.Id==other[0].Id)&&CountryTestScope(groups.Single().Members).Length==11;
            QuickPing29(data.Profiles.ToList());await collectionTask!.WaitAsync(TimeSpan.FromSeconds(15));
            checks["quick_600_collection_only_11_CA"]=quickStarts.Count==11&&quickStarts.ToHashSet().SetEquals(ca.Select(p=>p.Id))&&collectionRuns["review12"].Total==11;
            SortGroup(data.Profiles.ToList(),false);await Idle18();
            var expected=ca.Reverse().Select(p=>p.Id).ToArray();
            checks["manual_sort_uses_quick_results_and_only_CA"]=data.Profiles.Where(p=>p.CountryCode=="CA").Select(p=>p.Id).SequenceEqual(expected)&&data.Profiles.Where(p=>p.CountryCode=="DE").SequenceEqual(other);
            // Install deliberately contradictory old HTTPS samples for CA. They
            // must not replace the already visible quick-sort order.
            foreach(var p in ca)data.Measurements[p.Id]=new(){Verified=true,ElapsedMs=200-latencies[p.Id],SampledAt=oldAt.AddSeconds(1)};
            collectionProbeFixture=(p,ct)=>{actualStarts.Add(p.Id);return Task.FromResult(new AgentReply{Verified=true,ElapsedMs=latencies.GetValueOrDefault(p.Id,999)});};
            StartCollectionTest(data.Profiles.ToList(),1,false);await collectionTask!.WaitAsync(TimeSpan.FromSeconds(15));
            checks["precise_starts_in_captured_quick_order"]=actualStarts.SequenceEqual(expected);
            checks["outside_country_saved_https_and_round_preserved"]=oldOther==JsonSerializer.Serialize(data.Measurements[other[0].Id])&&data.CollectionTestStarted["review12"]==oldAt;
            quickStarts.Clear();QuickPing29([other[0]],collectionScope:false);await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            checks["explicit_single_profile_action_remains_available"]=quickStarts.SequenceEqual(new[]{other[0].Id});
            data.CollectionCountryFilters["review12"]="JP";BuildCards();var previous=collectionTask;
            QuickPing29(data.Profiles.ToList());checks["no_matching_country_does_not_start_probe"]=ReferenceEquals(previous,collectionTask);
            // Mixed serial/parallel paths verify actual initial dispatch order.
            var serial=Importer.Single("hy2://fixture@server.example.invalid:443#Serial");
            var fast=Importer.Single("socks5://127.0.0.1:1080#Parallel1");
            var slow=Importer.Single("socks5://127.0.0.1:1081#Parallel2");
            foreach(var p in new[]{serial,fast,slow}){p.CollectionId="mixed12";p.CountryCode="CA";}
            data.CollectionCountryFilters.Clear();data.Profiles=[serial,fast,slow];data.SelectedId=serial.Id;data.OpenCollectionId="mixed12";collectionRuns.Clear();Build();await Idle18();
            var gate=new TaskCompletionSource<AgentReply>(TaskCreationOptions.RunContinuationsAsynchronously);
            collectionProbeFixture=(p,ct)=>{firstBatch.Add(p.Id);return p.Id==serial.Id?gate.Task.WaitAsync(ct):Task.FromResult(new AgentReply{Verified=true,ElapsedMs=10});};
            StartCollectionTest(data.Profiles.ToList(),1,false);await Idle18();
            checks["serial_first_is_not_overtaken_by_parallel_paths"]=firstBatch.SequenceEqual(new[]{serial.Id});
            gate.TrySetResult(new(){Verified=true,ElapsedMs=5});await collectionTask!.WaitAsync(TimeSpan.FromSeconds(10));
            checks["mixed_queue_completes_in_display_order"]=firstBatch.SequenceEqual(new[]{serial.Id,fast.Id,slow.Id});
            // Two independent subscription/manual collections, with different
            // filters and a stale global value loaded from Preview.16.
            var mahsaDe=Importer.Single("hy2://fixture@server.example.invalid:443#MahsaDE");
            var mahsaCa=Importer.Single("hy2://fixture@server.example.invalid:443#MahsaCA");
            var free=Importer.Single(FreeRoutes08.Create("free-warp-psiphon",""));
            foreach(var p in new[]{mahsaDe,mahsaCa}){p.SourceId="mahsa17";p.CollectionId="sub:mahsa17";p.CollectionName="Mahsa";}
            mahsaDe.CountryCode="DE";mahsaCa.CountryCode="CA";free.CollectionId="free17";free.CollectionName="WARP + Psiphon";
            data.Profiles=[mahsaDe,mahsaCa,free];data.SelectedId=free.Id;data.OpenCollectionId="sub:mahsa17";data.CountryFilter="JP";data.CollectionCountryFilters.Clear();collectionRuns.Clear();Build();
            await Idle18();
            checks["legacy_global_filter_does_not_hide_any_card"]=groups.Count==2&&rows.Count==3;
            var mahsa=groups.Single(g=>g.Key=="sub:mahsa17");
            var de=mahsa.Menu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i=>Equals(i.Tag,"DE"));
            de.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));await Idle18();
            checks["country_menu_filters_only_mahsa_keeps_free"]=groups.Count==2&&rows.Select(r=>r.Profile.Id).ToHashSet().SetEquals(new[]{mahsaDe.Id,free.Id})&&CountryFilter17("sub:mahsa17")=="DE"&&CountryFilter17("free17")=="";
            checks["tests_scoped_separately"]=CountryTestScope(data.Profiles).Select(p=>p.Id).ToHashSet().SetEquals(new[]{mahsaDe.Id,free.Id});
            var saved=JsonSerializer.Deserialize<UserData>(JsonSerializer.Serialize(data))!;
            checks["filter_roundtrip_is_per_collection"]=saved.CollectionCountryFilters.Count==1&&saved.CollectionCountryFilters["sub:mahsa17"]=="DE";
            activeProfile=mahsaDe;connectionAttempt28=free;SetState(new(){State="connecting"});
            checks["stale_mahsa_not_connecting"]=CardActivity30(groups.Single(g=>g.Key=="sub:mahsa17"))?.Running!=true;
            checks["warp_owns_connecting_and_cancel"]=CardActivity30(groups.Single(g=>g.Key=="free17"))?.Text==L.Text("CONNECTING")&&System.Windows.Automation.AutomationProperties.GetName(groups.Single(g=>g.Key=="free17").Connect)==L.Text("CANCEL")&&heroName21.Text==free.Name;
            SetState(new(){State="disconnecting"});
            checks["disconnecting_is_attributed_to_actual_previous_connection"]=CardActivity30(groups.Single(g=>g.Key=="sub:mahsa17"))?.Text==L.Text("DISCONNECTING")&&CardActivity30(groups.Single(g=>g.Key=="free17"))?.Running!=true;
            SetState(new());activeProfile=null;connectionAttempt28=null;
            var caMenu=groups.Single(g=>g.Key=="sub:mahsa17").Menu.Items.OfType<System.Windows.Controls.MenuItem>().Single(i=>Equals(i.Tag,"CA"));
            caMenu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));await Idle18();
            checks["multiple_countries_persist_and_scope"]=CountryFilter17("sub:mahsa17")=="CA,DE"&&CountryTestScope(data.Profiles).Length==3&&CountryFilter17("free17")=="";
            SetCountryFilter("sub:mahsa17","invalid,??");await Idle18();
            checks["invalid_country_cannot_hide_list"]=CountryTestScope(data.Profiles).Length==3;
            checks["conflicting_flags_are_unknown"]=CountryTag.From("\U0001F1FA\U0001F1F8 \U0001F1E9\U0001F1EA")=="";
            SetCountryFilter("sub:mahsa17","JP");await Idle18();
            checks["zero_match_keeps_card_and_reset_menu"]=groups.Count==2&&groups.Single(g=>g.Key=="sub:mahsa17").Members.Count==0&&groups.Single(g=>g.Key=="sub:mahsa17").AllMembers.Count==2&&groups.Single(g=>g.Key=="sub:mahsa17").Menu.Items.OfType<System.Windows.Controls.MenuItem>().Any(i=>Equals(i.Tag,"COUNTRY_ALL"));
            SetCountryFilter("sub:mahsa17","");await Idle18();
            checks["reset_only_own_card_preserves_all_profiles"]=rows.Count==3&&data.Profiles.Count==3;
            checks["no_proxy_or_live_agent_side_effects"]=new WinInetProxy().Read()==proxyBefore&&client==null&&testing==null;
        }catch(Exception e){checks["exception"]=false;File.WriteAllText(report+".error",e.ToString());}
        finally{if(currentCollection is{Running:true}){CancelCollectionTest();try{if(collectionTask!=null)await collectionTask.WaitAsync(TimeSpan.FromSeconds(5));}catch{checks["fixture_cleanup"]=false;}}durationTimer.Stop();routingTimer28.Stop();handshakeFixture30=null;collectionProbeFixture=null;storeSaveFixture28=null;}
        bool passed=checks.Count>0&&checks.Values.All(v=>v);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,fixture="synthetic",liveRemoteNetwork=false,ownerStoreTouched=false},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
}
