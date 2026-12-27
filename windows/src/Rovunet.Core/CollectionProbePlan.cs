namespace Rovunet.Core;
public sealed class CollectionProbePlan
{
    public Profile[] Direct {get;}
    public Profile[] Dns {get;}
    public CollectionProbePlan(IEnumerable<Profile> profiles,IReadOnlyDictionary<string,long>? verifiedLatency=null)
    {
        var all=profiles.ToArray();
        Direct=all.Where(IsDirect).OrderBy(p=>verifiedLatency!=null&&verifiedLatency.TryGetValue(p.Id,out long time)&&time>=0?time:long.MaxValue).ToArray();
        Dns=all.Where(p=>!IsDirect(p)).ToArray();
    }
    // A selected/connected card may stay visible outside a country filter. That
    // display exception must never expand a collection probe or sort scope.
    public const string UnknownCountryFilter="#unknown";
    public static bool MatchesCountry(Profile profile,string country) =>
        string.IsNullOrEmpty(country)||country.Split(',',StringSplitOptions.RemoveEmptyEntries).Any(code=>
            code==UnknownCountryFilter?string.IsNullOrEmpty(profile.CountryCode):string.Equals(profile.CountryCode,code,StringComparison.OrdinalIgnoreCase));
    public static Profile[] CountryScope(IEnumerable<Profile> profiles,string country) =>
        profiles.Where(p=>MatchesCountry(p,country)).ToArray();

    // Freeze the visible order at invocation. Missing/hidden rows keep their
    // input order; foreign or duplicate visible IDs cannot add candidates.
    public static Profile[] InDisplayedOrder(IEnumerable<Profile> profiles,IEnumerable<string> displayedIds)
    {
        var all=profiles.ToArray();var positions=new Dictionary<string,int>(StringComparer.Ordinal);int position=0;
        foreach(var id in displayedIds)positions.TryAdd(id,position++);
        return all.OrderBy(p=>positions.GetValueOrDefault(p.Id,int.MaxValue)).ToArray();
    }

    // Only adjacent parallel-safe entries may share a batch. Serial-only paths
    // are barriers: a slower parallel-safe path must not overtake one.
    public static IEnumerable<Profile[]> DirectBatches(IEnumerable<Profile> ordered,Func<Profile,bool> parallel,int limit)
    {
        if(limit<1)throw new ArgumentOutOfRangeException(nameof(limit));
        var batch=new List<Profile>();
        foreach(var p in ordered){
            if(!parallel(p)){
                if(batch.Count>0){yield return batch.ToArray();batch.Clear();}
                yield return new[]{p};continue;
            }
            batch.Add(p);if(batch.Count==limit){yield return batch.ToArray();batch.Clear();}
        }
        if(batch.Count>0)yield return batch.ToArray();
    }
    public static bool IsDirect(Profile profile)
    {
        try{return ChainProfiles.IsChain(profile.Raw)?ChainProfiles.Read(profile.Raw).Layers.All(IsDirect):!ProfileEditing.IsDns(profile);}
        catch(SafeError){return false;}
    }
    public bool NeedsDns(bool cancelled,int successfulDirect)=>!cancelled&&successfulDirect==0&&Dns.Length>0;
    public static Profile[] DisplayOrder(IEnumerable<Profile> profiles,IReadOnlyDictionary<string,long> passed)
    {
        var all=profiles.ToArray();bool direct=all.Any(p=>!ProfileEditing.IsDns(p)&&passed.ContainsKey(p.Id));
        return all.OrderBy(p=>passed.ContainsKey(p.Id)?ProfileEditing.IsDns(p)&&direct?2:0:ProfileEditing.IsDns(p)?3:1)
            .ThenBy(p=>passed.GetValueOrDefault(p.Id,long.MaxValue)).ToArray();
    }
}
