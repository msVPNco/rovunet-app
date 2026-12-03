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

    /// <summary>
    /// The country the feed itself states for a path. The importer fills
    /// <see cref="Profile.CountryCode"/>; a stored row from an older build is
    /// re-read from its name. Never derived from the server address.
    /// </summary>
    static string CountryOf(Profile profile)=>profile.CountryCode.Length>0?profile.CountryCode:CountryTag.From(profile.Name);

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

    bool CollectionCountryVisible(string key,Profile profile)
        =>!data.CollectionCountryFilters.TryGetValue(key,out var code)
        ||CountryMatch(profile,code)||profile.Id==activeId||profile.Id==connectingId;

    void CountryMenu(ContextMenu menu,string key,IReadOnlyList<Profile> group)
    {
        string selected=data.CollectionCountryFilters.GetValueOrDefault(key,"");
        var counts=group.GroupBy(CountryOf).OrderBy(g=>g.Key.Length==0)
            .ThenBy(g=>CountryName(g.Key),StringComparer.CurrentCulture).ToList();
        if(counts.Count<2&&selected.Length==0)return;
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
