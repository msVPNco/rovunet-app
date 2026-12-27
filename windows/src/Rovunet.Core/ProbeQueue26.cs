namespace Rovunet.Core;

// All admission and bookkeeping happen on the caller's context. Callers split
// off serial-only helpers before dispatch. No two routes spend the same Free
// account's bandwidth simultaneously, even when their protocols differ.
public static class ProbeQueue26
{
    public static async Task Run(IEnumerable<Profile> profiles,int limit,Func<Profile,Task> test,CancellationToken stop)
    {
        if(limit<1)throw new ArgumentOutOfRangeException(nameof(limit));
        var pending=profiles.ToList();
        var active=new List<(string Donor,Task Work)>();
        try{
            while(!stop.IsCancellationRequested && (pending.Count>0||active.Count>0)){
                while(!stop.IsCancellationRequested && active.Count<limit){
                    int next=pending.FindIndex(p=>string.IsNullOrEmpty(p.FreeDonation)||
                        !active.Any(a=>a.Donor==p.FreeDonation));
                    if(next<0)break;
                    var item=pending[next];pending.RemoveAt(next);
                    active.Add((item.FreeDonation,test(item)));
                }
                if(active.Count==0)break;
                await Task.WhenAny(active.Select(a=>a.Work));
                for(int i=active.Count-1;i>=0;i--){
                    if(!active[i].Work.IsCompleted)continue;
                    var finished=active[i].Work;active.RemoveAt(i);await finished;
                }
            }
        }finally{
            // The caller must not release the shared core while a test still owns it.
            await Task.WhenAll(active.Select(a=>a.Work));
        }
    }
}
