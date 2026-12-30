using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Rovunet.Core;
namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    readonly Dictionary<string, AgentReply> measurements = [];
    CancellationTokenSource? testStop;
    readonly HashSet<AgentClient> collectionProbes=[];
    AgentClient? testing=>collectionProbes.FirstOrDefault(); // Existing smoke checks inspect the active probe.
    void AbortCollectionProbes(){foreach(var probe in collectionProbes.ToArray())probe.Abort();}
    MenuItem MenuAction(string key, Action action) { var item = new MenuItem { Header = L.Text(key),Tag=key }; item.Click += (_, args) => { args.Handled=true;try { action(); } catch (Exception e) { lastError = e is SafeError se ? se.Code : "UNEXPECTED_ERROR"; SetState(state); } }; return item; }
    ContextMenu CollectionMenu(List<Profile> members)
    {
        var menu = new ContextMenu { FlowDirection = L.Direction };
        MenuHeading(menu,"MENU_CONNECTION");
        menu.Items.Add(MenuAction("CONNECT",()=>ConnectCollection(members)));
        menu.Items.Add(MenuAction("SHOW_PATHS",()=>ToggleCollection(members)));
        menu.Items.Add(MenuAction("QUICK_PING", () => QuickPing29(members)));
        menu.Items.Add(MenuAction("DETAILED_HTTPS", () => CollectionTestDialog(members)));
        var top=MenuAction("DETAILED_HTTPS",()=>StartCollectionTest(TopFive21(members),1,false,false));
        top.Tag="TOP_FIVE_HTTPS";top.Header=L.Text("DETAILED_HTTPS")+" · 5";
        top.IsEnabled=TopFive21(members).Count>0;menu.Items.Add(top);
        menu.Items.Add(MenuAction("STABILITY_TEST", () => CollectionTestDialog(members, 3)));
        menu.Items.Add(MenuAction("STOP_TEST",CancelCollectionTest));
        menu.Items.Add(MenuAction("PATH_SELECTION",()=>ChooseCollectionPath(members)));
        var sort=new MenuItem{Header=L.Text("SORT_RESULTS"),Tag="SORT_RESULTS"};sort.Items.Add(MenuAction("SORT_LATENCY",()=>SortGroup(members,false)));sort.Items.Add(MenuAction("SORT_RELIABILITY",()=>SortGroup(members,true)));sort.Items.Add(MenuAction("CLEAR_TESTS",()=>ClearTests(members)));menu.Items.Add(sort);
        CountryMenu(menu,members);
        MenuHeading(menu,"MENU_MANAGE");
        if(members[0].SourceId.Length>0){
            string source=members[0].SourceId;
            menu.Items.Add(MenuAction("UPDATE",()=>_ = UpdateCollection20(source)));
            var subscription=data.Subscriptions.FirstOrDefault(s=>s.Id==source);
            if(subscription!=null&&ManagedSource28(subscription)==null){
                var edit=MenuAction("EDIT",()=>SubscriptionDialog(source,null));
                edit.Header=L.Text("EDIT")+" · "+L.Text("SUBSCRIPTION_URL");
                menu.Items.Add(edit);
            }
            menu.Items.Add(MenuAction("SUBSCRIPTION_DETAILS",()=>ShowSubscriptionDetails21(source)));
        }
        var rename = MenuAction("RENAME", () => Rename(members)); rename.IsEnabled = !busy && state.State != "connected"; menu.Items.Add(rename);
        var move=MenuAction("MOVE_COLLECTION",()=>MoveProfiles(members));move.IsEnabled=members.All(p=>p.SourceId.Length==0);menu.Items.Add(move);
        MenuHeading(menu,"SECTION_TRANSFER");
        menu.Items.Add(MenuAction("EXPORT_COLLECTION", () => ExportProfiles(members)));
        menu.Items.Add(MenuAction("SHARE_QR",()=>ShareQr(members)));
        menu.Items.Add(new Separator());
        var delete = MenuAction("DELETE_COLLECTION", () => DeleteCollection(members)); delete.IsEnabled = !busy && state.State != "connected"; menu.Items.Add(delete); return menu;
    }
    long? FreshDirect21(Profile p)=>HasCurrentPing29(p,out var ping)&&ping.Reachable&&livePings29.Contains(p.Id)&&
        UiPolicy.MeasurementFresh(ping.SampledAt,DateTimeOffset.UtcNow)?ping.ElapsedMs:null;
    List<Profile> TopFive21(List<Profile> members)=>CountryTestScope(members)
        .Where(p=>SupportPolicy.Allowed(p,data.IncludeExperimental)&&CollectionProbePlan.IsDirect(p))
        .Select(p=>(Profile:p,Delay:FreshDirect21(p))).Where(x=>x.Delay.HasValue)
        .OrderBy(x=>x.Delay).Take(5).Select(x=>x.Profile).ToList();
    static readonly Dictionary<(string,string),string> localizedCountries24=[];
    [System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
    [System.Runtime.InteropServices.DllImport("icu.dll",ExactSpelling=true,CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
    static extern int uloc_getDisplayCountry([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string region,
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string language,
        [System.Runtime.InteropServices.Out] ushort[] value,int capacity,ref int error);
    string CountryName(string code)
    {
        if(!CountryTag.Knows(code))return L.Text("COUNTRY_UNKNOWN");
        var key=(L.Language,code);
        if(localizedCountries24.TryGetValue(key,out var name))return name;
        try{
            var chars=new ushort[192];int status=0;
            int n=uloc_getDisplayCountry("und_"+code,L.Language,chars,chars.Length,ref status);
            if(status<=0&&n>0&&n<chars.Length)
                return localizedCountries24[key]=new string(chars.Take(n).Select(c=>(char)c).ToArray());
        }catch(Exception e)when(e is EntryPointNotFoundException or DllNotFoundException or BadImageFormatException){}
        return localizedCountries24[key]=CountryTag.NameOf(code,CultureInfo.CurrentUICulture);
    }
    string CountryFilter17(string key)
    {
        var filter=data.CollectionCountryFilters.GetValueOrDefault(key,"")??"";
        if(filter.Length==0||filter==CollectionProbePlan.UnknownCountryFilter||CountryTag.Knows(filter))return filter;
        return string.Join(",",filter.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Where(s=>s==CollectionProbePlan.UnknownCountryFilter||CountryTag.Knows(s)).Distinct(StringComparer.OrdinalIgnoreCase));
    }
    string CountryFilter17(Profile profile)=>CountryFilter17(CollectionKey(profile));
    void SetCountryFilter(string key,string code){
        if(CountryFilter17(key)==code)return;
        var previous=data.CollectionCountryFilters;
        data.CollectionCountryFilters=new(previous);
        if(code.Length==0)data.CollectionCountryFilters.Remove(key);else data.CollectionCountryFilters[key]=code;
        // Never reapply the legacy global filter: its collection identity was not saved.
        try{Save();}catch{data.CollectionCountryFilters=previous;throw;}
        cardsSignature="";BuildCards();
    }
    string CollectionMeta17(List<Profile> all,List<Profile> visible){
        string filter=CountryFilter17(all[0]);
        string text=L.Text(all[0].SourceId.Length>0?"COLLECTION_SUBSCRIPTION":"COLLECTION_MANUAL")+" · "+string.Format(L.Text("PATH_COUNT"),visible.Count);
        if(filter.Length>0)text+=" / "+all.Count+" · "+string.Join(", ",filter.Split(',').Select(c=>c==CollectionProbePlan.UnknownCountryFilter?L.Text("COUNTRY_UNKNOWN"):CountryName(c)));
        return text;
    }
    // One identity for the state badges, footer, and card cancel action.
    Profile? ConnectionOwner17=>state.State switch{
        "connecting"=>connectionAttempt28??activeProfile??Selected,
        "connected" or "disconnecting"=>activeProfile??connectionAttempt28??Selected,
        _=>null
    };
    /// <summary>Country section in a collection menu; "unknown" is its own bucket and is never merged.</summary>
    void CountryMenu(ContextMenu menu,List<Profile> members)
    {
        var counts=members.GroupBy(p=>p.CountryCode).Select(g=>(Code:g.Key,Count:g.Count(),Minimum:g.Select(FreshDirect21).Min()))
            .OrderBy(g=>g.Code.Length==0).ThenBy(g=>CountryName(g.Code),StringComparer.CurrentCulture).ToList();
        string key=CollectionKey(members[0]),filter=CountryFilter17(key);
        if(counts.Count<2&&filter.Length==0)return;
        MenuHeading(menu,"COUNTRY_FILTER");
        var all=MenuAction("COUNTRY_ALL",()=>SetCountryFilter(key,""));all.IsChecked=filter.Length==0;menu.Items.Add(all);
        var chosen=filter.Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var (code,count,minimum) in counts){
            string target=code.Length==0?CollectionProbePlan.UnknownCountryFilter:code;
            var item=MenuAction(code.Length==0?"COUNTRY_UNKNOWN":code,()=>{
                var next=CountryFilter17(key).Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if(!next.Add(target))next.Remove(target);
                SetCountryFilter(key,string.Join(",",next.Order(StringComparer.Ordinal)));
            });
            string label=(code.Length>0?CountryName(code):L.Text("COUNTRY_UNKNOWN"))+" · "+count+(minimum.HasValue?" · "+L.Text("QUICK_PING")+" "+minimum+" ms":"");
            item.Header=CountryTag.Knows(code)
                ? new CountryMenuHeader(code,label) { Content=WithCountryFlag(code,new TextBlock { Text=label,VerticalAlignment=VerticalAlignment.Center }),Focusable=false }
                : label;
            System.Windows.Automation.AutomationProperties.SetName(item,label);
            item.Tag=target;item.IsChecked=chosen.Contains(target);menu.Items.Add(item);
        }
    }
    void Rename(List<Profile> members)    {
        if (busy || state.State == "connected") return;
        var d = Dialog("RENAME", 500, 330); var c = new StackPanel { Margin = new(24) }; var input = new TextBox { Text = members[0].CollectionName }; c.Children.Add(OutlinedField("COLLECTION_NAME",input));
        c.Children.Add(Button("SAVE", () => { if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 120) return; var prior = members.Select(p => p.CollectionName).ToArray(); for (int i = 0; i < members.Count; i++) members[i].CollectionName = input.Text.Trim(); try { Save(); } catch { for (int i = 0; i < members.Count; i++) members[i].CollectionName = prior[i]; throw; } d.DialogResult = true; BuildCards(); }, true)); d.Content = c; d.ShowDialog();
    }
    void DeleteCollection(List<Profile> members)
    {
        if (busy || state.State == "connected" || !Confirm(L.Text("DELETE_COLLECTION_CONFIRM"))) return;
        DeleteSavedCollection(members);
        BuildCards();
    }
    void ExportProfiles(IEnumerable<Profile> profiles)
    {
        try
        {
            var list = profiles.ToList(); if (list.Count == 0) return;
            // Exact original text, and never export a sharing-disabled native profile.
            if (list.Any(p => (p.Raw.StartsWith("rovunet://") || p.Raw.StartsWith("slipnet://")) && Importer.Fields(p.Raw)[34] != "1")) throw new SafeError("SHARING_DISABLED");
            if (!Confirm(L.Text("EXPORT_SECRET_CONFIRM"))) return;
            var save = new SaveFileDialog { FileName = "Rovunet-configs.json", Filter = "JSON|*.json" }; if (save.ShowDialog(this) != true) return;
            // Feed v1 preserves native v33 choices, restrictions and credential envelope verbatim.
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(new { version = 1, items = list.Select(p => new { id = p.Id, link = p.Raw }) }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) { lastError = e is SafeError s ? s.Code : "SAVE_FAILED"; SetState(state); }
    }
    void CollectionTestDialog(List<Profile>? profiles = null, int attempts = 1,bool collectionScope=true) => StartCollectionTest(profiles,attempts,false,collectionScope);
    void DnsDialog()
    {
        var d = Dialog("DNS_CHECK", 580, 470); var c = new StackPanel { Margin = new(24) }; c.Children.Add(Text(L.Text("DNS_HINT"), 14, Muted));
        var address = new TextBox { Text = "1.1.1.1", FlowDirection = FlowDirection.LeftToRight }; c.Children.Add(OutlinedField("SCAN_SORT_ADDRESS",address)); var tcp = new CheckBox { Content = L.Text("TCP_ONLY"), IsChecked = true }; c.Children.Add(tcp); var result = Text("", 14); c.Children.Add(result);
        CancellationTokenSource? stop = null; bool active = false, closePending = false; var actions = new WrapPanel(); var start = Button("START_TEST", () => { }, true); var cancel = Button("STOP_TEST", () => stop?.Cancel()); cancel.IsEnabled = false; actions.Children.Add(start); actions.Children.Add(cancel); c.Children.Add(actions);
        d.Closing += (_, e) => { if (active) { e.Cancel = true; closePending = true; stop?.Cancel(); } };
        start.Click += async (_, _) =>
        {
            if (active) return; if (!IPAddress.TryParse(address.Text.Trim(), out var ip)) { result.Text = L.Text("DNS_IP_REQUIRED"); return; }
            active = true; address.IsEnabled = tcp.IsEnabled = start.IsEnabled = false; cancel.IsEnabled = true; stop = new(TimeSpan.FromSeconds(5));
            try
            {
                byte[] query = [0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 7, 101, 120, 97, 109, 112, 108, 101, 3, 99, 111, 109, 0, 0, 1, 0, 1]; RandomNumberGenerator.Fill(query.AsSpan(0, 2)); byte[] response;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                if (tcp.IsChecked == true)
                {
                    using var socket = new TcpClient(ip.AddressFamily); await socket.ConnectAsync(ip, 53, stop.Token); using var stream = socket.GetStream(); byte[] frame = [(byte)(query.Length >> 8), (byte)query.Length]; await stream.WriteAsync(frame, stop.Token); await stream.WriteAsync(query, stop.Token); await stream.ReadExactlyAsync(frame, stop.Token); int size = frame[0] * 256 + frame[1]; if (size is < 12 or > 4096) throw new SafeError("DNS_FAILED"); response = new byte[size]; await stream.ReadExactlyAsync(response, stop.Token);
                }
                else { using var socket = new UdpClient(ip.AddressFamily); socket.Connect(ip, 53); await socket.SendAsync(query, stop.Token); response = (await socket.ReceiveAsync(stop.Token)).Buffer; }
                if (response.Length < 12 || response[0] != query[0] || response[1] != query[1] || (response[2] & 0x80) == 0 || (response[3] & 15) != 0) throw new SafeError("DNS_FAILED");
                result.Text = L.Text("DNS_REPLIED") + " · " + clock.ElapsedMilliseconds + " ms";
            }
            catch { result.Text = L.Text(stop.IsCancellationRequested ? "CANCELLED" : "DNS_FAILED"); }
            finally { stop.Dispose(); stop = null; active = false; address.IsEnabled = tcp.IsEnabled = start.IsEnabled = true; cancel.IsEnabled = false; if (closePending) d.Close(); }
        };
        d.Content = c; d.ShowDialog();
    }
}
