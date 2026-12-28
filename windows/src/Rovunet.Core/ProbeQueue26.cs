namespace Rovunet.Core;

// All admission and bookkeeping happen on the caller's context. Callers split
// off serial-only helpers before dispatch. No two routes spend the same Free
// account's bandwidth simultaneously, even when their protocols differ.
public static class ProbeQueue26
{
    static string[] DefaultResources(Profile p)=>string.IsNullOrEmpty(p.FreeDonation)?[]:[p.FreeDonation];
    public static async Task Run(IEnumerable<Profile> profiles,int limit,Func<Profile,Task> test,CancellationToken stop)
        => await Run(profiles,limit,test,stop,null);
    // resourceKeys names every exclusive resource a route occupies (Free donation /
    // provider session lock, and the helper-engine instance a route starts inside
    // its isolated probe Agent). Two routes that share any key never run at the same
    // time; empty keys never conflict. Keys are read once per route, before it is
    // queued, so a route's own test cannot change how it is serialized.
    public static async Task Run(IEnumerable<Profile> profiles,int limit,Func<Profile,Task> test,CancellationToken stop,Func<Profile,string[]>? resourceKeys)
    {
        if(limit<1)throw new ArgumentOutOfRangeException(nameof(limit));
        string[] Keys(Profile p)=>resourceKeys==null?DefaultResources(p):resourceKeys(p);
        var pending=profiles.Select(p=>(Profile:p,Keys:Keys(p))).ToList();
        var active=new List<(string[] Keys,Profile Profile,Task Work)>();
        try{
            while(!stop.IsCancellationRequested && (pending.Count>0||active.Count>0)){
                while(!stop.IsCancellationRequested && active.Count<limit){
                    int next=pending.FindIndex(item=>item.Keys.Length==0||!active.Any(a=>a.Keys.Any(k=>Array.IndexOf(item.Keys,k)>=0)));
                    if(next<0)break;
                    var item=pending[next];pending.RemoveAt(next);
                    active.Add((item.Keys,item.Profile,test(item.Profile)));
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
