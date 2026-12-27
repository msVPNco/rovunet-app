namespace Rovunet.Platform;

// A small, session-local series for one method, endpoint and network.
public sealed class LatencyWindow(string scope)
{
    public string Scope {get;}=scope;
    readonly Queue<long?> samples=new();
    public void Add(long? ms){
        if(samples.Count>=20)samples.Dequeue();
        samples.Enqueue(ms is >0?ms:null);
    }
    public IReadOnlyList<long?> Samples=>samples.ToArray();
    public int Valid=>samples.Count(v=>v.HasValue);
    public double Loss=>samples.Count==0?0:100d*(samples.Count-Valid)/samples.Count;
    public double? Jitter{
        get{
            var differences=samples.Zip(samples.Skip(1),(a,b)=>a-b).OfType<long>().Select(n=>Math.Abs((double)n)).ToArray();
            return differences.Length==0?null:differences.Average();
        }
    }
    public int Spikes{
        get{
            var valid=samples.OfType<long>().Order().ToArray();
            if(valid.Length<3)return 0;
            double median=valid[valid.Length/2];
            return valid.Count(n=>n>=2*median&&n-median>=50);
        }
    }
}
