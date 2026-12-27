using System.Security.Cryptography;
using System.Text;
namespace Rovunet.Core;

public static class MtuPolicy26
{
    public static string Key(string network,IEnumerable<string> peers,bool udp,string protocol)
    {
        if(string.IsNullOrEmpty(network))return "";
        var list=peers.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if(list.Length==0)return "";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",network,udp,protocol,string.Join(",",list)))));
    }
    public static int[] Candidates(int known)
    {
        var all=TunPlan29.MtuCandidates.ToArray();
        return all.OrderByDescending(x=>x==known).ToArray();
    }
}

public sealed class ConnectionQuality26
{
    readonly Queue<long?> samples=new();
    string target="";
    public void Reset(){samples.Clear();target="";}
    public void Add(string url,long? elapsed)
    {
        if(target!=url){Reset();target=url;}
        if(samples.Count==12)samples.Dequeue();
        samples.Enqueue(elapsed is >=0 ? elapsed:null);
    }
    public int Count=>samples.Count;
    public int Successful=>samples.Count(v=>v.HasValue);
    public long? Jitter {
        get{
            var changes=samples.Zip(samples.Skip(1),(a,b)=>a.HasValue&&b.HasValue?(long?)Math.Abs(a.Value-b.Value):null)
                .Where(x=>x.HasValue).Select(x=>x!.Value).ToArray();
            return changes.Length==0?null:(long)Math.Round(changes.Average(),MidpointRounding.AwayFromZero);
        }
    }
    public int Spikes {
        get{
            var good=samples.Where(x=>x.HasValue).Select(x=>x!.Value).Order().ToArray();
            if(good.Length<3)return 0;
            var middle=good[(good.Length-1)/2];
            return good.Count(ms=>ms>=middle+Math.Max(40,middle/2));
        }
    }
}
