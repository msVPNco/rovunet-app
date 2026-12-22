using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    /// <summary>
    /// Filter value for profiles whose name says nothing about a country. It cannot
    /// collide with an ISO code, and it is stored like any other filter.
    /// </summary>
    const string UnknownCountry="?";
    const string FastestFilter=":fastest";

    /// <summary>
    /// The country the feed itself states for a path. The importer fills
    /// <see cref="Profile.CountryCode"/>; a stored row from an older build is
    /// re-read from its name. Never derived from the server address.
    /// </summary>
    static string CountryOf(Profile profile)=>CountryTag.Knows(profile.CountryCode)?profile.CountryCode.ToUpperInvariant():CountryTag.From(profile.Name);

    string CountryName(string code)=>code.Length==0?L.Text("COUNTRY_UNKNOWN"):CountryTag.NameOf(code,CultureInfo.CurrentUICulture) is {Length:>0} name?name:code.ToUpperInvariant();

    string CountryChipText(string code)=>code.Length==0?L.Text("COUNTRY_UNKNOWN"):CountryTag.Display(code)+" "+CountryName(code);

    bool FilterActive=>data.CountryFilter.Length>0;

    /// <summary>True when a profile survives the country filter; a connected or selected path always does.</summary>
    bool CountryVisible(Profile profile)=>!FilterActive
        ||CountryMatch(profile,data.CountryFilter)
        ||profile.Id==activeId||profile.Id==connectingId||profile.Id==data.SelectedId;

    IEnumerable<Profile> CountryVisible(IEnumerable<Profile> profiles)=>profiles.Where(CountryVisible);

    void SetCountryFilter(string code){
        if(data.CountryFilter==code)return;
        Commit(d=>d.CountryFilter=code);
        BuildCards();
    }

    static bool CountryMatch(Profile profile,string code)
        =>CountryOf(profile)==(code==UnknownCountry?"":code);

    // Scope is computed once from the actual source, never from unrelated subscriptions.
    List<Profile> CollectionProbeMembers(string key,IEnumerable<Profile> profiles)
    {
        var eligible=profiles.Where(p=>!FilterActive||CountryMatch(p,data.CountryFilter)).ToList();
        string filter=data.CollectionCountryFilters.GetValueOrDefault(key,"");
        if(filter==FastestFilter)return FastestMembers(eligible);
        return filter.Length==0?eligible:eligible.Where(p=>CountryMatch(p,filter)).ToList();
    }
    List<Profile> FastestMembers(IEnumerable<Profile> profiles)=>profiles
        .Select(p=>(Profile:p,Result:DisplayedMeasurement(p)??data.QuickMeasurements.GetValueOrDefault(p.Id)??data.Measurements.GetValueOrDefault(p.Id)))
        .Where(p=>p.Result is {} m&&m.Passes>0&&m.ElapsedMs>=0)
        .OrderBy(p=>p.Result!.ElapsedMs).ThenBy(p=>p.Profile.Name,StringComparer.Ordinal).ThenBy(p=>p.Profile.Id,StringComparer.Ordinal)
        .Take(5).Select(p=>p.Profile).ToList();
    string CountryFilterLabel(string code)=>code==FastestFilter?L.Text("SORT_LATENCY")+" · 5":CountryChipText(code==UnknownCountry?"":code);
    void SetSourceCountryFilter(IEnumerable<string> sourceIds,string code)
    {
        Commit(d=>{
            d.CountryFilter="";
            foreach(string source in sourceIds){
                string key="sub:"+source;
                if(code.Length==0)d.CollectionCountryFilters.Remove(key);
                else d.CollectionCountryFilters[key]=code;
            }
        });
        BuildCards();
    }

    // Display fallback names only. Explicit user/provider names and stored IDs/URLs remain unchanged.
    string CollectionDisplayName(Profile first,IReadOnlyList<Profile> allMembers)
    {
        string name=first.CollectionName.Length>0?first.CollectionName:first.Name;
        var subscription=data.Subscriptions.FirstOrDefault(s=>s.Id==first.SourceId);
        if(subscription==null||!Uri.TryCreate(subscription.Url,UriKind.Absolute,out var uri)
            ||!string.Equals(name,uri.IdnHost,StringComparison.OrdinalIgnoreCase))return name;
        var codes=allMembers.Select(CountryOf).Distinct(StringComparer.Ordinal).ToArray();
        return codes.Length==1&&codes[0].Length>0?CountryChipText(codes[0]):name;
    }

    void CountryMenu(ContextMenu menu,string key,IReadOnlyList<Profile> group)
    {
        string selected=data.CollectionCountryFilters.GetValueOrDefault(key,"");
        var counts=group.GroupBy(CountryOf).OrderBy(g=>g.Key.Length==0)
            .ThenBy(g=>CountryName(g.Key),StringComparer.CurrentCulture).ToList();
        var fastest=FastestMembers(group);
        if(counts.Count<2&&selected.Length==0&&fastest.Count==0)return;
        void Apply(string code){
            Commit(d=>{
                d.CountryFilter="";
                if(code.Length==0)d.CollectionCountryFilters.Remove(key);
                else d.CollectionCountryFilters[key]=code;
            });
            BuildCards();
        }
        var countries=new MenuItem{Header=L.Text("COUNTRY_FILTER"),Tag="COUNTRY_FILTER"};
        var all=Item("COUNTRY_ALL",()=>Apply(""));
        all.IsChecked=selected.Length==0;
        countries.Items.Add(all);
        var fastestItem=Item("SORT_LATENCY",()=>Apply(FastestFilter));fastestItem.Header=CountryFilterLabel(FastestFilter)+" · "+fastest.Count+"/"+group.Count;fastestItem.IsChecked=selected==FastestFilter;fastestItem.IsEnabled=fastest.Count>0;countries.Items.Add(fastestItem);
        foreach(var groupByCountry in counts){
            string code=groupByCountry.Key.Length==0?UnknownCountry:groupByCountry.Key;
            var item=Item(code,()=>Apply(code));
            item.Header=CountryName(groupByCountry.Key)+" · "+groupByCountry.Count();
            item.IsChecked=selected==code;
            countries.Items.Add(item);
        }
        menu.Items.Add(countries);
    }
}
