using System.Diagnostics;
using System.Net.NetworkInformation;
using Avalonia.Controls;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    CancellationTokenSource? automaticStop;
    Task? automaticTask;
    long connectionRevision;
    bool automaticMeasuring;
    AgentClient? automaticProbeInFlight;
    readonly Dictionary<string,AutomaticPathController> automaticControllers=[];

    PathSelectionMode SelectionMode(Profile profile)
    {
        if(data.SelectionModes.TryGetValue(AutomaticPathPolicy.Collection(profile),out var mode)&&Enum.IsDefined(mode))return mode;
        bool publicPool=IsPublicPool(profile);
        return publicPool?PathSelectionMode.Smart:PathSelectionMode.Manual;
    }
    bool IsPublicPool(Profile profile)=>data.Subscriptions.Any(sub=>sub.Id==profile.SourceId&&PublicFeed.KeyOf(sub.Url) is "rovunet" or "anonymous" or "mahsa");

    static async Task<long?> MeasurePublicTransfer(int port,CancellationToken cancellation)
    {
        if(port is <1 or >65535)return null;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        using var handler=MacTunHttp.Handler(port,false,"",TimeSpan.FromSeconds(8));
        using var http=new System.Net.Http.HttpClient(handler);
        var watch=Stopwatch.StartNew();
        try{
            using var response=await http.GetAsync("https://raw.githubusercontent.com/msVPNco/rovunet-app/5ae96d5d37ddce37c63e5947ffeba8235bcd0b34/README.md",System.Net.Http.HttpCompletionOption.ResponseHeadersRead,limit.Token);
            if(!response.IsSuccessStatusCode)return null;
            using var stream=await response.Content.ReadAsStreamAsync(limit.Token);
            byte[] sample=new byte[4096];
            await stream.ReadExactlyAsync(sample,limit.Token);
            return System.Text.Encoding.UTF8.GetString(sample).Contains("Rovunet")?Math.Max(1,watch.ElapsedMilliseconds):null;
        }catch(OperationCanceledException) when(!cancellation.IsCancellationRequested){return null;}
        catch(System.Net.Http.HttpRequestException){return null;}
        catch(IOException){return null;}
    }
    List<Profile> CollectionMembers(Profile profile)=>data.Profiles.Where(p=>AutomaticPathPolicy.Collection(p)==AutomaticPathPolicy.Collection(profile)).ToList();
    Profile PreferredPath(List<Profile> members)=>
        members.FirstOrDefault(p=>p.Id==data.PreferredPaths.GetValueOrDefault(AutomaticPathPolicy.Collection(members[0]))&&p.CanConnect)??
        members.FirstOrDefault(p=>p.Id==data.SelectedId&&p.CanConnect)??
        members.Where(p=>p.CanConnect).OrderBy(p=>data.Measurements.TryGetValue(p.Id,out var m)&&m.Verified&&
            Recent(m)&&freshMeasurements.Contains(p.Id)?m.ElapsedMs:long.MaxValue).FirstOrDefault()??members[0];

    async Task StopAutomatic()
    {
        var stop=automaticStop;var task=automaticTask;
        if(stop==null)return;
        stop.Cancel();
        if(task!=null)try{await task;}catch(OperationCanceledException){}catch(Exception error){Display(error);}
    }
    async Task ConnectProfile(Profile profile)
    {
        if(profile.Raw==MacProtocols.Warp&&data.SystemTun&&state.State=="connected"&&activeId!=profile.Id){
            message=L.Text("MAC_DISCONNECT_FIRST");messageTone="Yellow";UpdateStatus();return;
        }
        await StopAutomatic();
        await ConnectProfileCore(profile,false,CancellationToken.None);
    }
    async Task SelectPath(Profile profile)
    {
        await StopAutomatic();
        Commit(next=>{next.SelectedId=profile.Id;next.PreferredPaths[AutomaticPathPolicy.Collection(profile)]=profile.Id;});
        BuildCards();UpdateStatus();
    }
    async Task Disconnect()
    {
        await StopAutomatic();connectionRevision++;
        await DisconnectCore();
    }
    async Task ConnectCollection(Profile representative)
    {
        var members=CollectionMembers(representative);
        if(members.Count==0)return;
        if(members.Any(p=>p.Id==activeId&&state.State=="connected"||p.Id==connectingId&&busy)){
            await Disconnect();return;
        }
        if(busy)return;
        members=CollectionProbeMembers(AutomaticPathPolicy.Collection(representative),members);
        if(members.Count==0)return;
        if(members.Count==1&&members[0].Raw==MacProtocols.Warp){await ConnectProfile(members[0]);return;}
        var mode=SelectionMode(representative);
        if(mode==PathSelectionMode.Manual){await ConnectProfile(PreferredPath(members));return;}
        await StopAutomatic();
        await DisconnectCore();
        if(exiting||busy)return;
        BeginAutomatic(representative,mode);
        if(automaticTask is {} task)await task;
    }
    void BeginAutomatic(Profile representative,PathSelectionMode mode,IAutomaticPathSession? initial=null)
    {
        var stop=new CancellationTokenSource();automaticStop=stop;
        string key=AutomaticPathPolicy.Collection(representative);
        if(!automaticControllers.TryGetValue(key,out var controller))automaticControllers[key]=controller=new AutomaticPathController(new AutomaticHost(this));
        async Task Run(){
            try{await controller.Run(key,mode,stop.Token,initial);}
            catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            catch(Exception error){Display(error);}
            finally{
                if(ReferenceEquals(automaticStop,stop)){automaticStop=null;automaticTask=null;}
                stop.Dispose();BuildCards();UpdateStatus();
            }
        }
        // Yield before the controller starts so even an immediately exhausted batch
        // cannot race assignment of the owner task.
        async Task Start(){await Task.Yield();await Run();}
        automaticTask=Start();
    }
    MenuItem AutomaticMenu(ContextMenu menu,Func<Profile> target)
    {
        var parent=new MenuItem{Header=L.Text("MAC_SELECTION_MODE"),Tag="MAC_SELECTION_MODE",MinHeight=44};
        ToolTip.SetTip(parent,L.Text("MAC_SELECTION_HINT"));
        var modes=new[]{(PathSelectionMode.Manual,"MAC_SELECTION_MANUAL"),(PathSelectionMode.Failover,"MAC_SELECTION_FAILOVER"),(PathSelectionMode.Smart,"MAC_SELECTION_SMART")};
        foreach(var (mode,label) in modes){
            var child=Item(label,()=>_=Guard(async()=>{
                var profile=target();
                string ownedId=connectingId.Length>0?connectingId:activeId;
                bool ownsCollection=data.Profiles.Any(p=>p.Id==ownedId&&AutomaticPathPolicy.Collection(p)==AutomaticPathPolicy.Collection(profile));
                if(ownsCollection)await StopAutomatic();
                Commit(next=>next.SelectionModes[AutomaticPathPolicy.Collection(profile)]=mode);
                if(mode==PathSelectionMode.Manual){var members=CollectionMembers(profile);if(members.Count>1)ShowPathSelection(members);}
                else if(state.State=="connected"&&client!=null&&!busy&&data.Profiles.FirstOrDefault(p=>p.Id==activeId) is {} active&&AutomaticPathPolicy.Collection(active)==AutomaticPathPolicy.Collection(profile))
                    BeginAutomatic(active,mode,new AutomaticSession(this,active,client,connectionRevision));
                BuildCards();UpdateStatus();
            }));
            child.Header=new StackPanel{MaxWidth=280,Spacing=2,Children={Label(L.Text(label),14),Label(L.Text(label+"_DETAIL"),12,"Muted")}};
            ToolTip.SetTip(child,L.Text(label+"_DETAIL"));
            Avalonia.Automation.AutomationProperties.SetName(child,L.Text(label)+" · "+L.Text(label+"_DETAIL"));
            parent.Items.Add(child);
        }
        void Refresh(){
            var mode=SelectionMode(target());
            for(int i=0;i<modes.Length;i++)((MenuItem)parent.Items[i]!).Icon=modes[i].Item1==mode?VectorIcon("M3,12 L9,18 L21,5",16):null;
        }
        if(data.SystemTun){var hint=new MenuItem{IsEnabled=false,Header=new TextBlock{Text=L.Text("MAC_SELECTION_TUN_HINT"),MaxWidth=280,TextWrapping=Avalonia.Media.TextWrapping.Wrap,FontSize=12,Foreground=Tone("Muted")},MinHeight=44};parent.Items.Add(hint);}
        menu.Opened+=(_,_)=>Refresh();Refresh();return parent;
    }

    sealed class AutomaticHost(MainWindow window):IAutomaticPathHost
    {
        public IReadOnlyList<Profile> Members(string collection)=>window.CollectionProbeMembers(collection,window.data.Profiles
            .Where(p=>AutomaticPathPolicy.Collection(p)==collection&&p.CanConnect&&!window.DonationClosed(p)&&p.Protocol!="DoH · DNS only"&&
                (!SshHostKey.Required(p)||window.data.SshKeys.ContainsKey(SshHostKey.Scope(p)))))
            .OrderByDescending(p=>p.Id==window.data.PreferredPaths.GetValueOrDefault(collection))
            .ThenByDescending(p=>window.data.LastConnected.GetValueOrDefault(p.Id)).ToArray();
        public List<Profile>? OrderDonations(List<Profile> rows){
            if(!rows.Any(p=>window.data.DonationPaths.ContainsKey(p.Id)))return null;
            int Health(Profile p){
                if(!window.data.Measurements.TryGetValue(p.Id,out var m)||!window.Fresh(p.Id,m)||QuickPing.IsQuickStage(m.Stage))return 1;
                return m.Verified?0:2;
            }
            return AutomaticPathPolicy.DonationOrder(rows,p=>window.data.DonationPaths.GetValueOrDefault(p.Id)?.Donation??p.Id,Health,Random.Shared);
        }
        public bool Visible=>window.IsVisible&&window.WindowState!=WindowState.Minimized;
        public long NowMs=>(long)(Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency);
        public string NetworkStamp{
            get{
                try{return string.Join('|',NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType is not(NetworkInterfaceType.Tunnel or NetworkInterfaceType.Loopback)&&
                        !new[]{"utun","tun","tap","lo"}.Any(prefix=>n.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))
                    .Select(n=>n.Id+":"+string.Join(',',n.GetIPProperties().UnicastAddresses.Select(a=>a.Address.ToString()).Order())).Order());}
                catch{return "";}
            }
        }
        public bool CanProbeSeparately(Profile active,Profile candidate)=>!window.data.SystemTun&&AutomaticPathPolicy.CanProbeTogether(active,candidate);
        public async Task<IAutomaticPathSession?> Connect(Profile profile,CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            if(window.stopNeedsReview||window.recoveryPending)return null;
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);deadline.CancelAfter(TimeSpan.FromSeconds(90));
            await window.ConnectProfileCore(profile,true,deadline.Token);
            if(window.state.State!="connected"||window.activeId!=profile.Id||window.client==null)return null;
            return new AutomaticSession(window,profile,window.client,window.connectionRevision);
        }
        public async Task<long?> ProbeCandidate(Profile profile,CancellationToken cancellation)
        {
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);deadline.CancelAfter(TimeSpan.FromSeconds(45));
            await using var agent=new AgentClient();
            await window.EnsureSlipIdentity(profile,deadline.Token);
            var effective=GlobalResolvers.ForConnection(profile,window.data.GlobalResolverEnabled,window.data.GlobalResolverList).Effective;
            var selected=await window.ApplyDnsPool(effective,deadline.Token);
            var started=await agent.Send(new(){Action="connect",Profile=selected,SystemProxy=false,SystemTun=false,TlsCertificatePin=MacTlsPolicy.ApprovedPin(window.data,profile),HostKey=window.data.SshKeys.GetValueOrDefault(SshHostKey.Scope(profile),""),SlipCertificate=window.StoredSlipCertificate(profile)},deadline.Token);
            if(started.State!="connected")return null;
            var samples=new List<long?>();
            for(int i=0;i<3;i++){
                if(window.IsPublicPool(profile)){samples.Add(await MeasurePublicTransfer(started.HttpPort,deadline.Token));continue;}
                var reply=await agent.Send(new(){Action="probe",ProbeUrl=window.data.ProbeUrl,ProbeFallbacks=false},deadline.Token);
                samples.Add(reply.Verified?reply.ElapsedMs:null);
            }
            return AutomaticPathPolicy.Median(samples);
        }
        public async Task WaitForCycle(IAutomaticPathSession? active,CancellationToken cancellation)
        {
            long started=NowMs;
            while(NowMs-started<AutomaticPathPolicy.CycleMs&&active is {IsCurrent:true,HasFailed:false})await Task.Delay(1000,cancellation);
            if(active is {HasFailed:true}&&NetworkStamp.Length==0)await Task.Delay(10000,cancellation);
        }
        public void Record(Profile profile,long? milliseconds)
        {
            if(window.exiting||!window.data.Profiles.Any(row=>row.Id==profile.Id&&row.Raw==profile.Raw&&row.SourceId==profile.SourceId))return;
            window.data.Measurements[profile.Id]=new(milliseconds!=null,milliseconds??0,DateTimeOffset.UtcNow,"https",milliseconds!=null?1:0,1);
            window.MarkSample(profile.Id,window.data.Measurements[profile.Id]);window.RefreshLiveCard(profile.Id);window.UpdateStatus();
        }
        public void Notify(string key,int index=0,int total=0){if(key=="MAC_NETWORK_CHANGED")window.ResetPathEvidence();window.message=L.Text(key)+(total>0?$" · {index} / {total}":"");window.UpdateStatus();}
    }
    sealed class AutomaticSession(MainWindow window,Profile profile,AgentClient agent,long revision):IAutomaticPathSession
    {
        public Profile Profile=>profile;
        public bool IsCurrent=>!window.exiting&&revision==window.connectionRevision;
        public bool HasFailed=>!ReferenceEquals(window.client,agent)||window.state.State is "error" or "disconnected";
        public async Task<long?> Probe(CancellationToken cancellation)
        {
            if(!IsCurrent||HasFailed)return null;
            window.automaticMeasuring=true;
            try{
                // Cancelling a monitor must not cancel AgentClient's framed read:
                // cancelling that read disposes the running connection. Drain it
                // privately; explicit disconnect can still terminate this owner.
                var request=window.BeginProbe(ProbeKind.Automatic);
                if(!window.state.TunActive&&window.IsPublicPool(profile)){
                    var elapsed=await MeasurePublicTransfer(window.state.HttpPort,cancellation);
                    if(!IsCurrent||!ReferenceEquals(window.client,agent)||!window.RecordProof(request,elapsed.HasValue))return null;
                    window.Track(profile.Id,new(elapsed!=null,elapsed??0,DateTimeOffset.UtcNow,"https",elapsed!=null?1:0,1),"public-transfer");
                    window.RefreshLiveCard(profile.Id);window.UpdateStatus();return elapsed;
                }
                window.automaticProbeInFlight=agent;
                var pending=agent.Send(new(){Action="probe",ProbeUrl=window.data.ProbeUrl,ProbeFallbacks=false});
                async Task Drain(){try{await pending;}catch{}finally{if(ReferenceEquals(window.automaticProbeInFlight,agent))window.automaticProbeInFlight=null;}}
                _=Drain();
                var reply=await pending.WaitAsync(cancellation);
                if(!IsCurrent||!ReferenceEquals(window.client,agent))return null;
                if(reply.Error=="CANCELLED"||!window.RecordProof(request,reply.Verified))return null;
                window.Track(profile.Id,new(reply.Verified,reply.ElapsedMs,DateTimeOffset.UtcNow,"https",reply.Verified?1:0,1),request.Scope.Target+"|"+request.Scope.Route);
                window.RefreshLiveCard(profile.Id);window.UpdateStatus();return reply.Verified?reply.ElapsedMs:null;
            }
            finally{window.automaticMeasuring=false;}
        }
        public async Task Close(){if(IsCurrent)await window.DisconnectCore();}
    }
}
