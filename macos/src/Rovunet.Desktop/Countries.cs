using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using Rovunet.Platform;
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
    /// Filter value for profiles without a usable country. It cannot
    /// collide with an ISO code, and it is stored like any other filter.
    /// </summary>
    const string UnknownCountry="?";
    const string FastestFilter=":fastest";

    // This cache lives only in this window. Never copy a discovered endpoint
    // into the profile, subscription, probe result, diagnostics or clipboard.
    sealed class CountryEndpoint(Profile profile)
    {
        public readonly string Raw=profile.Raw,Config=profile.OvpnConfig;
        public readonly string Host=QuickPing.ServerHost(profile);
    }
    readonly ConditionalWeakTable<Profile,CountryEndpoint> countryEndpoints=new();
    readonly Dictionary<AddressFamily,OfflineCountryTable?> countryTables=[];
    readonly Dictionary<IPAddress,string> countryResults=[];
    readonly Dictionary<string,(IPAddress Address,long At)> countryPeers=new(StringComparer.OrdinalIgnoreCase);
    string CountryHost(Profile profile)
    {
        if(countryEndpoints.TryGetValue(profile,out var prior)){
            if(prior.Raw==profile.Raw&&prior.Config==profile.OvpnConfig)return prior.Host;
            countryEndpoints.Remove(profile);
        }
        return countryEndpoints.GetValue(profile,p=>new(p)).Host;
    }
    async Task LoadCountries(AddressFamily family)
    {
        var root=EnginePaths.Root;
        var table=await Task.Run(()=>OfflineCountryTable.Load(root,family)).ConfigureAwait(false);
        Dispatcher.UIThread.Post(()=>{
            if(exiting)return;
            countryTables[family]=table;
            // A batch already rebuilds the cards once when all probes finish.
            if(collectionStop==null)BuildCards();
        },DispatcherPriority.Background);
    }
    void RememberCountryPeer(Profile profile,IPAddress address)
    {
        if(CountryHint.Declared(profile).Length!=0)return;
        string host=CountryHost(profile);
        if(host.Length==0||IPAddress.TryParse(host,out _))return;
        if(OfflineCountryTable.PublicAddress(address) is not {} ip){countryPeers.Remove(host);return;}
        if(countryPeers.Count>=2048&&!countryPeers.ContainsKey(host))countryPeers.Remove(countryPeers.Keys.First());
        countryPeers[host]=(ip,Environment.TickCount64);
    }
    string CountryOf(Profile profile)
    {
        // Explicit provider labels can represent the exit behind a CDN.
        string declared=CountryHint.Declared(profile);
        if(declared.Length!=0)return declared;
        string host=CountryHost(profile);
        if(host.Length==0)return "";
        if(!IPAddress.TryParse(host,out var address)){
            if(!countryPeers.TryGetValue(host,out var peer))return "";
            if(Environment.TickCount64-peer.At>300_000){countryPeers.Remove(host);return "";}
            address=peer.Address;
        }
        if(OfflineCountryTable.PublicAddress(address) is not {} ip)return "";
        if(countryResults.TryGetValue(ip,out var known))return known;
        if(!countryTables.TryGetValue(ip.AddressFamily,out var table)){
            countryTables[ip.AddressFamily]=null;
            if(!fixture)_=LoadCountries(ip.AddressFamily);
            return "";
        }
        if(table==null)return "";
        if(countryResults.Count>=4096)countryResults.Clear();
        return countryResults[ip]=table.Lookup(ip);
    }
    static string PathTitle(Profile p){
        var title=CountryHint.Title(p.Name,CountryHint.Declared(p));
        return title.Length==0?p.Protocol:title;
    }
    string CountryName(string code)=>code.Length==0?L.Text("COUNTRY_UNKNOWN"):MacCountryNames.Display(code,L.Language);
    string CountryChipText(string code)=>code.Length==0?L.Text("COUNTRY_UNKNOWN"):CountryTag.Display(code)+" "+CountryName(code)+" · "+code;
    bool FilterActive=>CountryHint.Codes(data.CountryFilter).Count>0;
    Measurement? BestSample(Profile p){
        var m=DisplayedMeasurement(p)??data.QuickMeasurements.GetValueOrDefault(p.Id)??data.Measurements.GetValueOrDefault(p.Id);
        return m is {Passes:>0,ElapsedMs:>0}&&Recent(m)&&(QuickPing.IsQuickStage(m.Stage)||m.Verified)?m:null;
    }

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

    bool CountryMatch(Profile profile,string code)
        =>CountryHint.Matches(CountryOf(profile),code);

    // Scope is computed once from the actual source, never from unrelated subscriptions.
    List<Profile> CollectionProbeMembers(string key,IEnumerable<Profile> profiles)
    {
        var eligible=profiles.Where(p=>!FilterActive||CountryMatch(p,data.CountryFilter)).ToList();
        string filter=data.CollectionCountryFilters.GetValueOrDefault(key,"");
        if(filter==FastestFilter){var fast=FastestMembers(eligible);return fast.Count==0?eligible:fast;}
        return filter.Length==0?eligible:eligible.Where(p=>CountryMatch(p,filter)).ToList();
    }
    List<Profile> FastestMembers(IEnumerable<Profile> profiles)=>profiles
        .Select(p=>(Profile:p,Result:BestSample(p)))
        .Where(p=>p.Result is {} m&&m.Passes>0&&m.ElapsedMs>=0)
        .OrderBy(p=>p.Result!.ElapsedMs).ThenBy(p=>p.Profile.Name,StringComparer.Ordinal).ThenBy(p=>p.Profile.Id,StringComparer.Ordinal)
        .Take(5).Select(p=>p.Profile).ToList();
    string CountryFilterLabel(string code)=>code==FastestFilter?L.Text("SORT_LATENCY")+" · 5":string.Join(" + ",CountryHint.Codes(code).Select(c=>CountryChipText(c==UnknownCountry?"":c)));
    void SetSourceCountryFilter(IEnumerable<string> sourceIds,string code)
    {
        Commit(d=>{
            d.CountryFilter="";
            foreach(string source in sourceIds){
                string key="sub:"+source;
                if(code.Length==0)d.CollectionCountryFilters.Remove(key);
                else {var next=CountryHint.Toggle(d.CollectionCountryFilters.GetValueOrDefault(key,""),code);if(next=="")d.CollectionCountryFilters.Remove(key);else d.CollectionCountryFilters[key]=next;}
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
            var item=Item(code,()=>Apply(CountryHint.Toggle(data.CollectionCountryFilters.GetValueOrDefault(key,""),code)));
            item.Header=CountryChipText(groupByCountry.Key)+" · "+groupByCountry.Count();
            item.IsChecked=CountryHint.Codes(selected).Contains(code);
            countries.Items.Add(item);
        }
        menu.Items.Add(countries);
    }
}
