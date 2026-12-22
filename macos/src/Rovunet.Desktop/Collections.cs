using Avalonia;
using Avalonia.Controls;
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
    void ToggleCollection(string key){Commit(d=>CollectionViewState.Toggle(d,key));BuildCards();}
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
        CountryMenu(menu,key,allMembers);
        var managed=allMembers;
        menu.Items.Add(new Separator());if(representative.SourceId.Length>0){var update=Item(SubscriptionUpdateKey(representative.SourceId),()=>_=UpdateSubscription(representative.SourceId));update.IsEnabled=CanUpdateSubscription;menu.Items.Add(update);}menu.Items.Add(Item("RENAME",()=>ShowRename(managed)));menu.Items.Add(Item("MOVE_COLLECTION",()=>ShowMove(managed)));menu.Items.Add(new Separator());menu.Items.Add(SharingItem("EXPORT_COLLECTION",managed,()=>_=ExportProfiles(managed)));menu.Items.Add(SharingItem("SHARE_QR",managed,()=>ShareQr(managed)));menu.Items.Add(new Separator());menu.Items.Add(Item("DELETE_COLLECTION",()=>_=DeleteProfiles(managed)));foreach(var item in menu.Items.OfType<MenuItem>().Where(i=>i.Tag is "RENAME" or "MOVE_COLLECTION" or "DELETE_COLLECTION"))item.IsEnabled=collectionStop==null&&!busy;return menu;
    }
    void StopCollectionTest(){collectionStop?.Cancel();BuildCards();UpdateStatus();}
    async Task<Measurement> QuickPathTest(Profile profile,CancellationToken token)
    {
        if(QuickPing.Target(profile)?.Tcp!=false)return await QuickPing.Run(profile,token);
        bool dns=ProfileEditing.IsDns(profile);
        if(!dns){try{_=UdpHandshake.Settings(profile);return await QuickPing.Run(profile,token);}catch{ /* Use the original full core dialect; do not discard masks or TLS options. */ }}
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        var clock=new System.Diagnostics.Stopwatch();
        try{
            await EnsureSlipIdentity(profile,token);
            deadline.CancelAfter(UdpHandshake.Budget);clock.Start();
            using var agent=new AgentClient();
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
            if(collectionStop!=null||busy||profiles.Count==0)return;liveSample?.Cancel();collectionStop=new();var cancellation=collectionStop.Token;
            collectionTestKey=profiles[0].SourceId.Length>0?"sub:"+profiles[0].SourceId:profiles[0].CollectionId;
            freshMeasurements.Clear();testingProfiles.Clear();int totalCompleted=0;
            Commit(d=>d.LastTestKinds[collectionTestKey]=tcp?"ping":"https");
            void Phase(bool dns,int count){collectionTestPhase=tcp?"MAC_PING_PHASE":dns?"MAC_HTTPS_DNS_PHASE":"MAC_HTTPS_PHASE";collectionTestCompleted=0;collectionTestTotal=count;message=L.Text(collectionTestPhase);BuildCards();UpdateStatus();}
            async Task<bool> TestPath(Profile p,CancellationToken token){
                testingProfiles.Add(p.Id);BuildCards();long elapsed=0;int passes=0,completed=0;string error="",stage=tcp?"tcp":"https";
                for(int i=0;i<attempts;i++){
                    token.ThrowIfCancellationRequested();
                    using var attemptDeadline=CancellationTokenSource.CreateLinkedTokenSource(token);attemptDeadline.CancelAfter(tcp?QuickPing.Budget:CollectionTestPolicy.AttemptBudget(p));
                    var attemptToken=attemptDeadline.Token;
                    if(collectionProbe!=null){try{var result=await collectionProbe(p,tcp,attemptToken);completed++;passes+=result.Passes;elapsed=result.ElapsedMs;if(tcp&&QuickPing.IsQuickStage(result.Stage))stage=result.Stage;}catch(OperationCanceledException)when(!token.IsCancellationRequested){completed++;error="PROBE_TIMEOUT";}continue;}
                    if(tcp){
                        var ping=await QuickPathTest(p,token);passes+=ping.Passes;completed+=ping.Attempts;elapsed=ping.ElapsedMs;stage=ping.Stage;
                        continue;
                    }
                    using var test=new AgentClient();
                    try{
                        await EnsureSlipIdentity(p,attemptToken);
                        var started=await test.Send(new(){Action="connect",Profile=p,TlsCertificatePin=MacTlsPolicy.ApprovedPin(data,p),HostKey=data.SshKeys.GetValueOrDefault(SshHostKey.Scope(p),""),SlipCertificate=StoredSlipCertificate(p)},attemptToken);
                        if(started.State=="connected"){var result=await test.Send(new(){Action="probe",ProbeUrl=data.ProbeUrl,ProbeFallbacks=data.ProbeFallbacks},attemptToken);if(result.Verified){passes++;elapsed=result.ElapsedMs;}else error=result.Error;}else error=started.Error;
                    }catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}catch(OperationCanceledException){error="PROBE_TIMEOUT";}catch(SafeError e){error=e.Code;}
                    completed++;
                }
                token.ThrowIfCancellationRequested();Commit(d=>(tcp?d.QuickMeasurements:d.Measurements)[p.Id]=new(!tcp&&passes>0,elapsed,DateTimeOffset.UtcNow,stage,passes,completed));
                testingProfiles.Remove(p.Id);freshMeasurements.Add(p.Id);collectionTestCompleted++;totalCompleted++;
                message=p.Name+" · "+passes+" / "+completed+(error.Length>0?" · "+L.Text(error):"");messageTone=passes>0?"Green":"Red";BuildCards();UpdateStatus();return passes>0;
            }
            try{
                int passes=await CollectionTestPolicy.Run(profiles,phased,TestPath,async token=>{
                    message=L.Text(tcp?"MAC_PING_DNS_OFFER":"MAC_GROUP_DNS_OFFER");messageTone="Muted";BuildCards();UpdateStatus();
                    return await Confirm(message,token);
                },Phase,cancellation,tcp?profile=>QuickPing.Target(profile) is { Tcp:true }&&!ProfileEditing.IsDns(profile):null);
                if(profiles.Count>1 && !cancellation.IsCancellationRequested && (tcp || !profiles.Any(p=>data.QuickMeasurements.TryGetValue(p.Id,out var quick) && quick.Passes>0 && DateTimeOffset.UtcNow-quick.SampledAt<TimeSpan.FromMinutes(5)))){
                    var ranked=profiles.OrderBy(p=>freshMeasurements.Contains(p.Id)&&(tcp?data.QuickMeasurements:data.Measurements).TryGetValue(p.Id,out var m)&&m.Passes>0?m.ElapsedMs:long.MaxValue).ToArray();
                    var ids=ranked.Select(p=>p.Id).ToHashSet();
                    Commit(d=>{int i=0;d.Profiles=d.Profiles.Select(p=>ids.Contains(p.Id)?ranked[i++]:p).ToList();});
                }
                message=string.Format(L.Text(tcp?"MAC_PING_FINISHED":"MAC_HTTPS_FINISHED"),passes,totalCompleted);messageTone=passes>0?"Green":"Red";
            }finally{testingProfiles.Clear();collectionStop.Dispose();collectionStop=null;collectionTestKey="";BuildCards();UpdateStatus();}
        });
    }
    void ShowMeasurement(Profile p){
        var body=Page();bool any=false;
        foreach(var pair in new[]{(Quick:true,Map:data.QuickMeasurements),(Quick:false,Map:data.Measurements)}){
            if(!pair.Map.TryGetValue(p.Id,out var m))continue;any=true;
            bool pass=m.Verified||m.Passes>0;
            body.Children.Add(Label(L.Text(pair.Quick?"MAC_QUICK_PING":"MAC_PRECISE_HTTPS"),16));
            body.Children.Add(Label(MeasurementText(m),18,pass?"Green":"Muted",true));
            body.Children.Add(Label(m.SampledAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),13,"Muted",true));
            body.Children.Add(Label(L.Text(pair.Quick?"MAC_PING_ONLY_HINT":m.Verified?"HTTPS_VERIFIED":"FAILED"),13,"Muted"));
        }
        if(!any)body.Children.Add(Label(L.Text("MAC_UNKNOWN"),16));Navigate("LAST_TEST",body);
    }
    void ShowPathSelection(List<Profile> group){var body=Page();foreach(var p in group){var b=ActionButton("SELECT",()=>{Commit(d=>{d.SelectedId=p.Id;d.PreferredPaths[AutomaticPathPolicy.Collection(p)]=p.Id;});GoHome();});b.Content=p.Name;body.Children.Add(b);}Navigate("PATH_SELECTION",body);}
    void Sort(List<Profile> group,bool reliability)
    {
        var measurements=GroupMeasurements(group);bool quick=group.Count>0&&data.LastTestKinds.GetValueOrDefault(AutomaticPathPolicy.Collection(group[0]))=="ping";
        var ids=group.Select(p=>p.Id).ToHashSet();bool Fresh(Measurement m)=>DateTimeOffset.UtcNow-m.SampledAt<TimeSpan.FromMinutes(5);
        var order=reliability?group.OrderByDescending(p=>measurements.TryGetValue(p.Id,out var m)&&Fresh(m)&&m.Attempts>0?(double)m.Passes/m.Attempts:-1).ToArray():group.OrderBy(p=>measurements.TryGetValue(p.Id,out var m)&&Fresh(m)&&(quick?m.Passes>0:m.Verified)?m.ElapsedMs:long.MaxValue).ToArray();
        Commit(d=>{int i=0;d.Profiles=d.Profiles.Select(p=>ids.Contains(p.Id)?order[i++]:p).ToList();});BuildCards();
    }
    async Task DeleteProfiles(List<Profile> group)
    {
        await Guard(async()=>{RequireIdle();if(!await Confirm(L.Text("DELETE_CONFIRM")))return;var ids=group.Select(p=>p.Id).ToHashSet();Commit(d=>{d.Profiles.RemoveAll(p=>ids.Contains(p.Id));foreach(string id in ids){d.Measurements.Remove(id);d.QuickMeasurements.Remove(id);d.OverrideSources.Remove(id);d.OverrideNames.Remove(id);d.Pinned.Remove(id);d.SlipCertificates.Remove(id);}if(ids.Contains(d.SelectedId))d.SelectedId="";d.Subscriptions.RemoveAll(s=>!d.Profiles.Any(p=>p.SourceId==s.Id));});BuildCards();});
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
        Navigate("MANAGE_COLLECTIONS",panel);
    }
    async Task Regroup(){await Guard(async()=>{RequireIdle();var groups=CollectionActions.SuggestedGroups(data.Profiles).ToArray();if(groups.Length==0)return;if(!await Confirm(L.Text("REGROUP_HINT")))return;Commit(d=>{d.GroupUndo.Clear();foreach(var group in groups){string id="manual:"+Guid.NewGuid().ToString("N");foreach(var p in d.Profiles.Where(p=>group.Any(x=>x.Id==p.Id))){d.GroupUndo[p.Id]=new(p.CollectionId,p.CollectionName,id);p.CollectionId=id;p.CollectionName=group[0].Name;}}});GoHome();});}
    void UndoGroups(){RequireIdle();Commit(d=>{foreach(var p in d.Profiles)if(d.GroupUndo.TryGetValue(p.Id,out var old)&&p.CollectionId==old.NewGroup){p.CollectionId=old.Id;p.CollectionName=old.Name;}d.GroupUndo.Clear();});GoHome();}
    async Task RemoveDuplicates(){var duplicates=data.Profiles.Where(p=>p.SourceId.Length==0).GroupBy(p=>(p.CollectionId,Key:CollectionActions.DuplicateKey(p))).SelectMany(g=>g.OrderByDescending(p=>p.Id==data.SelectedId||data.OverrideSources.ContainsKey(p.Id)).Skip(1)).Where(p=>p.Id!=data.SelectedId&&!data.OverrideSources.ContainsKey(p.Id)).ToList();if(duplicates.Count>0)await DeleteProfiles(duplicates);}
}
