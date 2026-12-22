namespace Rovunet.Platform;

public static class CollectionViewState
{
    public static string Key(Rovunet.Core.Profile p)=>p.SourceId.Length>0?"sub:"+p.SourceId:p.CollectionId;
    public static void Normalize(AppState state)
    {
        var keys=state.Profiles.Select(Key).ToHashSet(StringComparer.Ordinal);
        // Old multi-open preferences migrate deterministically; no selected or
        // connected profile is used as an implicit expansion instruction.
        string? keep=state.Expanded.Where(p=>p.Value&&keys.Contains(p.Key)).Select(p=>p.Key).Order(StringComparer.Ordinal).FirstOrDefault();
        state.Expanded=keep==null?[]:new(){{keep,true}};
    }
    public static void Toggle(AppState state,string key)
    {
        bool open=state.Expanded.GetValueOrDefault(key);
        state.Expanded.Clear();
        if(!open&&state.Profiles.Any(p=>Key(p)==key))state.Expanded[key]=true;
    }
}
