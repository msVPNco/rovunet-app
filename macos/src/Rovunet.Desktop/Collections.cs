using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    MenuItem Item(string key,Action action){var item=new MenuItem{Header=L.Text(key),MinHeight=32,Tag=key};item.Click+=(_,e)=>{e.Handled=true;try{action();}catch(Exception error){Display(error);}};return item;}
    Button More(Func<ContextMenu> createMenu)
    {
        var button=IconButton("MORE","M12,3 V5 M12,11 V13 M12,19 V21",()=>{});
        void OpenMenu(){
            var menu=createMenu();
            button.ContextMenu=menu;
            menu.Closed+=(_,_)=>{if(ReferenceEquals(button.ContextMenu,menu))button.ContextMenu=null;};
            menu.Open(button);
        }
        button.Click+=(_,_)=>OpenMenu();
        button.ContextRequested+=(_,e)=>{e.Handled=true;OpenMenu();};
        return button;
    }
    ContextMenu GeneralMenu()
    {
        var menu=new ContextMenu{FlowDirection=L.Direction};
        var language=new MenuItem{Header="Language",Tag="LANGUAGE"};
        foreach(var option in L.Options){
            var item=Item(option.Code,()=>{Commit(d=>d.Language=option.Code);GoHome();});
            item.Header=option.Name;
            item.IsChecked=data.Language==option.Code;
            language.Items.Add(item);
        }
        menu.Items.Add(language);
        foreach(var (key,action) in new (string,Action)[]{
            ("SETTINGS",ShowSettings),("CONNECTION_DETAILS",ShowConnectionDetails),
            ("MANAGE_COLLECTIONS",ShowManagement),("BACKUP_EXPORT",ShowBackup),
            ("DIAGNOSTICS",ShowDiagnostics),("EXIT",()=>_=Exit())})
            menu.Items.Add(Item(key,action));
        return menu;
    }
    void ToggleCollection(string key){
        Commit(d=>CollectionViewState.Toggle(d,key));
        if(!data.Expanded.GetValueOrDefault(key))
            foreach(var group in visibleRows.Keys.Where(k=>k.Source==key).ToArray())visibleRows.Remove(group);
        BuildCards();
    }
    MenuItem SharingItem(string key,IReadOnlyList<Profile> profiles,Action action){var item=Item(key,action);if(!ProfileSharing.Allowed(profiles)){item.IsEnabled=false;item.Header=L.Text(key)+" · "+L.Text("MAC_SHARING_LOCKED");ToolTip.SetTip(item,L.Text("SHARING_DISABLED"));}return item;}
    void Heading(ContextMenu menu,string key){if(menu.Items.Count>0)menu.Items.Add(new Separator());menu.Items.Add(new MenuItem{Header=L.Text(key),IsEnabled=false});}
    string ProfileConnectionAction(Profile profile)
    {
        if(state.State=="connected"&&activeId==profile.Id)return "DISCONNECT";
        if(state.State is "connecting" or "engine-started"&&connectingId==profile.Id)return "CANCEL";
        return "CONNECT";
    }
    MenuItem ConnectionItem(ContextMenu menu,Func<Profile> target,Func<Profile,Task>? connect=null)
    {
        var item=Item("CONNECT",()=>_=Guard(async()=>{
            var profile=target();
            if(ProfileConnectionAction(profile) is "DISCONNECT" or "CANCEL")await Disconnect();
            else await (connect?.Invoke(profile)??ConnectProfile(profile));
        }));
        void Refresh()
        {
            string key=ProfileConnectionAction(target());
            item.Header=L.Text(key);
            item.Tag=key;
            item.IsEnabled=!busy||key is "DISCONNECT" or "CANCEL";
        }
        menu.Opened+=(_,_)=>Refresh();
        Refresh();
        return item;
    }
    ContextMenu PathMenu(Profile p)
    {
        var menu=new ContextMenu{FlowDirection=L.Direction};Heading(menu,"MENU_CONNECTION");menu.Items.Add(ConnectionItem(menu,()=>p));menu.Items.Add(AutomaticMenu(menu,()=>p));menu.Items.Add(Item("LAST_TEST",()=>ShowMeasurement(p)));menu.Items.Add(Item("MAC_QUICK_PING",()=>_=TestCollection([p],tcp:true)));menu.Items.Add(Item("MAC_PRECISE_HTTPS",()=>_=TestCollection([p])));if(collectionStop!=null)menu.Items.Add(Item("STOP_TEST",StopCollectionTest));if(ProfileEditing.IsDns(p))menu.Items.Add(Item("FIND_DNS",()=>ShowScanner(p)));if(MacTlsPolicy.IsTls(p.Raw)&&!MacTlsPolicy.Supports(p.Raw))menu.Items.Add(Item("MAC_TLS_ENGINE_PIN_UNSUPPORTED",()=>{message=L.Text("MAC_TLS_ENGINE_PIN_HINT");UpdateStatus();}));if(MacTlsPolicy.Supports(p.Raw)){var tls=Item(MacTlsPolicy.Approved(data,p)?"MAC_TLS_REMOVE_EXCEPTION":"MAC_TLS_ADD_EXCEPTION",()=>_=ToggleTlsException(p));tls.IsEnabled=!busy&&collectionStop==null&&state.State!="connected";menu.Items.Add(tls);}Heading(menu,"MENU_MANAGE");menu.Items.Add(Item("EDIT",()=>ShowEditor(p)));menu.Items.Add(Item("PIN_TOP",()=>{Commit(d=>{if(!d.Pinned.Add(p.Id))d.Pinned.Remove(p.Id);});BuildCards();}));if(TransportPlan.UsesSlip(p.Raw)){menu.Items.Add(Item("MAC_SLIP_REVIEW",()=>_=ReviewSlipIdentity(p)));menu.Items.Add(Item("SLIP_INTERVAL",()=>ShowDnsEditor(p)));}menu.Items.Add(Item("MOVE_COLLECTION",()=>ShowMove([p])));Heading(menu,"SECTION_TRANSFER");menu.Items.Add(SharingItem("EXPORT_PROFILE",new[]{p},()=>_=ExportProfiles([p])));menu.Items.Add(SharingItem("SHARE_QR",new[]{p},()=>ShareQr([p])));menu.Items.Add(new Separator());menu.Items.Add(Item("DELETE",()=>_=DeleteProfiles([p])));foreach(var item in menu.Items.OfType<MenuItem>()){if(item.Tag is "MAC_QUICK_PING" or "MAC_PRECISE_HTTPS" or "EDIT" or "MOVE_COLLECTION" or "DELETE")item.IsEnabled=collectionStop==null&&!busy;if(item.Tag is "STOP_TEST")item.IsEnabled=collectionStop!=null&&!collectionStop.IsCancellationRequested;}return menu;
    }
    ContextMenu CollectionMenu(List<Profile> group)=>FilteredCollectionMenu(CollectionProbeMembers(CollectionViewState.Key(group[0]),group),group);
    ContextMenu FilteredCollectionMenu(List<Profile> group,List<Profile> allMembers)
    {
        var representative=allMembers[0];string key=CollectionViewState.Key(representative);
        bool testing=collectionStop!=null&&collectionTestKey==key;
        var menu=new ContextMenu{FlowDirection=L.Direction};
        // Active connections remain disconnectable even if they no longer match a filter.
        var active=allMembers.FirstOrDefault(p=>p.Id==activeId||p.Id==connectingId);
        if(group.Count>0||active!=null)menu.Items.Add(ConnectionItem(menu,()=>active??group.FirstOrDefault(p=>p.Id==data.SelectedId)??group[0],ConnectCollection));
        if(group.Count>0)menu.Items.Add(AutomaticMenu(menu,()=>group[0]));
        var test=Item(testing?collectionStop!.IsCancellationRequested?"CANCELLING":"STOP_TEST":"MAC_QUICK_PING",()=>{if(testing)StopCollectionTest();else _=TestCollection(group,tcp:true,phased:true);});test.IsEnabled=group.Count>0&&collectionStop==null&&!busy||testing&&!collectionStop!.IsCancellationRequested;menu.Items.Add(test);var precise=Item("MAC_PRECISE_HTTPS",()=>_=TestCollection(group,phased:true));precise.IsEnabled=group.Count>0&&collectionStop==null&&!busy;menu.Items.Add(precise);
        var sort=new MenuItem{Header=L.Text("SORT_RESULTS")};sort.Items.Add(Item("SORT_LATENCY",()=>Sort(group,false)));sort.Items.Add(Item("SORT_RELIABILITY",()=>Sort(group,true)));sort.Items.Add(Item("CLEAR_TESTS",()=>{Commit(d=>{foreach(var p in group){d.Measurements.Remove(p.Id);d.QuickMeasurements.Remove(p.Id);}});BuildCards();}));sort.IsEnabled=group.Count>0;menu.Items.Add(sort);
        var shortlist=FastestMembers(group);
        var verify=Item("LAB_TOP",()=>_=TestCollection(shortlist));
        verify.IsEnabled=shortlist.Count>0&&collectionStop==null&&!busy;
        menu.Items.Add(verify);
        CountryMenu(menu,key,allMembers);
        var managed=allMembers;
        menu.Items.Add(new Separator());if(representative.SourceId.Length>0){var update=Item(SubscriptionUpdateKey(representative.SourceId),()=>_=UpdateSubscription(representative.SourceId));update.IsEnabled=CanUpdateSubscription;menu.Items.Add(update);}menu.Items.Add(Item("RENAME",()=>ShowRename(managed)));menu.Items.Add(Item("MOVE_COLLECTION",()=>ShowMove(managed)));menu.Items.Add(new Separator());menu.Items.Add(SharingItem("EXPORT_COLLECTION",managed,()=>_=ExportProfiles(managed)));menu.Items.Add(SharingItem("SHARE_QR",managed,()=>ShareQr(managed)));menu.Items.Add(new Separator());menu.Items.Add(Item("DELETE_COLLECTION",()=>_=DeleteProfiles(managed)));foreach(var item in menu.Items.OfType<MenuItem>().Where(i=>i.Tag is "RENAME" or "MOVE_COLLECTION" or "DELETE_COLLECTION"))item.IsEnabled=collectionStop==null&&!busy;return menu;
    }
    void StopCollectionTest(){collectionStop?.Cancel();if(testActions.TryGetValue(collectionTestKey,out var stop))stop.IsEnabled=false;UpdateStatus();}
    async Task<Measurement> QuickPathTest(Profile profile,CancellationToken token,Action<System.Net.IPAddress> connected)
    {
        if(QuickPing.Target(profile)?.Tcp!=false)return await QuickPing.Run(profile,token,connected);
        bool dns=ProfileEditing.IsDns(profile);
        if(!dns){try{_=UdpHandshake.Settings(profile);return await QuickPing.Run(profile,token);}catch(OperationCanceledException){throw;}catch{ /* Use the original full core dialect; do not discard masks or TLS options. */ }}
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        var clock=new System.Diagnostics.Stopwatch();
        try{
            await EnsureSlipIdentity(profile,token);
            deadline.CancelAfter(UdpHandshake.Budget);clock.Start();
            await using var agent=new AgentClient();
            var ready=await agent.Send(new(){Action="connect",Profile=profile,SystemProxy=false,SystemTun=false,HostKey=data.SshKeys.GetValueOrDefault(SshHostKey.Scope(profile),""),SlipCertificate=StoredSlipCertificate(profile),TlsCertificatePin=MacTlsPolicy.ApprovedPin(data,profile)},deadline.Token);
            if(ready.TunActive)throw new SafeError("MAC_TUN_INVALID_REQUEST");
            bool pass=ready.State=="connected"&&(dns?ready.TunnelEstablished:await ProxyProtocolReply.Verify(ready.HttpPort,deadline.Token));
            if(ready.State=="trust")return new(false,0,DateTimeOffset.UtcNow,"ping-unavailable",0,0);
            return new(false,pass&&dns?ready.HandshakeMs:clock.ElapsedMilliseconds,DateTimeOffset.UtcNow,pass?dns?"udp-handshake":"udp-protocol-reply":"udp-handshake-failed",pass?1:0,1);
        }catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
        catch(OperationCanceledException){return new(false,clock.ElapsedMilliseconds,DateTimeOffset.UtcNow,"udp-handshake-timeout",0,1);}
        catch(SafeError e)when(e.Code.StartsWith("MAC_SLIP_",StringComparison.Ordinal)||e.Code=="CANCELLED"){
            SafeDiagnostics.Record("slip-preflight",e.Code);message=L.Text(e.Code);messageTone="Red";UpdateStatus();
            return new(false,clock.ElapsedMilliseconds,DateTimeOffset.UtcNow,"ping-unavailable",0,0);
        }
        catch{return new(false,clock.ElapsedMilliseconds,DateTimeOffset.UtcNow,"udp-handshake-failed",0,1);}
    }
    async Task TestCollection(List<Profile> profiles,int attempts=1,bool tcp=false,bool phased=false)
    {
        await Guard(async()=>{
            profiles=profiles.Where(p=>!DonationClosed(p)&&data.Profiles.Any(row=>row.Id==p.Id&&row.Raw==p.Raw&&row.SourceId==p.SourceId)).ToList();
            if(collectionStop!=null||busy||profiles.Count==0)return;liveSample?.Cancel();collectionStop=new();var cancellation=collectionStop.Token;
            collectionTestKey=profiles[0].SourceId.Length>0?"sub:"+profiles[0].SourceId:profiles[0].CollectionId;
            long epoch=networkEpoch,revision=connectionRevision;
            testingProfiles.Clear();int totalCompleted=0;
            var completedIds=new HashSet<string>();
            var snapshot=profiles.ToDictionary(p=>p.Id,p=>p.Raw);
            Commit(d=>d.LastTestKinds[collectionTestKey]=tcp?"ping":"https");
            void Phase(bool dns,int count){collectionTestPhase=tcp?"MAC_PING_PHASE":dns?"MAC_HTTPS_DNS_PHASE":"MAC_HTTPS_PHASE";collectionTestCompleted=0;collectionTestTotal=count;message=L.Text(collectionTestPhase);StartPhase();UpdateStatus();}
            async Task<bool> TestPath(Profile p,CancellationToken token){
                if(DonationClosed(p))return false;
                testingProfiles.Add(p.Id);if(refreshMetrics.TryGetValue(p.Id,out var redraw))redraw();long elapsed=0;int passes=0,completed=0;string error="",stage=tcp?"tcp":"https";
                System.Net.IPAddress? tcpPeer=null;
                for(int i=0;i<attempts;i++){
                    token.ThrowIfCancellationRequested();
                    using var attemptDeadline=CancellationTokenSource.CreateLinkedTokenSource(token);attemptDeadline.CancelAfter(tcp?QuickPing.Budget:CollectionTestPolicy.AttemptBudget(p));
                    var attemptToken=attemptDeadline.Token;
                    if(collectionProbe!=null){try{var result=await collectionProbe(p,tcp,attemptToken);completed++;passes+=result.Passes;elapsed=result.ElapsedMs;if(tcp&&QuickPing.IsQuickStage(result.Stage))stage=result.Stage;}catch(OperationCanceledException)when(!token.IsCancellationRequested){completed++;error="PROBE_TIMEOUT";}continue;}
                    if(tcp){
                        var ping=await QuickPathTest(p,token,ip=>tcpPeer=ip);passes+=ping.Passes;completed+=ping.Attempts;elapsed=ping.ElapsedMs;stage=ping.Stage;
                        continue;
                    }
                    await using var test=new AgentClient();
                    try{
                        await EnsureSlipIdentity(p,attemptToken);
                        var started=await test.Send(new(){Action="connect",Profile=p,SystemProxy=false,SystemTun=false,TlsCertificatePin=MacTlsPolicy.ApprovedPin(data,p),HostKey=data.SshKeys.GetValueOrDefault(SshHostKey.Scope(p),""),SlipCertificate=StoredSlipCertificate(p)},attemptToken);
                        if(started.State=="connected"){var result=await test.Send(new(){Action="probe",ProbeUrl=data.ProbeUrl,ProbeFallbacks=data.ProbeFallbacks},attemptToken);if(result.Verified){passes++;elapsed=result.ElapsedMs;}else error=result.Error;}else error=started.Error;
                    }catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}catch(OperationCanceledException){error="PROBE_TIMEOUT";}catch(SafeError e){error=e.Code;}
                    completed++;
                }
                token.ThrowIfCancellationRequested();
                testingProfiles.Remove(p.Id);
                if(epoch!=networkEpoch||revision!=connectionRevision||!data.Profiles.Any(row=>row.Id==p.Id&&row.Raw==snapshot[p.Id]&&row.SourceId==p.SourceId))
                    return false;
                if(tcpPeer!=null&&passes>0)RememberCountryPeer(p,tcpPeer);
                var m=new Measurement(!tcp&&passes>0,elapsed,DateTimeOffset.UtcNow,stage,passes,completed);
                (tcp?data.QuickMeasurements:data.Measurements)[p.Id]=m;
                completedIds.Add(p.Id);MarkSample(p.Id,m);collectionTestCompleted++;totalCompleted++;
                if(refreshMetrics.TryGetValue(p.Id,out var redrawCurrent))redrawCurrent();
                RefreshProgress();
                if(collectionTestCompleted%8==0&&resultSummaries.TryGetValue(collectionTestKey,out var summary))
                    summary.Text=ResultSummary(profiles);
                // Let input, layout and the Stop action run even when many sockets
                // finish together. All mutation above stays on the UI context.
                if(collectionTestCompleted%16==0)
                    await Dispatcher.UIThread.InvokeAsync(()=>{},DispatcherPriority.Background);
                return passes>0;
            }
            try{
                int passes=await CollectionTestPolicy.Run(profiles,phased,TestPath,async token=>{
                    message=L.Text(tcp?"MAC_PING_DNS_OFFER":"MAC_GROUP_DNS_OFFER");messageTone="Muted";BuildCards();UpdateStatus();
                    return await Confirm(message,token);
                },Phase,cancellation,tcp?profile=>QuickPing.Target(profile) is { Tcp:true }&&!ProfileEditing.IsDns(profile):null);
                if(profiles.Count>1 && !cancellation.IsCancellationRequested && (tcp || !profiles.Any(p=>data.QuickMeasurements.TryGetValue(p.Id,out var quick) && quick.Passes>0 && DateTimeOffset.UtcNow-quick.SampledAt<TimeSpan.FromMinutes(5)))){
                    var ranked=profiles.OrderBy(p=>completedIds.Contains(p.Id)&&(tcp?data.QuickMeasurements:data.Measurements).TryGetValue(p.Id,out var m)&&m.Passes>0?m.ElapsedMs:long.MaxValue).ToArray();
                    var current=data.Profiles.ToDictionary(p=>p.Id);
                    var sorted=ranked.Where(p=>current.ContainsKey(p.Id)).Select(p=>current[p.Id]).ToArray();
                    var ids=sorted.Select(p=>p.Id).ToHashSet();
                    int index=0;
                    data.Profiles=data.Profiles.Select(p=>ids.Contains(p.Id)?sorted[index++]:p).ToList();
                }
                message=string.Format(L.Text(tcp?"MAC_PING_FINISHED":"MAC_HTTPS_FINISHED"),passes,totalCompleted);messageTone=passes>0?"Green":"Red";
            }finally{
                string group=collectionTestKey;
                bool focused=testActions.TryGetValue(group,out var trigger)&&trigger.IsKeyboardFocusWithin;
                var offset=homeScroll.Offset;
                testingProfiles.Clear();collectionStop.Dispose();collectionStop=null;collectionTestKey="";
                if(!exiting){
                    BuildCards();UpdateStatus();
                    if(focused&&testActions.TryGetValue(group,out var restored))restored.Focus();
                    homeScroll.Offset=offset;
                    if(totalCompleted>0&&epoch==networkEpoch)store?.Save(data);
                }
            }
        });
    }
    void ShowMeasurement(Profile p){
        var body=Page();bool any=false;
        foreach(var pair in new[]{(Quick:true,Map:data.QuickMeasurements),(Quick:false,Map:data.Measurements)}){
            if(!pair.Map.TryGetValue(p.Id,out var m))continue;any=true;
            bool pass=m.Verified||m.Passes>0;
            body.Children.Add(Label(L.Text(pair.Quick?"MAC_QUICK_PING":"MAC_PRECISE_HTTPS"),16));
            body.Children.Add(Label(MeasurementText(m),18,pass&&Fresh(p.Id,m)?"Green":"StaleMetric",true));
            if(!pass&&lastGood.TryGetValue((p.Id,pair.Quick),out var prior))
                body.Children.Add(Label(L.Text("LAB_OLD")+" · "+MeasurementText(prior)+" · "+prior.SampledAt.ToLocalTime().ToString("g"),13,"StaleMetric"));
            body.Children.Add(Label(m.SampledAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),13,"Muted",true));
            body.Children.Add(Label(L.Text(pair.Quick?"MAC_PING_ONLY_HINT":m.Verified?"HTTPS_VERIFIED":"FAILED"),13,"Muted"));
        }
        if(latency.TryGetValue(p.Id,out var history)){
            body.Children.Add(Label(string.Format(L.Text("LAB_SAMPLES"),history.Valid,history.Samples.Count,history.Loss,history.Jitter?.ToString("0.#")??"—",history.Spikes),14));
            body.Children.Add(Label(string.Join(" · ",history.Samples.Select(ms=>ms?.ToString()??"×"))+" ms",12,"Muted",true));
            body.Children.Add(Label(L.Text("LAB_METHOD"),12,"Muted"));
        }
        if(!any)body.Children.Add(Label(L.Text("MAC_UNKNOWN"),16));Navigate("LAST_TEST",body);
    }
    void ShowPathSelection(List<Profile> group){var body=Page();foreach(var p in group){var b=ActionButton("SELECT",()=>{Commit(d=>{d.SelectedId=p.Id;d.PreferredPaths[AutomaticPathPolicy.Collection(p)]=p.Id;});GoHome();});b.Content=p.Name;body.Children.Add(b);}Navigate("PATH_SELECTION",body);}
    void Sort(List<Profile> group,bool reliability)
    {
        var measurements=GroupMeasurements(group);bool quick=group.Count>0&&data.LastTestKinds.GetValueOrDefault(AutomaticPathPolicy.Collection(group[0]))=="ping";
        var ids=group.Select(p=>p.Id).ToHashSet();bool Fresh(Measurement m)=>Recent(m);
        var order=reliability?group.OrderByDescending(p=>measurements.TryGetValue(p.Id,out var m)&&Fresh(m)&&m.Attempts>0?(double)m.Passes/m.Attempts:-1).ToArray():group.OrderBy(p=>measurements.TryGetValue(p.Id,out var m)&&Fresh(m)&&(quick?m.Passes>0:m.Verified)?m.ElapsedMs:long.MaxValue).ToArray();
        Commit(d=>{int i=0;d.Profiles=d.Profiles.Select(p=>ids.Contains(p.Id)?order[i++]:p).ToList();});BuildCards();
    }
    async Task DeleteProfiles(List<Profile> group)
    {
        await Guard(async()=>{RequireIdle();if(!await Confirm(L.Text("DELETE_CONFIRM")))return;collectionStop?.Cancel();var ids=group.Select(p=>p.Id).ToHashSet();Commit(d=>{d.Profiles.RemoveAll(p=>ids.Contains(p.Id));foreach(string id in ids){d.Measurements.Remove(id);d.QuickMeasurements.Remove(id);d.DonationPaths.Remove(id);d.OverrideSources.Remove(id);d.OverrideNames.Remove(id);d.Pinned.Remove(id);d.SlipCertificates.Remove(id);}if(ids.Contains(d.SelectedId))d.SelectedId="";d.Subscriptions.RemoveAll(s=>group.Any(p=>p.SourceId==s.Id)&&!d.Profiles.Any(p=>p.SourceId==s.Id));
            foreach(string retired in d.RetiredEdits.Where(e=>group.Any(p=>p.SourceId==e.Value.Row.SourceId)&&!e.Value.Referenced).Select(e=>e.Key).ToList())d.RetiredEdits.Remove(retired);
            d.SkipRefreshOnOpen.RemoveWhere(id=>!d.Subscriptions.Any(s=>s.Id==id));
            d.ScheduledSources.RemoveWhere(id=>!d.Subscriptions.Any(s=>s.Id==id));});BuildCards();});
    }
    void ShowRename(List<Profile> group)
    {
        var panel=Page();var name=Field(panel,"COLLECTION_NAME",group[0].CollectionName);panel.Children.Add(ActionButton("SAVE",()=>{RequireIdle();string text=(name.Text??"").Trim();if(text.Length is <1 or >120||text.Any(char.IsControl))throw new SafeError("CORE_NAME_INVALID");var ids=group.Select(p=>p.Id).ToHashSet();Commit(d=>{foreach(var p in d.Profiles.Where(p=>ids.Contains(p.Id)))p.CollectionName=text;foreach(var s in d.Subscriptions.Where(s=>s.Id==group[0].SourceId))s.Name=text;});Back();},true));Navigate("RENAME",panel);
    }
    void ShowMove(List<Profile> group)
    {
        if(group.Any(p=>p.SourceId.Length>0))throw new SafeError("LOCAL_OVERRIDE_HINT");var panel=Page();var choices=data.Profiles.Where(p=>p.SourceId.Length==0).GroupBy(p=>p.CollectionId).Select(g=>g.First()).ToList();var combo=Choice(panel,"COLLECTION",choices.Select(p=>p.CollectionName.Length>0?p.CollectionName:p.Name).ToArray(),"");var name=Field(panel,"NEW_COLLECTION");panel.Children.Add(ActionButton("SAVE",()=>{RequireIdle();var target=combo.SelectedIndex>=0?choices[combo.SelectedIndex]:null;string title=(name.Text??"").Trim();if(title.Length==0&&target==null)throw new SafeError("CORE_NAME_INVALID");string id=title.Length>0?"manual:"+Guid.NewGuid().ToString("N"):target!.CollectionId;title=title.Length>0?title:target!.CollectionName;var ids=group.Select(p=>p.Id).ToHashSet();Commit(d=>{foreach(var p in d.Profiles.Where(p=>ids.Contains(p.Id))){p.CollectionId=id;p.CollectionName=title;}});Back();},true));Navigate("MOVE_COLLECTION",panel);
    }
    void ShowManagement()
    {
        var panel=Page();var groups=data.Profiles.GroupBy(p=>CollectionViewState.Key(p)).Select(g=>g.ToList()).ToList();var choose=Choice(panel,"COLLECTION",groups.Select(g=>g[0].CollectionName.Length>0?g[0].CollectionName:g[0].Name).ToArray(),"");List<Profile> Members()
        {
            if(choose.SelectedIndex<0 || choose.SelectedIndex>=groups.Count)return [];
            string key=CollectionViewState.Key(groups[choose.SelectedIndex][0]);
            return CollectionProbeMembers(key,data.Profiles.Where(p=>CollectionViewState.Key(p)==key));
        }
        var tests=new WrapPanel();
        tests.Children.Add(ActionButton("MAC_QUICK_PING",()=>_=TestCollection(Members(),tcp:true,phased:true)));
        tests.Children.Add(ActionButton("MAC_PRECISE_HTTPS",()=>_=TestCollection(Members(),phased:true)));
        panel.Children.Add(Card(tests));
        var results=new WrapPanel();
        results.Children.Add(ActionButton("SORT_LATENCY",()=>Sort(Members(),false)));
        results.Children.Add(ActionButton("SORT_RELIABILITY",()=>Sort(Members(),true)));
        results.Children.Add(ActionButton("CLEAR_TESTS",()=>{
            var ids=Members().Select(p=>p.Id).ToArray();
            Commit(d=>{foreach(var id in ids){d.Measurements.Remove(id);d.QuickMeasurements.Remove(id);}});
        }));
        panel.Children.Add(new Expander{Header=L.Text("SORT_RESULTS"),Content=results});
        var tools=new WrapPanel();
        tools.Children.Add(ActionButton("REGROUP",()=>_=Regroup()));
        tools.Children.Add(ActionButton("UNDO_GROUP",UndoGroups));
        tools.Children.Add(ActionButton("DUPLICATES",()=>_=RemoveDuplicates()));
        panel.Children.Add(new Expander{Header=L.Text("MENU_MANAGE"),Content=tools});
        foreach(var sub in data.Subscriptions){
            var body=new StackPanel{Spacing=5};body.Children.Add(Label(sub.Name,15));
            var opening=new CheckBox{Name="RefreshOnOpen",Content=L.Text("MAC_REFRESH_OPEN"),IsChecked=!data.SkipRefreshOnOpen.Contains(sub.Id)};
            opening.IsCheckedChanged+=(_,_)=>{
                bool enable=opening.IsChecked==true;
                Commit(next=>{if(enable)next.SkipRefreshOnOpen.Remove(sub.Id);else next.SkipRefreshOnOpen.Add(sub.Id);});
                if(!enable)pendingOpenRefresh.Remove(sub.Id);
            };
            body.Children.Add(opening);
            var scheduled=new CheckBox{Content=L.Text("LAB_AUTO"),IsChecked=data.ScheduledSources.Contains(sub.Id)};
            scheduled.IsCheckedChanged+=(_,_)=>Commit(next=>{if(scheduled.IsChecked==true)next.ScheduledSources.Add(sub.Id);else next.ScheduledSources.Remove(sub.Id);});
            body.Children.Add(scheduled);body.Children.Add(SubscriptionUpdateButton(sub.Id));
            var editButton=ActionButton("EDIT",()=>SubscriptionEditor(sub.Url,sub.Name,sub.Id));
            editButton.Name="EditSubscription";
            var remove=ActionButton("DELETE_COLLECTION",()=>_=Guard(()=>DeleteSource(sub.Id)));
            remove.Name="DeleteSubscription";
            body.Children.Add(editButton);
            body.Children.Add(remove);
            if(data.Refreshes.TryGetValue(sub.Id,out var r))
                body.Children.Add(Label(string.Format(L.Text("LAB_AGG"),r.Added,r.Changed,r.Removed)+" · "+r.At.ToLocalTime().ToString("g"),12,"Muted"));
            if(sub.StatusBody.Length>0)body.Children.Add(Label(PanelUsageText(sub),12,"Muted"));
            var archived=data.RetiredEdits.Values.Where(e=>e.Row.SourceId==sub.Id).ToList();
            if(archived.Count>0){
                var entries=new StackPanel{Spacing=5};
                foreach(var edit in archived){
                    var flags=new[]{edit.Pinned?"PIN_TOP":null,edit.Original!=null?"LOCAL_EDIT":null,edit.Referenced?"CHAIN_TITLE":null}
                        .OfType<string>().Select(L.Text);
                    entries.Children.Add(Label(string.Join(" · ",new[]{PathTitle(edit.Row),edit.Row.Protocol}.Concat(flags)),13,"Muted"));
                }
                body.Children.Add(new Expander{Name="RetiredReview",Header=L.Text("LAB_MISSING")+" · "+archived.Count,Content=entries});
            }
            panel.Children.Add(Card(body));
        }
        Navigate("MANAGE_COLLECTIONS",panel);
    }
    async Task Regroup(){await Guard(async()=>{RequireIdle();var groups=CollectionActions.SuggestedGroups(data.Profiles).ToArray();if(groups.Length==0)return;if(!await Confirm(L.Text("REGROUP_HINT")))return;Commit(d=>{d.GroupUndo.Clear();foreach(var group in groups){string id="manual:"+Guid.NewGuid().ToString("N");foreach(var p in d.Profiles.Where(p=>group.Any(x=>x.Id==p.Id))){d.GroupUndo[p.Id]=new(p.CollectionId,p.CollectionName,id);p.CollectionId=id;p.CollectionName=group[0].Name;}}});GoHome();});}
    void UndoGroups(){RequireIdle();Commit(d=>{foreach(var p in d.Profiles)if(d.GroupUndo.TryGetValue(p.Id,out var old)&&p.CollectionId==old.NewGroup){p.CollectionId=old.Id;p.CollectionName=old.Name;}d.GroupUndo.Clear();});GoHome();}
    async Task RemoveDuplicates(){var duplicates=data.Profiles.Where(p=>p.SourceId.Length==0).GroupBy(p=>(p.CollectionId,Key:CollectionActions.DuplicateKey(p))).SelectMany(g=>g.OrderByDescending(p=>p.Id==data.SelectedId||data.OverrideSources.ContainsKey(p.Id)).Skip(1)).Where(p=>p.Id!=data.SelectedId&&!data.OverrideSources.ContainsKey(p.Id)).ToList();if(duplicates.Count>0)await DeleteProfiles(duplicates);}
}
