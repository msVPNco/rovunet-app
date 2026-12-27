using Rovunet.Core;

namespace Rovunet.Platform;

public static class CollectionTestPolicy
{
    public const int MaximumParallelTcpProbes=16;
    // Bound the complete temporary connection+HTTPS test, not just its final GET.
    // Manual connections keep their protocol-specific startup budgets.
    public static TimeSpan AttemptBudget(Profile profile)=>TimeSpan.FromSeconds(ProfileEditing.IsDns(profile)||profile.Protocol=="Tor"?45:12);

    public static async Task<int> Run(IReadOnlyList<Profile> profiles,bool phased,
        Func<Profile,CancellationToken,Task<bool>> probe,Func<CancellationToken,Task<bool>> offerDns,
        Action<bool,int> phaseStarted,CancellationToken cancellation,Func<Profile,bool>? canParallelize=null)
    {
        async Task<int> Phase(IReadOnlyList<Profile> paths,bool dns)
        {
            cancellation.ThrowIfCancellationRequested();phaseStarted(dns,paths.Count);int passed=0;
            // Rolling window on the caller's context. A slow socket must not stall
            // unrelated probes. Drain before any engine/trust operation and on failure.
            var pending=new List<Task<bool>>(MaximumParallelTcpProbes);
            async Task Drain(bool all){
                while(pending.Count>0&&(all||pending.Count>=MaximumParallelTcpProbes)){
                    var done=await Task.WhenAny(pending);
                    pending.Remove(done);
                    if(await done)passed++;
                }
            }
            try{
                foreach(var path in paths){
                    cancellation.ThrowIfCancellationRequested();
                    if(!dns&&canParallelize?.Invoke(path)==true){
                        pending.Add(probe(path,cancellation));
                        await Drain(false);
                    }else{
                        await Drain(true);
                        cancellation.ThrowIfCancellationRequested();
                        if(await probe(path,cancellation))passed++;
                    }
                }
            }finally{await Task.WhenAll(pending);await Drain(true);}
            cancellation.ThrowIfCancellationRequested();return passed;
        }
        if(!phased)return await Phase(profiles,false);
        var fast=profiles.Where(p=>!ProfileEditing.IsDns(p)).ToArray();
        var dns=profiles.Where(ProfileEditing.IsDns).ToArray();
        int successes=await Phase(fast,false);
        if(successes==0&&dns.Length>0){cancellation.ThrowIfCancellationRequested();if(await offerDns(cancellation))return await Phase(dns,true);}
        return successes;
    }
}
