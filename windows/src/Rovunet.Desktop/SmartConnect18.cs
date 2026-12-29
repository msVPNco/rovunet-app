using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    // Local, short-lived observations are ordering hints only, never proof of a
    // connection. A network/profile/target change invalidates the hint.
    sealed record RouteHint18(string Network,string Fingerprint,string Target,DateTimeOffset At,long Ms);
    readonly Dictionary<string,RouteHint18> routeHints18=[];
    string NetworkKey18(){try{return NetworkEnvironment30.Read();}catch{return "";}}
    void RememberRoute18(Profile profile,string network,string target,AgentReply reply)
    {
        if(network.Length==0||!reply.Verified||reply.ProbeFallbackUsed)return;
        var now=DateTimeOffset.UtcNow;
        foreach(var id in routeHints18.Where(x=>now-x.Value.At>TimeSpan.FromMinutes(5)).Select(x=>x.Key).ToArray())routeHints18.Remove(id);
        if(routeHints18.Count>=1000&&!routeHints18.ContainsKey(profile.Id))routeHints18.Remove(routeHints18.MinBy(x=>x.Value.At).Key);
        routeHints18[profile.Id]=new(network,Importer.Fingerprint(profile.Raw),target,now,reply.ElapsedMs);
    }
    long Hint18(Profile profile,string network,string target)
    {
        if(network.Length>0&&routeHints18.TryGetValue(profile.Id,out var h)&&h.Network==network&&h.Fingerprint==Importer.Fingerprint(profile.Raw)&&h.Target==target){var age=DateTimeOffset.UtcNow-h.At;if(age>=TimeSpan.Zero&&age<=TimeSpan.FromMinutes(5))return h.Ms;}
        return long.MaxValue;
    }
    // A donor with many paths gets the same first chance as a donor with one.
    // Probe only one donation at a time and fail over if none of its paths verify.
    internal static Profile[][] DonationOrder24(Profile[] scope,Random rng)
    {
        var groups=scope.GroupBy(p=>p.FreeDonation,StringComparer.Ordinal).Select(g=>g.ToArray()).ToArray();
        rng.Shuffle(groups);
        foreach(var group in groups)rng.Shuffle(group);
        return groups;
    }
    async Task<Profile?> FindSmart18(IEnumerable<Profile> requested,string target,CancellationToken stop)
    {
        var scope=requested.ToArray();
        if(scope.Length==0)return null;
        if(scope.Any(p=>p.FreeDonation.Length==0))return await FindVerified18(scope,target,stop);
        foreach(var group in DonationOrder24(scope,Random.Shared))
        {
            stop.ThrowIfCancellationRequested();
            var winner=await FindVerified18(group,target,stop);
            if(winner!=null)return winner;
        }
        return null;
    }
    async Task<Profile?> FindVerified18(IEnumerable<Profile> requested,string target,CancellationToken stop)
    {
        string network=NetworkKey18();
        bool Eligible(Profile p){try{LocalProxyUdp30.Require(p,data.SystemTun&&data.TunUdp);return CollectionProbePlan.IsDirect(p)&&CandidateAllowed28(p);}catch(SafeError){return false;}}
        var ordered=requested.Where(Eligible).DistinctBy(p=>p.Id).OrderBy(p=>Hint18(p,network,target)).ToArray();
        // On a disconnected device only, race verified proxy paths. A helper or
        // trust-requiring route retains its original isolated Agent.
        int limit=Math.Clamp(Environment.ProcessorCount*2,8,SharedProbe18.Limit);
        var fallback=new List<Profile>();
        foreach(var group in ordered.Where(SharedProbe18.Supports).Take(64).Chunk(limit)){
            stop.ThrowIfCancellationRequested();
            using var race=CancellationTokenSource.CreateLinkedTokenSource(stop);
            SharedProbe18? core=null;
            try{core=await SharedProbe18.Start(group,race.Token);}
            catch(OperationCanceledException) when(stop.IsCancellationRequested){throw;}
            catch{fallback.AddRange(group);continue;}
            await using(core){
                // ProbeQueue26 keeps each Free donation to one probe at a time even when
                // several paths of the same donor are eligible for the shared core.
                Profile? winner=null;
                await ProbeQueue26.Run(group,limit,async p=>{
                    if(race.IsCancellationRequested)return;
                    AgentReply reply;
                    try{reply=await core.Probe(p,target,false,race.Token);}
                    catch(OperationCanceledException){return;}
                    catch(SafeError){return;}
                    if(reply.Verified&&!stop.IsCancellationRequested&&!race.IsCancellationRequested){
                        winner=p;RememberRoute18(p,network,target,reply);race.Cancel();
                    }
                },race.Token,ProbeLane18.Resources);
                if(winner!=null)return winner;
                fallback.AddRange(group);
            }
        }
        // Separate helper checks are limited to avoid unexpectedly starting
        // every expensive free tunnel; leave manual connect available.
        foreach(var candidate in fallback.Concat(ordered.Where(p=>!SharedProbe18.Supports(p))).Take(4)){
            stop.ThrowIfCancellationRequested();
            var tested=await ProbeCollectionProfile(candidate,target,stop,false);
            if(tested.Verified&&!stop.IsCancellationRequested){RememberRoute18(candidate,network,target,tested);return candidate;}
        }
        return null;
    }
    bool UseSmartConnect18(Profile chosen)=>chosen.OvpnConfig.Length==0&&RoutingMode28(chosen)=="smart";
    void StartSmartConnect18(Profile selected,Profile[] scoped)
    {
        if(busy||closing||state.State!="disconnected"||client!=null||fullTunSession||testStop!=null)return;
        CancelRouting28();
        _=Run(async()=>{
            using var stop=new CancellationTokenSource();
            testStop=stop;connectionAttempt28=selected;
            SetState(new(){State="connecting"});
            try{
                var candidate=await FindSmart18(scoped,data.LatencyUrl,stop.Token);
                if(stop.IsCancellationRequested||connectCancelled||closing){SetState(new());return;}
                if(candidate==null||!data.Profiles.Any(p=>p.Id==candidate.Id&&p.Raw==candidate.Raw)||!CountryTestScope(scoped).Any(p=>p.Id==candidate.Id)){
                    SetState(new(){State="disconnected",Error="TEST_UNCONFIRMED"});return;
                }
                var previous=data.SelectedId;data.SelectedId=candidate.Id;
                try{Save();}catch{data.SelectedId=previous;throw;}
                automaticConnecting28=true;
                try{await Connect();}finally{automaticConnecting28=false;}
            }catch(OperationCanceledException)when(stop.IsCancellationRequested){SetState(new());}
            finally{if(ReferenceEquals(testStop,stop))testStop=null;}
        });
    }
}
