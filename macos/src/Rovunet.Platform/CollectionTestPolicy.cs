using Rovunet.Core;

namespace Rovunet.Platform;

public static class CollectionTestPolicy
{
    public const int MaximumParallelTcpProbes=12;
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
            // Preserve order around protocols that may need an isolated temporary engine
            // or identity review. No Task.Run: UI callbacks stay on the caller context.
            var pending=new List<Task<bool>>(MaximumParallelTcpProbes);
            async Task Drain(){
                if(pending.Count==0)return;
                var results=await Task.WhenAll(pending);pending.Clear();
                passed+=results.Count(result=>result);
            }
            foreach(var path in paths){
                if(cancellation.IsCancellationRequested)break;
                if(canParallelize?.Invoke(path)==true&&!dns){
                    pending.Add(probe(path,cancellation));
                    if(pending.Count==MaximumParallelTcpProbes)await Drain();
                }else{
                    await Drain();cancellation.ThrowIfCancellationRequested();
                    if(await probe(path,cancellation))passed++;
                }
            }
            await Drain();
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
