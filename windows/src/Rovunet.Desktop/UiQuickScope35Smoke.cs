using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunQuickScope35(string report)
    {
        var checks=new Dictionary<string,bool>();int accepted=0,received=0,pointers=0,saves=0;string phase="start",folder=Path.GetDirectoryName(report)!;Directory.CreateDirectory(folder);var proxyBefore=new WinInetProxy().Read();
        using var lifetime=new CancellationTokenSource();using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;
        var server=Task.Run(async()=>{try{while(!lifetime.IsCancellationRequested){using var socket=await listener.AcceptTcpClientAsync(lifetime.Token);Interlocked.Increment(ref accepted);var bytes=new byte[32];int count=await socket.GetStream().ReadAsync(bytes,lifetime.Token);Interlocked.Add(ref received,count);}}catch(OperationCanceledException){}catch(SocketException){}});
        async Task<bool> Wait(string expression)
        {
            var ready = System.Diagnostics.Stopwatch.StartNew();
            while (ready.Elapsed < TimeSpan.FromSeconds(8))
            {
                if (htmlReady29 && await html29!.CoreWebView2.ExecuteScriptAsync("Boolean("+expression+")")
                    .WaitAsync(TimeSpan.FromSeconds(4)) == "true")
                    return true;
                await Task.Delay(25);
            }
            return false;
        }
        async Task Click(string selector)
        {
            string query = "document.querySelector(" + JsonSerializer.Serialize(selector) + ")";
            if (!await Wait(query + " && !" + query + ".disabled"))
            {
                string state = htmlReady29 ? await html29!.CoreWebView2.ExecuteScriptAsync(
                    "Array.from(document.querySelectorAll('.collection .test-button'),b=>({group:b.closest('[data-group]')?.dataset.group,state:b.dataset.state,disabled:b.disabled}))")
                    .WaitAsync(TimeSpan.FromSeconds(4)) : "renderer not ready";
                throw new InvalidOperationException($"Quick test control unavailable: {selector}; observed {state}");
            }
            var web = html29!.CoreWebView2;
            await web.ExecuteScriptAsync(query + ".scrollIntoView({block:'center',behavior:'instant'})").WaitAsync(TimeSpan.FromSeconds(4));
            await Task.Delay(40);
            using var point = JsonDocument.Parse(await web.ExecuteScriptAsync(
                "(()=>{const b="+query+",r=b.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+r.height/2;return{x,y,hit:b.contains(document.elementFromPoint(x,y)),disabled:b.disabled}})()")
                .WaitAsync(TimeSpan.FromSeconds(4)));
            var p = point.RootElement;
            if (!p.GetProperty("hit").GetBoolean() || p.GetProperty("disabled").GetBoolean())
                throw new InvalidOperationException("Quick test control is not reachable by pointer");
            foreach (string type in new[] { "mousePressed", "mouseReleased" })
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", JsonSerializer.Serialize(new
                {
                    type, x=p.GetProperty("x").GetDouble(), y=p.GetProperty("y").GetDouble(), button="left", clickCount=1
                })).WaitAsync(TimeSpan.FromSeconds(4));
            pointers++;
        }
        try{
            storeSaveFixture28=()=>saves++;
            var direct=Enumerable.Range(1,20).Select(i=>Importer.Single("socks5://127.0.0.1:"+port+"#Direct-"+i)).ToArray();
            var dns=new[]{"dnstt","dnstt_ssh","sayedns","sayedns_ssh","soar","soar_ssh","vaydns","vaydns_ssh","slipstream","slipstream_ssh"}.Select(kind=>Importer.Single(ManualProfiles.Dns(kind,kind,"t.example.invalid","127.0.0.1:5353","udp",new string('a',64),"127.0.0.1","22","fixture","fixture"))).ToArray();
            foreach(var p in direct.Concat(dns)){p.CollectionId="quickscope35";p.CollectionName="Quick scope";}
            data.Profiles=dns.Concat(direct).ToList();data.SelectedId=direct[0].Id;data.OpenCollectionId="quickscope35";data.CollectionExpansionRevision=1;L.Language=data.Language="en";Width=620;Build();await StartHtml29();await WaitForFixtureHome21();lifetime.CancelAfter(TimeSpan.FromSeconds(100));Activate();html29!.Focus();await Idle18();
            checks["ten_dns_variants_remain_connectable_and_manually_available"]=dns.Length==10&&dns.All(p=>p.CanConnect&&data.Profiles.Contains(p));
            QuickPing29(data.Profiles.ToList());await collectionTask!.WaitAsync(TimeSpan.FromSeconds(8));await Task.Delay(90);var run=collectionRuns["quickscope35"];
            checks["quick_thirty_card_group_tests_only_twenty_direct"]=accepted==20&&received==0&&run.Total==20&&run.Completed==20&&run.Passed==20&&run.ExcludedDns==10;
            checks["dns_gets_no_fake_quick_result_or_ping_measurement"]=dns.All(p=>!run.Results.ContainsKey(p.Id)&&!data.PingMeasurements.ContainsKey(p.Id)&&run.Pending[p.Id]=="QUICK_DNS_EXCLUDED");
            checks["quick_keeps_accurate_measurements_separate"]=data.Measurements.Count==0&&testing==null&&client==null;
            checks["excluded_dns_explanation_is_muted"]=rows.Where(r=>dns.Contains(r.Profile)).All(r=>r.Result.Text==L.Text("QUICK_DNS_EXCLUDED")&&r.Result.Foreground==Muted);
            // Assert counts on the completed mixed run before subsequent tests replace it.
            {
                var priorUiLanguage = L.Language;
                var priorLanguage = data.Language;
                var priorTheme = data.Theme;
                try
                {
                foreach(var language in new[]{"en","fa","ru","zh-CN"})foreach(var theme in new[]{"light","dark","amoled"}){L.Language=data.Language=language;data.Theme=theme;ApplyTheme();Build();await Idle18();string text=CollectionRunText30(collectionRuns["quickscope35"]);checks[language+theme+"_scope_counts_and_localized_hint"]=text.Contains(string.Format(L.Text("QUICK_DIRECT_SCOPE"),20,10))&&L.Text("QUICK_DNS_EXCLUDED")!="QUICK_DNS_EXCLUDED"&&L.Text("ROUTING_DIRECT_ONLY_HINT")!="ROUTING_DIRECT_ONLY_HINT";}
                }
                finally
                {
                    data.Language = priorLanguage;
                    L.Language = priorUiLanguage;
                    data.Theme = priorTheme;
                    ApplyTheme();
                    Build();
                    await Idle18();
                }
            }
            phase="loopback-cleanup";lifetime.Cancel();listener.Stop();await server.WaitAsync(TimeSpan.FromSeconds(2));phase="all-direct-fail";var failedClock=System.Diagnostics.Stopwatch.StartNew();QuickPing29(data.Profiles.ToList());await collectionTask!.WaitAsync(TimeSpan.FromSeconds(20));run=collectionRuns["quickscope35"];
            checks["all_direct_failures_never_start_dns_fallback"]=run.Passed==0&&run.Completed==20&&run.Results.Count==20&&run.Total==20&&dns.All(p=>!run.Results.ContainsKey(p.Id)&&!data.PingMeasurements.ContainsKey(p.Id));
            checks["twenty_closed_ports_finish_within_four_worker_budget"]=failedClock.Elapsed.TotalSeconds<20;
            var hy=Importer.Single("hy2://fixture@server.example.invalid:443#Stop-fixture");hy.CollectionId="quickscope35";hy.CollectionName="Quick scope";data.Profiles=data.Profiles.Where(p=>p!=direct[0]).Prepend(hy).ToList();data.SelectedId=hy.Id;Build();
            var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);handshakeFixture30=async(_,plan,stop)=>{ready.TrySetResult();await Task.Delay(Timeout.Infinite,stop);return new(false,0,"CANCELLED",plan.Mechanism);};
            phase="pointer-start-stop";await Click(".collection .test-button[data-state='ping']");await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));checks["single_pointer_click_starts_quick_test_with_stop_state"]=await Wait("document.querySelector('.collection .test-button[data-state=\"stop\"]')?.getAttribute('aria-busy')==='true'");
            const string quickButton = "document.querySelector('[data-group=quickscope35] .test-button')";
            await html29!.CoreWebView2.ExecuteScriptAsync(quickButton + ".focus({preventScroll:true})").WaitAsync(TimeSpan.FromSeconds(4));
            htmlLastModel29 = "";
            QueueHtml29();
            await Idle18();
            checks["refresh_preserves_running_quick_control_and_focus"]=await Wait(
                quickButton + "?.dataset.state==='stop'&&document.activeElement===" + quickButton);

            await html29.CoreWebView2.ExecuteScriptAsync("window.quickButton35=" + quickButton).WaitAsync(TimeSpan.FromSeconds(4));
            RefreshQuickGroup(collectionRuns["quickscope35"], []);
            await Idle18();
            checks["probe_update_keeps_the_live_stop_button"]=await Wait(
                quickButton + "===window.quickButton35&&" + quickButton + "?.dataset.state==='stop'");
            phase = "pointer-stop";
            await Click(".collection .test-button[data-state='stop']");
            await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            checks["stop_pointer_cancels_without_starting_dns_or_https"]=collectionRuns["quickscope35"].Cancelled&&!collectionRuns["quickscope35"].Running&&dns.All(p=>!data.PingMeasurements.ContainsKey(p.Id))&&data.Measurements.Count==0;

            phase = "pointer-restart";
            ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            await html29.CoreWebView2.ExecuteScriptAsync("window.quickButton35=" + quickButton).WaitAsync(TimeSpan.FromSeconds(4));
            await Click(".collection .test-button[data-state='ping']");
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            checks["same_control_restarts_after_stop"]=await Wait(quickButton+"===window.quickButton35&&"+quickButton+"?.dataset.state==='stop'");
            await Click(".collection .test-button[data-state='stop']");
            await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            phase = "isolated_probe_row_update";
            var sibling = Importer.Single("hy2://fixture@server.example.invalid:444#Sibling");
            sibling.CollectionId = hy.CollectionId;
            sibling.CollectionName = hy.CollectionName;
            data.Profiles.Add(sibling);
            data.Measurements[hy.Id] = new() { Verified = true, ElapsedMs = 437, SampledAt = DateTimeOffset.UtcNow };
            measurements[hy.Id] = new() { Verified = true, ElapsedMs = 437 };
            Build();
            var firstResult = new TaskCompletionSource<QuickProbe30>(TaskCreationOptions.RunContinuationsAsynchronously);
            var heldResult = new TaskCompletionSource<QuickProbe30>(TaskCreationOptions.RunContinuationsAsynchronously);
            handshakeFixture30 = (profile, _, stop) => (profile == hy ? firstResult : heldResult).Task.WaitAsync(stop);
            QuickPing29([hy, sibling]);
            string target = "document.querySelector(" + JsonSerializer.Serialize("[data-profile=\"" + hy.Id + "\"]") + ")";
            string held = "document.querySelector(" + JsonSerializer.Serialize("[data-profile=\"" + sibling.Id + "\"]") + ")";
            bool hasRows = await Wait(target + "&&" + held + "&&document.querySelector('progress')");
            if (hasRows)
            {
                await html29!.CoreWebView2.ExecuteScriptAsync("window.probeSibling=" + held + ";window.probeSibling.focus();");
                firstResult.SetResult(new(true, 37, "", "hysteria2-auth"));
                checks["quick_updates_only_tested_row_and_keeps_both_latency_values"] = await Wait(
                    target + ".querySelector('.direct-ping .probe-number').textContent==='37 ms'&&" +
                    target + ".querySelector('.ping .probe-number').textContent==='437 ms'&&" +
                    held + "===window.probeSibling&&" + held + ".querySelector('.direct-ping').hidden&&" +
                    "document.activeElement===window.probeSibling&&document.querySelector('progress').value===1");
            }
            else checks["quick_updates_only_tested_row_and_keeps_both_latency_values"] = false;
            heldResult.TrySetResult(new(true, 52, "", "hysteria2-auth"));
            firstResult.TrySetResult(new(true, 37, "", "hysteria2-auth"));
            await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            checks["quick_completion_keeps_the_existing_profile_nodes"] = hasRows && await Wait(
                held + "===window.probeSibling&&" + held + ".querySelector('.direct-ping .probe-number').textContent==='52 ms'&&" +
                "document.querySelector('.test-button').dataset.state==='ping'");
            data.Profiles.Remove(sibling);
            data.PingMeasurements.Remove(sibling.Id);
            data.Measurements.Remove(hy.Id);
            measurements.Remove(hy.Id);

            var chain=Importer.Single(ChainProfiles.Create("DNS chain",new[]{dns[0],direct[0]}));chain.CollectionId="quickscope35";data.Profiles.Add(chain);data.CollectionRoutingModes["quickscope35"]="failover";data.SelectedId=hy.Id;activeProfile=hy;connectionAttempt28=hy;SetState(new(){State="error",Error="CORE_EXITED"});routingLastCheck28=0;routingCursor28.Clear();
            int probes=0,switched=0;routingProbeFixture28=(_,_)=>{probes++;return Task.FromResult(new AgentReply{Verified=true,ElapsedMs=100});};routingConnectFixture28=p=>{switched++;data.SelectedId=p.Id;activeProfile=p;SetState(new(){State="connected"});return Task.CompletedTask;};
            data.Profiles=dns.Append(chain).Append(hy).ToList();await TickRouting28(true);checks["automatic_failover_excludes_dns_and_dns_chain"]=probes==0&&switched==0&&activeProfile==hy;
            var alternate=direct[1];data.Profiles.Add(alternate);routingLastCheck28=0;await TickRouting28(true);checks["automatic_failover_still_selects_valid_direct_candidate"]=probes==1&&switched==1&&activeProfile==alternate;
            CancelRouting28(true);SetState(new());activeProfile=connectionAttempt28=null;routingProbeFixture28=null;routingConnectFixture28=null;
            data.Profiles=dns.ToList();data.PingMeasurements.Clear();collectionRuns.Clear();foreach(var p in dns)p.CollectionId="dns-only35";data.OpenCollectionId="dns-only35";data.SelectedId=dns[0].Id;Build();await Idle18();
            checks["dns_only_card_has_disabled_quick_button"]=!groups.Single().Test.IsEnabled&&await Wait("document.querySelector('.collection .test-button')?.disabled===true");
            Task? previous=collectionTask;QuickPing29(dns.ToList());checks["programmatic_dns_only_quick_does_not_create_test"]=ReferenceEquals(previous,collectionTask)&&collectionRuns.Count==0&&data.PingMeasurements.Count==0;
            var menu=PathMenu(dns[0],MenuAction("CONNECT",()=>{}),MenuAction("EDIT",()=>{}),MenuAction("DELETE",()=>{}));checks["dns_menu_keeps_resolver_scan_and_disables_quick"]=menu.Items.OfType<MenuItem>().Any(i=>Equals(i.Tag,"FIND_DNS"))&&!menu.Items.OfType<MenuItem>().Single(i=>Equals(i.Tag,"QUICK_PING")).IsEnabled;
            phase="large-120";
            var many=Enumerable.Range(1,120).Select(i=>Importer.Single($"hy2://fixture@server.example.invalid:{22000+i}#Row{i}")).ToList();
            foreach(var p in many){p.CollectionId="large21";p.CollectionName="Large";}
            data.Profiles=many;data.SelectedId=many[0].Id;data.OpenCollectionId="large21";collectionRuns.Clear();
            data.Measurements[many[1].Id]=new(){Verified=true,ElapsedMs=233,SampledAt=DateTimeOffset.UtcNow};
            measurements[many[1].Id]=new(){Verified=true,ElapsedMs=233};
            Build();await Idle18();
            var release21=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            handshakeFixture30=async(p,plan,stop)=>{
                await release21.Task.WaitAsync(stop);int index=many.IndexOf(p);
                if(index>=8)await Task.Delay(Timeout.Infinite,stop);
                if(index==1)return new(false,0,"PING_FAILED",plan.Mechanism);
                return new(true,index==2?3500:20+index,"",plan.Mechanism);
            };
            await Click(".collection .test-button[data-state='ping']");
            bool largeReady=await Wait("document.querySelectorAll('[data-profile]').length===120&&document.querySelector('.test-button[data-state=stop]')");
            checks["large_120_render_and_start"]=largeReady;
            if(largeReady){
                await html29!.CoreWebView2.ExecuteScriptAsync("window.l21=Array.from(document.querySelectorAll('[data-profile]'));window.sc21=document.querySelector('.home-scroll');l21[70].focus();l21[70].scrollIntoView({block:'center',behavior:'instant'});window.st21=sc21.scrollTop;");
                await Task.Delay(180);
            }
            release21.TrySetResult();
            checks["large_120_nodes_order_focus_scroll"]=largeReady&&await Wait("document.querySelector('progress').value===8&&st21>0&&Math.abs(sc21.scrollTop-st21)<3&&document.activeElement===l21[70]&&Array.from(document.querySelectorAll('[data-profile]')).every((n,i)=>n===l21[i])");
            checks["large_failed_ping_preserves_https"]=largeReady&&await Wait("l21[1].querySelector('.ping .probe-number').textContent==='233 ms'&&l21[2].querySelector('.direct-ping .probe-number').textContent==='3500 ms'")&&data.Measurements[many[1].Id].ElapsedMs==233;
            checks["large_fastest_five_skip_failure_and_slow"]=TopFive21(many).SequenceEqual(new[]{many[0],many[3],many[4],many[5],many[6]});
            if(largeReady)await Click(".collection .test-button[data-state='stop']");else CancelCollectionTest();
            await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));
            checks["large_stop_responsive"]=collectionRuns["large21"].Cancelled&&!collectionRuns["large21"].Running;
            phase="https-failure-after-direct";
            var previousDirect=data.PingMeasurements[many[0].Id];
            networkFixtureMode=true;
            collectionProbeFixture=(_,_)=>Task.FromResult(new AgentReply{Verified=false,Error="PING_TIMEOUT"});
            StartCollectionTest([many[0]],1,false,false);
            await collectionTask!.WaitAsync(TimeSpan.FromSeconds(8));
            checks["failed_https_preserves_direct"]=data.Measurements.TryGetValue(many[0].Id,out var failedHttps)&&
                !failedHttps.Verified&&failedHttps.Error=="PING_TIMEOUT"&&data.PingMeasurements[many[0].Id]==previousDirect&&
                await Wait("document.querySelector('[data-profile=\\\""+many[0].Id+"\\\"] .direct-ping .probe-number')?.textContent==='20 ms'");
            networkFixtureMode=false;collectionProbeFixture=null;
            checks["no_agent_or_proxy_side_effects"]=client==null&&testing==null&&new WinInetProxy().Read()==proxyBefore&&saves>0;
        }catch(Exception e){checks["exception"]=false;File.WriteAllText(report+".error",phase+"\n"+e);}
        finally{networkFixtureMode=false;collectionProbeFixture=null;lifetime.Cancel();listener.Stop();try{await server;}catch{}durationTimer.Stop();routingTimer28.Stop();handshakeFixture30=null;storeSaveFixture28=null;routingProbeFixture28=null;routingConnectFixture28=null;CancelRouting28(true);}
        bool passed=checks.Count>0&&checks.Values.All(v=>v);File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,actualPointerClicks=pointers,loopbackTcpOnly=true,externalHttps=false,syntheticRoutingAndHandshakeAdapters=true,ownerStoreTouched=false},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
}
