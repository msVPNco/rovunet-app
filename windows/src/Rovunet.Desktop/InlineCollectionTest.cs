using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    sealed class CollectionRun
    {
        internal required string Key;
        internal bool Running,Tcp,Cancelled;
        internal string Phase="GROUP_DIRECT",Current="",Error="";
        internal int Awaiting,InitialTotal,RetryTotal;
        internal int Total,Completed,Passed,ExcludedDns,SequentialRetries,SharedCores,LegacyProbes;
        internal long FirstPassMs=-1;
        internal DateTimeOffset FinishedAt30;
        internal readonly HashSet<string> ScopeIds=[];
        internal readonly Dictionary<string,string> Pending=[];
        internal readonly Dictionary<string,AgentReply> Results=[];
    }
    readonly Dictionary<string,CollectionRun> collectionRuns=[];
    CollectionRun? currentCollection;
    Task? collectionTask;
    readonly HashSet<string> liveMeasurements=[];
    bool LatestRound(Profile p,Rovunet.Platform.PathMeasurement m)=>!data.CollectionTestStarted.TryGetValue(CollectionKey(p),out var start)||m.SampledAt>=start;
    Func<Profile,CancellationToken,Task<AgentReply>>? collectionProbeFixture;
    static string CollectionKey(Profile p)=>p.SourceId.Length>0?"sub:"+p.SourceId:p.CollectionId;
    void CancelCollectionTest()
    {
        testStop?.Cancel();
        AbortCollectionProbes();
        if (currentCollection is { Running: true, Tcp: true } quick) RefreshQuickGroup(quick, []);
        else if(currentCollection is {Running:true} detailed)RefreshQuickGroup(detailed, []);
    }

    void RefreshQuickGroup(CollectionRun job, IEnumerable<string> changed)
    {
        var group = groups.Find(view => view.Key == job.Key);
        if (group == null) return;
        RenderCollectionProgress(group);
        var ids = changed.ToHashSet();
        foreach (var row in rows.Where(row => ids.Contains(row.Profile.Id)))
        {
            RenderProfileProbe(row);
            QueueHtmlProbe(row, null, live: false);
        }
        QueueHtmlProbe(null, group, live: false);
    }
    static Dictionary<string,long> PassedTimes(CollectionRun job)=>job.Results.Where(x=>job.Tcp?x.Value.Error.Length==0:x.Value.Verified).ToDictionary(x=>x.Key,x=>x.Value.ElapsedMs);
    bool orderingCards;
    void OrderCollectionCards(GroupView group,CollectionRun job)
    {
        if(orderingCards||group.Paths.Children.Count<2)return;orderingCards=true;
        try{
            var scoped=group.Members.Where(p=>job.ScopeIds.Contains(p.Id)).ToArray();
            if(scoped.Length<2)return;
            var scopedIds=scoped.Select(p=>p.Id).ToHashSet();
            var tiles=rows.Where(r=>scopedIds.Contains(r.Profile.Id)).ToDictionary(r=>r.Profile.Id,r=>r.Tile);
            var order=CollectionProbePlan.DisplayOrder(scoped,PassedTimes(job)).OrderByDescending(p=>data.PinnedProfileIds.Contains(p.Id)).ToArray();
            var scopedTiles=scoped.Select(p=>tiles[p.Id]).ToHashSet();
            var target=group.Paths.Children.Cast<System.Windows.UIElement>().ToArray();int next=0;
            for(int i=0;i<target.Length;i++)if(target[i] is System.Windows.Controls.Border tile&&scopedTiles.Contains(tile))target[i]=tiles[order[next++].Id];
            for(int i=0;i<target.Length;i++)if(group.Paths.Children.IndexOf(target[i])!=i){group.Paths.Children.Remove(target[i]);group.Paths.Children.Insert(i,target[i]);}
        }finally{orderingCards=false;}
    }
    Profile[] CountryTestScope(IEnumerable<Profile> profiles)=>profiles.Where(p=>CollectionProbePlan.MatchesCountry(p,CountryFilter17(p))).ToArray();
    List<Profile> ProbeScope(List<Profile> requested,bool collectionScope)
    {
        var current=data.Profiles.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        var members=requested.Select(p=>current.GetValueOrDefault(p.Id)).OfType<Profile>()
            .Where(p=>SupportPolicy.Allowed(p,data.IncludeExperimental)).DistinctBy(p=>p.Id).ToArray();
        if(!collectionScope)return members.ToList(); // explicit single-profile action
        members=CountryTestScope(members);
        if(members.Length==0)return [];
        var group=groups.FirstOrDefault(g=>g.Key==CollectionKey(members[0]));
        if(group==null)return members.ToList();
        var byTile=rows.ToDictionary(r=>r.Tile,r=>r.Profile.Id);
        var displayIds=group.Paths.Children.OfType<System.Windows.Controls.Border>().Where(byTile.ContainsKey).Select(t=>byTile[t]);
        return CollectionProbePlan.InDisplayedOrder(members,displayIds).ToList();
    }
    void StartCollectionTest(List<Profile>? profiles,int attempts,bool tcp,bool collectionScope=true)
    {
        var requested=profiles??SelectedGroup();
        // Stop remains reachable even if the country changes during a run.
        if(currentCollection is{Running:true}){if(requested.Count>0&&currentCollection.Key==CollectionKey(requested[0]))CancelCollectionTest();return;}
        var members=ProbeScope(requested,collectionScope);if(members.Count==0)return;
        if(busy||closing||state.State is "connecting" or "disconnecting"||!tcp&&state.State=="connected")return;
        if(tcp&&!members.Any(CollectionProbePlan.IsDirect)){Notify(L.Text("QUICK_DNS_EXCLUDED"),Muted);return;}
        CancelRouting28();
        collectionTask=tcp?RunQuickPing29(members):RunCollection(members,Math.Clamp(attempts,1,3),false);
    }
    async Task RunCollection(List<Profile> members,int attempts,bool tcp)
    {
        // ProbeScope already captured the actual display order; old HTTPS results
        // must not silently replace the user's freshly sorted quick-test order.
        var plan=new CollectionProbePlan(members);var job=new CollectionRun{Key=CollectionKey(members[0]),Tcp=tcp,Running=true,Total=members.Count};
        job.ScopeIds.UnionWith(members.Select(p=>p.Id));collectionRuns[job.Key]=currentCollection=job;
        if(!tcp){
            // A filtered or single-path run must not invalidate another country's
            // saved measurements via the collection-wide round timestamp.
            if(data.Profiles.Where(p=>CollectionKey(p)==job.Key&&SupportPolicy.Allowed(p,data.IncludeExperimental)).All(p=>job.ScopeIds.Contains(p.Id)))
                data.CollectionTestStarted[job.Key]=DateTimeOffset.UtcNow;
            liveMeasurements.ExceptWith(job.ScopeIds);
        }
        foreach(var p in plan.Direct)job.Pending[p.Id]="GROUP_WAIT_DIRECT";foreach(var p in plan.Dns)job.Pending[p.Id]="GROUP_WAIT_DNS";
        testStop=new();var thisStop=testStop;var token=thisStop.Token;RefreshCards();
        try{
            string url=tcp?"":SubscriptionUrls.Validate(data.LatencyUrl).AbsoluteUri;
            await Run(async()=>{
                var retry=new HashSet<string>();
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                string network=await Task.Run(NetworkKey18);
                if(token.IsCancellationRequested)return;
                job.InitialTotal=plan.Direct.Length;
                bool shared=!tcp&&!benchmarkLegacy18&&collectionProbeFixture==null&&!probeBenchmarkSequential;
                async Task Test(Profile p,bool retryUnverified=false,SharedProbe18? groupCore=null){
                    if(token.IsCancellationRequested)return;var observedRaw=p.Raw;job.Current=p.Name;job.Pending[p.Id]="GROUP_TESTING";RefreshProbeRow(p, job);
                    AgentReply last=new();int success=0,completedAttempts=0;long total=0;
                    for(int i=0;i<attempts&&!token.IsCancellationRequested;i++){
                        completedAttempts++;
                        try{
                            if(collectionProbeFixture!=null)last=await collectionProbeFixture(p,token);
                            else if(tcp){long? ms=await CollectionActions.Tcp(p,token);last=new(){ElapsedMs=ms??0,Error=ms.HasValue?"":"TCP_NOT_APPLICABLE"};}
                            else if(groupCore!=null){
                                bool fallback=data.ProbeFallbacks;
                                last=await Task.Run(()=>groupCore.Probe(p,url,fallback,token),token);
                            }
                            else {job.LegacyProbes++;last=await ProbeCollectionProfile(p,url,token);}
                            if(tcp?last.Error.Length==0:last.Verified){success++;total+=last.ElapsedMs;}
                        }catch(OperationCanceledException){last=new(){Error=token.IsCancellationRequested?"CANCELLED":"TEST_TIMEOUT"};}
                        catch(SafeError e){last=new(){Error=e.Code};}
                        // Once an attempt fails, this all-attempts-required stability
                        // result cannot pass; do not repeat the same long timeout.
                        if(tcp?last.Error.Length>0:!last.Verified)break;
                    }
                    if(token.IsCancellationRequested)return;
                    if(token.IsCancellationRequested || !ReferenceEquals(job,currentCollection) ||
                       !data.Profiles.Any(x=>x.Id==p.Id&&x.Raw==observedRaw)){
                        job.Pending[p.Id]="RESULT_STALE";return;
                    }
                    bool passed=success==attempts;
                    if(!passed&&(groupCore!=null||(retryUnverified&&retry.Count<3))){
                        if(retry.Add(p.Id))job.Awaiting++;
                        job.Pending[p.Id]="GROUP_RETRY";
                        RefreshProbeRow(p, job);
                        return;
                    }
                    last.Verified=!tcp&&passed;if(passed)last.ElapsedMs=total/attempts;
                    if(!tcp&&!passed&&success>0)last.Error="PROBE_PARTIAL";
                    if(retry.Remove(p.Id))job.Awaiting--;
                    job.Pending.Remove(p.Id);job.Results[p.Id]=last;job.Completed++;if(passed){job.Passed++;if(job.FirstPassMs<0)job.FirstPassMs=elapsed.ElapsedMilliseconds;}
                    if(!tcp){measurements[p.Id]=last;data.Measurements[p.Id]=new(){Verified=last.Verified,ProbeFallbackUsed=last.ProbeFallbackUsed,ElapsedMs=last.ElapsedMs,Error=last.Error,Stage=last.ProbeStage,Attempts=completedAttempts,Passes=success,SampledAt=DateTimeOffset.UtcNow};liveMeasurements.Add(p.Id);if(last.Verified)RememberRoute18(p,network,url,last);}
                    RefreshProbeRow(p, job);
                }
                // Plain proxy paths have independent probe agents and ephemeral
                // ports. Keep other transports and DNS on the sequential path.
                static bool SupportsParallelProbe(Profile p)=>p.Raw.StartsWith("vless://",StringComparison.OrdinalIgnoreCase)||
                    p.Protocol is "VMess" or "Trojan" or "Shadowsocks" or "SOCKS5";
                bool ParallelProbe(Profile p)=>!probeBenchmarkSequential&&SupportsParallelProbe(p);
                if(shared){
                    // Xray-native routes (raw links and native subscription envelopes) share one
                    // core per bounded batch. Helper/trust routes that cannot use the shared
                    // builder keep their isolated Agents, in captured order, with at most
                    // ProbeLane18.ParallelLimit concurrent and no shared helper instance.
                    // DNS tunnels and Free providers stay on the original sequential lane.
                    int limit=Math.Clamp(Environment.ProcessorCount*2,8,SharedProbe18.Limit);
                    // Isolated routes that are safe to overlap (plain HTTP proxy into xray,
                    // or per-profile helper pairs) are collected only while adjacent in the
                    // captured order; every other route (DNS, Free, Slip, Naive, SSH combo,
                    // tor, first-lane legacy) is a barrier with unchanged sequential behavior.
                    var lane=new List<Profile>();
                    async Task FlushLane(){
                        if(lane.Count==0)return;var batchLane=lane.ToArray();lane.Clear();
                        await ProbeQueue26.Run(batchLane,ProbeLane18.ParallelLimit,p=>Test(p,attempts==1),token,ProbeLane18.Resources);
                    }
                    foreach(var batch in CollectionProbePlan.DirectBatches(plan.Direct,SharedProbe18.Supports,limit)){
                        if(token.IsCancellationRequested)break;
                        if(batch.Length==1){
                            var single=batch[0];
                            if(!SharedProbe18.Supports(single)&&ProbeLane18.Parallel(single)){lane.Add(single);continue;}
                            await FlushLane();await Test(single);continue;
                        }
                        await FlushLane();
                        SharedProbe18? groupCore=null;
                        try{groupCore=await Task.Run(()=>SharedProbe18.Start(batch,token),token);}
                        catch(OperationCanceledException) when(token.IsCancellationRequested){break;}
                        catch(Exception){if(token.IsCancellationRequested)break;}
                        if(groupCore==null){
                            // A startup/configuration failure must not mark every member dead.
                            // The fallback runs isolated Agents, so it keeps the same resource
                            // keys (doubled routes may share a Free donation or helper instance).
                            await ProbeQueue26.Run(batch,3,p=>Test(p,attempts==1),token,ProbeLane18.Resources);
                            continue;
                        }
                        await using(groupCore){
                            job.SharedCores++;
                            await ProbeQueue26.Run(batch,limit,p=>Test(p,attempts==1,groupCore),token,ProbeLane18.Resources);
                        }
                    }
                    await FlushLane();
                }else{
                foreach(var batch in CollectionProbePlan.DirectBatches(plan.Direct,ParallelProbe,3)){
                    if(token.IsCancellationRequested)break;
                    // A serial-only path is a barrier. Start each contiguous batch
                    // in the captured order, with at most three parallel agents.
                    if(batch.Length==1&&!ParallelProbe(batch[0]))await Test(batch[0]);
                    else await ProbeQueue26.Run(batch,3,p=>Test(p,attempts==1),token,ProbeLane18.Resources);
                }
                }
                // Recheck every unconfirmed shared route with its independent
                // Agent, after the fast pass. Max three concurrent isolated agents;
                // baseline and serial-only fallback retain their original retry policy.
                var retryMembers=plan.Direct.Where(p=>retry.Contains(p.Id)).ToArray();
                if(retryMembers.Length>0&&!token.IsCancellationRequested){
                    job.Phase="GROUP_RETRY";job.RetryTotal=job.Awaiting;
                    foreach(var batch in CollectionProbePlan.DirectBatches(retryMembers,shared?p=>SharedProbe18.Supports(p)||ProbeLane18.Parallel(p):SupportsParallelProbe,retryMembers.Length)){
                        if(token.IsCancellationRequested)break;
                        // Retry always runs the isolated Agent; it must honour the same
                        // exclusive resources as the first pass (donor, helper instance).
                        await ProbeQueue26.Run(batch,shared?3:1,p=>{
                            job.SequentialRetries++;
                            return Test(p);
                        },token,ProbeLane18.Resources);
                    }
                }
                if(plan.NeedsDns(token.IsCancellationRequested,job.Passed)){
                    job.Phase="GROUP_DNS";RefreshCards();foreach(var p in plan.Dns){if(token.IsCancellationRequested)break;await Test(p);}
                }else if(!token.IsCancellationRequested)foreach(var p in plan.Dns)job.Pending[p.Id]="GROUP_DNS_SKIPPED";
            });
            if(lastError.Length>0&&!token.IsCancellationRequested)job.Error=lastError;
        }catch(SafeError e){job.Error=e.Code;}
        finally{
            job.Cancelled=token.IsCancellationRequested;job.Running=false;job.Current="";
            foreach(var id in job.Pending.Where(x=>x.Value!="GROUP_DNS_SKIPPED").Select(x=>x.Key).ToArray())job.Pending[id]=job.Cancelled?"CANCELLED":job.Error.Length>0?job.Error:"GROUP_NOT_TESTED";
            // Release this run's token (even after a fast stop + restart replaced the
            // shared field) but only clear the shared state while this run still owns it.
            thisStop.Dispose();if(ReferenceEquals(testStop,thisStop))testStop=null;
            if(!job.Cancelled){var order=CollectionProbePlan.DisplayOrder(members,PassedTimes(job));var ids=members.Select(p=>p.Id).ToHashSet();int next=0;data.Profiles=data.Profiles.Select(p=>ids.Contains(p.Id)?order[next++]:p).ToList();}
            try{Save();}catch{job.Error="SAVE_FAILED";}job.FinishedAt30=DateTimeOffset.UtcNow;BuildCards();RefreshCards();
        }
    }
    async Task<AgentReply> ProbeCollectionProfile(Profile p,string url,CancellationToken token,bool allowFallbacks=true)
    {
        if (p.OvpnConfig.Length > 0)
            return new AgentReply { Error = "OVPN_RUNTIME_ONLY" };
        p=GlobalResolvers.ForConnection(p,data.GlobalResolverEnabled,data.GlobalResolverList).Effective;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(RouteSelection28.TestBudget(p));
        var clock=System.Diagnostics.Stopwatch.StartNew();string phase="certificate";
        var probe=new AgentClient(probeOnly:true);collectionProbes.Add(probe);using var abort=deadline.Token.Register(probe.Abort);
        try{
            await EnsureConnectionCertificates29(p,deadline.Token);
            phase="agent-start";await Task.Run(()=>probe.Start(deadline.Token),deadline.Token);phase="runtime-readiness";var reply=await probe.Send(new(){Action="connect",Profile=p,SystemProxy=false,SlipCertificate=StoredSlipPin(p),SlipInterval=SlipInterval(p),SshTlsCa=StoredSshTlsCa(p),HostKey=StoredSshKey(p),ChainIdentities=ChainIdentityOptions25(p)},deadline.Token);
            if(reply.State=="connected"){
                phase="https-round";int remaining=(int)(RouteSelection28.TestBudget(p).TotalMilliseconds-clock.ElapsedMilliseconds);
                if(remaining<1000)return new(){Error="TEST_TIMEOUT",ProbeStage=phase,ProbeRoundElapsedMs=clock.ElapsedMilliseconds};
                var tested=await probe.Send(new(){Action="probe",ProbeUrl=url,ProbeFallbacks=allowFallbacks&&data.ProbeFallbacks,ProbeTimeoutMs=remaining},deadline.Token);
                if(deadline.IsCancellationRequested){tested.Verified=false;tested.Error=token.IsCancellationRequested?"CANCELLED":"TEST_TIMEOUT";tested.ProbeStage=token.IsCancellationRequested?"user-cancelled":"collection-deadline";}
                return tested;
            }
            return reply;
        }catch(SafeError e){return new(){Error=deadline.IsCancellationRequested?token.IsCancellationRequested?"CANCELLED":"TEST_TIMEOUT":e.Code,ProbeStage=phase,ProbeRoundElapsedMs=clock.ElapsedMilliseconds};}
        finally{
            probe.Abort();
            try{await probe.DisposeAsync();}finally{collectionProbes.Remove(probe);}
        }
    }
    bool CollectionProbePending(Profile profile, out string phase)
    {
        phase = "";
        if (!collectionRuns.TryGetValue(CollectionKey(profile), out var job)
            || !job.Pending.TryGetValue(profile.Id, out var pending)) return false;
        phase = pending;
        return true;
    }

    void RenderCollectionRow(RowView row)
    {
        if (!CollectionProbePending(row.Profile, out var phase)) return;
        row.Result.Visibility = Visibility.Visible;
        row.Result.Text = L.Text(phase);
        row.Result.Foreground = phase == "QUICK_DNS_EXCLUDED" ? Muted : MessageInk28(phase);
        row.Result.ToolTip = row.Result.Text;
    }

    void RenderCollectionProgress(GroupView group)
    {
        collectionRuns.TryGetValue(group.Key,out var job);bool running=job?.Running==true;
        bool stopping=running&&testStop?.IsCancellationRequested==true;group.Stop.Visibility=running?Visibility.Visible:Visibility.Collapsed;group.Stop.IsEnabled=running&&!stopping;group.Stop.Content=L.Text(stopping?"CANCELLING":"STOP_TEST");
        group.Test.Visibility=group.Connect.Visibility=group.More.Visibility=running?Visibility.Collapsed:Visibility.Visible;
        bool quickAllowed=CountryTestScope(group.AllMembers).Any(p=>SupportPolicy.Allowed(p,data.IncludeExperimental)&&CollectionProbePlan.IsDirect(p));
        group.Test.IsEnabled=running||quickAllowed&&!busy&&state.State is not("connecting" or "disconnecting");group.Test.ToolTip=L.Text(running?"STOP_TEST":quickAllowed?"QUICK_PING":"QUICK_DNS_EXCLUDED");System.Windows.Automation.AutomationProperties.SetName(group.Test,L.Text(running?"STOP_TEST":"QUICK_PING"));
        group.Test.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(running?"M5,5 H19 V19 H5 Z":"M4,5 H20 V20 H4 Z M8,2 V8 M16,2 V8 M8,13 L11,16 L17,10"),Stroke=Tone("Ink"),StrokeThickness=1.7,Width=22,Height=22,Stretch=Stretch.Uniform};
        group.Progress.Visibility=running?Visibility.Visible:Visibility.Collapsed;
        if (job == null) return;
        if (!running && !job.Tcp && !job.Cancelled) OrderCollectionCards(group, job);
        UpdateCollectionProgress(group, job);
    }

    void UpdateCollectionProgress(GroupView group, CollectionRun job)
    {
        group.Progress.Maximum = Math.Max(1, job.Total);
        // A deferred result contributes half a step until independently confirmed.
        group.Progress.Value = job.Completed + (job.Running ? job.Awaiting * .5 : 0);
        group.Summary.Visibility = Visibility.Visible;
        group.Summary.Foreground=job.Error.Length>0?MessageInk28(job.Error):Muted;
        group.Summary.Text=CollectionRunText30(job);
        if (group.ClosedStatus26 != null && group.ClosedLine26?.Visibility == Visibility.Visible
            && CardActivity30(group) is { } activity)
        {
            group.ClosedStatus26.Text = activity.Text;
            group.ClosedStatus26.Foreground = activity.Ink;
        }
    }
}
