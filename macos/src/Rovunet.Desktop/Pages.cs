using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    StackPanel Page()=>new(){Margin=new(18,8,18,20),Spacing=10};
    TextBox Field(Panel body,string key,string value="",bool multi=false,bool secret=false)
    {
        var stack=new StackPanel{Spacing=4};stack.Children.Add(Label(L.Text(key),13,"Muted"));var input=new TextBox{Text=value,MinHeight=multi?110:48,MaxHeight=multi?240:double.PositiveInfinity,AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,FlowDirection=FlowDirection.LeftToRight,PasswordChar=secret?'●':'\0',Foreground=Tone("Ink"),Background=Tone("Card"),BorderBrush=Tone("Outline"),Padding=new(12,10)};stack.Children.Add(input);body.Children.Add(stack);return input;
    }
    ComboBox Choice(Panel body,string key,string[] values,string selected)
    {
        var row=new StackPanel{Spacing=4};row.Children.Add(Label(L.Text(key),13,"Muted"));var input=new ComboBox{ItemsSource=values,SelectedItem=selected,MinHeight=44,HorizontalAlignment=HorizontalAlignment.Stretch};row.Children.Add(input);body.Children.Add(row);return input;
    }
    async Task Guard(Func<Task> task,bool persistDiagnostics=true){try{await task();}catch(Exception e){ShowError(e,persistDiagnostics);}}
    sealed class SearchPage(TextBox input,Action refresh)
    {
        public TextBox Input {get;}=input;
        public Action Refresh {get;}=refresh;
        public string AppliedQuery {get;set;}="";
        public bool Pending=>!string.IsNullOrWhiteSpace(Input.Text)&&Input.Text.Trim()!=AppliedQuery;
    }
    Button? searchAction;
    void UpdateSearchAction()
    {
        if(searchAction==null)return;
        var search=route=="SEARCH"?currentBody?.Tag as SearchPage:null;
        if(route=="SEARCH"&&internalBack!=null)internalBack.IsVisible=search?.Pending==true;
        string key=search==null?"SEARCH":search.Pending?"MAC_SEARCH_RUN":"CLOSE";
        string geometry=search==null?Icons.PathFor("SEARCH"):search.Pending?"M20,4 V12 H4 M10,6 L4,12 L10,18":"M5,5 L19,19 M19,5 L5,19";
        if(searchAction.Content is Avalonia.Controls.Shapes.Path icon)icon.Data=Geometry.Parse(geometry);
        Avalonia.Automation.AutomationProperties.SetName(searchAction,L.Text(key));
        ToolTip.SetTip(searchAction,L.Text(key));
    }
    void ActivateSearch()
    {
        if(route!="SEARCH"||currentBody?.Tag is not SearchPage search){ShowSearch();return;}
        if(!search.Pending){Back();return;}
        search.AppliedQuery=search.Input.Text!.Trim();
        search.Refresh();UpdateSearchAction();
    }
    void ShowSearch()
    {
        if(route=="SEARCH"){ActivateSearch();return;}
        var panel=Page();var input=Field(panel,"SEARCH");input.Name="ProfileSearch";
        var found=new StackPanel{Spacing=8,Name="SearchResults"};panel.Children.Add(found);
        SearchPage? search=null;
        void Find(){
            found.Children.Clear();string term=search?.AppliedQuery??"";
            foreach(var p in data.Profiles.Where(p=>p.Name.Contains(term,StringComparison.CurrentCultureIgnoreCase)||p.Protocol.Contains(term,StringComparison.OrdinalIgnoreCase)||CountryChipText(CountryOf(p)).Contains(term,StringComparison.CurrentCultureIgnoreCase)))
                found.Children.Add(BuildPathCard(p));
        }
        search=new(input,Find);panel.Tag=search;
        input.TextChanged+=(_,_)=>{
            if(string.IsNullOrWhiteSpace(input.Text)&&search.AppliedQuery.Length>0){search.AppliedQuery="";Find();}
            UpdateSearchAction();
        };
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){if(search.Pending)ActivateSearch();e.Handled=true;}};
        Find();Navigate("SEARCH",panel);input.Focus();
    }
    void ShowAddHub()
    {
        if(addAnchor==null||currentBody!=null)return;if(addFlyout?.IsOpen==true){addFlyout.Hide();return;}
        var panel=new StackPanel{MinWidth=290,Margin=new(6)};foreach(var (key,action) in new (string,Action)[]{("ADD_LINK_FILE",()=>ShowImport()),("ADD_SUBSCRIPTION",()=>ShowSubscription()),("ADD_MANUAL",ShowManual),("PUBLIC_SOURCES",ShowPublic)})panel.Children.Add(NavButton(key,()=>{addFlyout?.Hide();action();}));
        addFlyout=new Flyout{Content=Card(panel,20),Placement=PlacementMode.TopEdgeAlignedRight};addFlyout.ShowAt(addAnchor);
    }
    void ShowGeneral(){var p=Page();foreach(var (key,action) in new (string,Action)[]{("SETTINGS",ShowSettings),("CONNECTION_DETAILS",ShowConnectionDetails),("MANAGE_COLLECTIONS",ShowManagement),("BACKUP_EXPORT",ShowBackup),("DIAGNOSTICS",ShowDiagnostics),("EXIT",()=>_=Exit())})p.Children.Add(Card(NavButton(key,action)));Navigate("SECTION_GENERAL",p);}
    void ShowSettings()
    {
        var panel=Page();
        StackPanel Section(string key){panel.Children.Add(Label(L.Text(key),15,"Accent"));var body=new StackPanel{Spacing=8};panel.Children.Add(Card(body));return body;}
        var connection=Section("SECTION_CONNECTION");connection.Children.Add(ActionButton("LOCAL_PROXY_APPS",ShowAppProxy));var proxy=new CheckBox{Content=L.Text("SYSTEM_PROXY"),IsChecked=data.SystemProxy,MinHeight=44};connection.Children.Add(proxy);connection.Children.Add(Label(L.Text("MAC_SYSTEM_PROXY_HINT"),12,"Muted"));
        var tun=new CheckBox{Content=L.Text("MAC_TUN_ENABLE"),IsChecked=data.SystemTun,MinHeight=44,Name="SystemTunOption"};connection.Children.Add(tun);connection.Children.Add(Label(L.Text("MAC_TUN_HINT"),12,"Muted"));connection.Children.Add(ActionButton("MAC_TUN_INSTALL",()=>_=Guard(InstallTunHelper)));proxy.IsEnabled=!data.SystemTun;
        var killSwitch=new CheckBox{Content=L.Text("MAC_TUN_KILL_SWITCH"),IsChecked=data.TunKillSwitch,MinHeight=44,Name="TunKillSwitchOption"};
        var bypass=new CheckBox{Content=L.Text("MAC_TUN_BYPASS_LAN"),IsChecked=data.BypassLan,MinHeight=44,Name="TunBypassLanOption"};
        var dnsProtection=new CheckBox{Content=L.Text("MAC_TUN_DNS_PROTECTION"),IsChecked=data.DnsLeakProtection,MinHeight=44,Name="TunDnsProtectionOption"};
        connection.Children.Add(killSwitch);connection.Children.Add(Label(L.Text("MAC_TUN_KILL_SWITCH_HINT"),12,"Muted"));
        connection.Children.Add(bypass);connection.Children.Add(Label(L.Text("MAC_TUN_BYPASS_LAN_HINT"),12,"Muted"));
        connection.Children.Add(dnsProtection);connection.Children.Add(Label(L.Text("MAC_TUN_DNS_PROTECTION_HINT"),12,"Muted"));
        var split=Field(connection,"MAC_TUN_SPLIT_APPS",string.Join('\n',data.SplitTunnelApps),multi:true);split.Name="TunSplitAppsField";connection.Children.Add(Label(L.Text("MAC_TUN_SPLIT_HINT"),12,"Muted"));
        connection.Children.Add(ActionButton("MAC_TUN_KILL_SWITCH_RECOVER",()=>_=Guard(SystemTunLease.Recover)));
        void TunGates(){bool on=tun.IsChecked==true;killSwitch.IsEnabled=on;bypass.IsEnabled=on;dnsProtection.IsEnabled=on;split.IsEnabled=on;}
        TunGates();
        tun.IsCheckedChanged+=(_,_)=>{try{RequireIdle();Commit(d=>d.SystemTun=tun.IsChecked==true);proxy.IsEnabled=!data.SystemTun;TunGates();UpdateStatus();}catch(Exception e){tun.IsChecked=data.SystemTun;Display(e);}};
        killSwitch.IsCheckedChanged+=(_,_)=>{try{RequireIdle();bool on=killSwitch.IsChecked==true;if(on&&data.SplitTunnelApps.Count>0)throw new SafeError("SPLIT_TUNNEL_KILL_SWITCH");if(on&&!data.DnsLeakProtection)dnsProtection.IsChecked=true;Commit(d=>d.TunKillSwitch=on);}catch(Exception e){killSwitch.IsChecked=data.TunKillSwitch;Display(e);}};
        bypass.IsCheckedChanged+=(_,_)=>{try{RequireIdle();Commit(d=>d.BypassLan=bypass.IsChecked==true);}catch(Exception e){bypass.IsChecked=data.BypassLan;Display(e);}};
        dnsProtection.IsCheckedChanged+=(_,_)=>{try{RequireIdle();bool on=dnsProtection.IsChecked==true;if(!on)killSwitch.IsChecked=false;Commit(d=>{d.DnsLeakProtection=on;if(!on)d.TunKillSwitch=false;});}catch(Exception e){dnsProtection.IsChecked=data.DnsLeakProtection;Display(e);}};
        proxy.IsCheckedChanged+=(_,_)=>{try{RequireIdle();Commit(d=>d.SystemProxy=proxy.IsChecked==true);UpdateStatus();}catch(Exception e){proxy.IsChecked=data.SystemProxy;Display(e);}};
        var http=Field(connection,"LOCAL_HTTP_PORT",data.LocalHttpPort.ToString());var socks=Field(connection,"LOCAL_SOCKS_PORT",data.LocalSocksPort.ToString());

        var close=new CheckBox{Content=L.Text("CLOSE_TO_TRAY"),IsChecked=data.CloseToTray};close.IsCheckedChanged+=(_,_)=>{try{Commit(d=>d.CloseToTray=close.IsChecked==true);}catch(Exception e){Display(e);}};connection.Children.Add(close);
        if(!fixture&&MacLoginItem.Enabled is {} enabled){
            var login=new CheckBox{Name="MacLoginItem",Content=L.Text("MAC_OPEN_AT_LOGIN"),IsChecked=enabled};
            void SyncLogin(object? sender,EventArgs e){
                login.IsChecked=MacLoginItem.Enabled==true;
            }
            // Programmatic status changes must never register the app.
            login.Click+=(_,_)=>{
                if(!MacLoginItem.Set(login.IsChecked==true))login.IsChecked=MacLoginItem.Enabled==true;
            };
            login.AttachedToVisualTree+=(_,_)=>{Activated+=SyncLogin;SyncLogin(null,EventArgs.Empty);};
            login.DetachedFromVisualTree+=(_,_)=>Activated-=SyncLogin;
            connection.Children.Add(login);
        }
        var sleep=Field(connection,"SLEEP_TIMER",data.SleepTimerMinutes.ToString());connection.Children.Add(Label(L.Text("SLEEP_TIMER_HINT"),12,"Muted"));
        var access=Section("KEYCHAIN_PERMISSION_TITLE");access.Children.Add(Label(L.Text("KEYCHAIN_PERMISSION_HINT"),12,"Muted"));access.Children.Add(ActionButton("MAC_OPEN_KEYCHAIN",()=>{if(!OperatingSystem.IsMacOS())throw new SafeError("MACOS_REQUIRED");Process.Start(new ProcessStartInfo("/usr/bin/open"){UseShellExecute=false,ArgumentList={"-b","com.apple.keychainaccess"}});}));
        var dns=Section("DNS_SETTINGS");dns.Children.Add(ActionButton("FIND_DNS",()=>ShowScanner(Selected)));dns.Children.Add(ActionButton("GLOBAL_RESOLVER_TITLE",()=>ShowResolverPreferences(false)));dns.Children.Add(ActionButton("DNS_POOL_TITLE",()=>ShowResolverPreferences(true)));
        var probe=Section("SECTION_PROBE");var target=Field(probe,"LATENCY_URL",data.ProbeUrl);
        var live=new CheckBox{Content=L.Text("LIVE_LATENCY"),IsChecked=data.LiveLatency};live.IsCheckedChanged+=(_,_)=>{try{if(live.IsChecked!=true)liveSample?.Cancel();Commit(d=>d.LiveLatency=live.IsChecked==true);}catch(Exception e){Display(e);}};probe.Children.Add(live);
        var fallback=new CheckBox{Content=L.Text("PROBE_FALLBACKS"),IsChecked=data.ProbeFallbacks};fallback.IsCheckedChanged+=(_,_)=>{try{Commit(d=>d.ProbeFallbacks=fallback.IsChecked==true);}catch(Exception e){Display(e);}};probe.Children.Add(fallback);
        var appearance=Section("SECTION_APPEARANCE");var themes=new WrapPanel();foreach(var (value,key) in new[]{("system","SYSTEM_THEME"),("light","LIGHT_THEME"),("dark","DARK_THEME"),("amoled","AMOLED_THEME")})themes.Children.Add(ActionButton(key,()=>{Commit(d=>d.Theme=value);Back();ShowSettings();},data.Theme==value));appearance.Children.Add(themes);
        var reduce=new CheckBox{Content=L.Text("MAC_REDUCE_MOTION"),IsChecked=data.ReducedMotion,Name="ReducedMotionOption",MinHeight=44};reduce.IsCheckedChanged+=(_,_)=>{try{Commit(d=>d.ReducedMotion=reduce.IsChecked==true);}catch(Exception e){reduce.IsChecked=data.ReducedMotion;Display(e);}};appearance.Children.Add(reduce);
        var languages=new WrapPanel();foreach(var option in L.Options){var b=ActionButton(option.Code,()=>{Commit(d=>d.Language=option.Code);Back();ShowSettings();});b.Content=option.Name;languages.Children.Add(b);}appearance.Children.Add(languages);
        var diagnostics=Section("SECTION_DIAGNOSTICS");diagnostics.Children.Add(ActionButton("DIAGNOSTICS",ShowDiagnostics));var recovery=Section("SECTION_RECOVERY");recovery.Children.Add(Label(L.Text("MAC_PROXY_RECOVERY_HINT"),13,"Muted"));recovery.Children.Add(ActionButton("RECOVER",()=>_=Guard(RecoverSystemProxy)));panel.Children.Add(ActionButton("SAVE",()=>{
            if(!int.TryParse(http.Text,out int hp)||hp is <0 or >65535||!int.TryParse(socks.Text,out int sp)||sp is <0 or >65535||hp!=0&&hp==sp)throw new SafeError("LOCAL_PROXY_PORT_INVALID");
            if(!int.TryParse(sleep.Text,out int minutes)||!SleepTimerSession.ValidMinutes(minutes))throw new SafeError("INVALID_IMPORT");
            string uri=SubscriptionUrls.Validate(target.Text??"").AbsoluteUri;
            var splitApps=SplitApps.Parse(split.Text??"");
            if(splitApps.Length>0&&killSwitch.IsChecked==true)throw new SafeError("SPLIT_TUNNEL_KILL_SWITCH");
            if(hp!=data.LocalHttpPort||sp!=data.LocalSocksPort)RequireIdle();
            Commit(d=>{d.LocalHttpPort=hp;d.LocalSocksPort=sp;d.SleepTimerMinutes=minutes;d.ProbeUrl=uri;d.SplitTunnelApps=splitApps.ToList();d.TunKillSwitch=killSwitch.IsChecked==true;d.BypassLan=bypass.IsChecked==true;d.DnsLeakProtection=dnsProtection.IsChecked==true;});message=L.Text("SETTINGS_SAVED");Back();
        },true));Navigate("SETTINGS",panel);
    }
    void ShowConnectionDetails()
    {
        var panel=Page();panel.Children.Add(Label(L.Text(state.TunActive?"MAC_TUN_ACTIVE":state.State=="connected"&&data.SystemProxy?"MAC_SYSTEM_PROXY_ACTIVE":"MAC_LOCAL_PROXY_ONLY"),14,"Muted"));
        foreach(var (label,value) in new[]{("HTTP",state.HttpPort>0?"127.0.0.1:"+state.HttpPort:"—"),("SOCKS5",state.SocksPort>0?"127.0.0.1:"+state.SocksPort:"—")}){panel.Children.Add(Label(label,12,"Muted",true));panel.Children.Add(Label(value,16,"Ink",true));panel.Children.Add(ActionButton("COPY",()=>_=Guard(async()=>{if(Clipboard!=null&&value!="—")await Clipboard.SetTextAsync(value); })));}
        panel.Children.Add(ActionButton("LOCAL_PROXY_APPS",ShowAppProxy));var active=data.Profiles.FirstOrDefault(p=>p.Id==activeId);panel.Children.Add(Label(L.Text("ACTIVE_PATH")+": "+(active?.Name??"—"),16));panel.Children.Add(Label(L.Text("PROTOCOL")+": "+(active?.Protocol??"—"),14,"Muted",true));if(active!=null&&data.DonationPaths.ContainsKey(active.Id)){
            var group=SharedGroups(data.Profiles.Where(p=>p.SourceId==active.SourceId)).Single(g=>g.Routes.Contains(active));
            panel.Children.Add(Card(GroupUsage(group,false)));
        }
        panel.Children.Add(Label(L.Text(ConnectionDetailKey()),14));panel.Children.Add(ActionButton("VERIFY_HTTPS",()=>_=Guard(Probe),true));Navigate("CONNECTION_DETAILS",panel);
    }
    static void SetActionText(Button button,string key){button.Content=L.Text(key);Avalonia.Automation.AutomationProperties.SetName(button,L.Text(key));}
    void ShowImport(string initial="")
    {
        var panel=Page();var raw=Field(panel,"IMPORT",initial,true);var password=Field(panel,"MAC_BUNDLE_PASSWORD","",secret:true);panel.Children.Add(ActionButton("PASTE",()=>_=Guard(async()=>{if(Clipboard!=null)raw.Text=await Clipboard.TryGetTextAsync()??"";})));panel.Children.Add(ActionButton("IMPORT_FILE",()=>_=OpenFile()));panel.Children.Add(ActionButton("IMPORT_QR",()=>_=ReadQr()));
        var preview=new StackPanel{Spacing=6};panel.Children.Add(preview);List<Profile>? batch=null;ImportReview? reviewed=null;Button? save=null,apply=null,reviewButton=null;var accept=new CheckBox{Content=L.Text("MAC_IMPORT_ACCEPT_PARTIAL"),IsVisible=false,MinHeight=44};panel.Children.Add(accept);
        void RefreshImport(){bool ready=batch?.Count>0&&(reviewed?.RequiresConsent==false||accept.IsChecked==true);if(save!=null)save.IsEnabled=ready;if(apply!=null){apply.IsEnabled=ready;apply.IsVisible=batch?.Count>0;}if(reviewButton!=null)SetActionText(reviewButton,batch==null?"REVIEW_IMPORT":"MAC_IMPORT_REVIEW_AGAIN");}
        accept.PropertyChanged+=(_,e)=>{if(e.Property==CheckBox.IsCheckedProperty)RefreshImport();};
        raw.TextChanged+=(_,_)=>{batch=null;reviewed=null;accept.IsVisible=false;accept.IsChecked=false;preview.Children.Clear();RefreshImport();};
        reviewButton=ActionButton("REVIEW_IMPORT",()=>_=Guard(async()=>{
            batch=null;reviewed=null;accept.IsChecked=false;RefreshImport();string input=raw.Text??"";if(SubscriptionInput.Address(input) is {} subscription){ShowSubscription(subscription);return;}if(MacBundleCodec.IsBundle(input)){var opened=await Task.Run(()=>MacBundleCodec.Open(input,password.Text??""));if(opened.Rejected>0)throw new SafeError("INVALID_IMPORT");batch=opened.Profiles;reviewed=opened;}else{reviewed=ImportReview.Read(input,reviewTlsRequests:true);batch=reviewed.Profiles;}
            RenderImportReview(preview,reviewed);accept.Content=L.Text(reviewed.TlsAdjustedCount>0?"MAC_TLS_IMPORT_CONSENT":"MAC_IMPORT_ACCEPT_PARTIAL");accept.IsVisible=reviewed.RequiresConsent&&batch.Count>0;RefreshImport();
        }),true);reviewButton.Name="ImportPreview";panel.Children.Add(reviewButton);
        void ApplyImport(){RequireIdle();if(batch==null||batch.Count==0)throw new SafeError("NO_SUPPORTED_IMPORT");if(reviewed?.RequiresConsent==true&&accept.IsChecked!=true)throw new SafeError("MAC_IMPORT_REVIEW_REQUIRED");var accepted=batch;Commit(d=>{foreach(var p in accepted){if(!d.Profiles.Any(old=>old.Raw==p.Raw))d.Profiles.Add(p);}});message=L.Text("MAC_IMPORT_APPLIED");messageTone="Green";GoHome();}
        save=ActionButton("SAVE",ApplyImport,true);panel.Children.Add(save);apply=ActionButton("MAC_IMPORT_APPLY_HOME",ApplyImport,true);apply.Name="ImportApply";panel.Children.Add(apply);RefreshImport();Navigate("IMPORT",panel);
    }
    async Task OpenFile()
    {
        await Guard(async()=>{var files=await StorageProvider.OpenFilePickerAsync(new(){Title=L.Text("IMPORT"),AllowMultiple=false,FileTypeFilter=[new("Rovunet"){Patterns=["*.txt","*.json","*.conf","*.ovpn"]}]});if(files.Count==0)return;await using var stream=await files[0].OpenReadAsync();string text=await ReadText(stream);ShowImport(text);});
    }
    static async Task<string> ReadText(Stream input)
    {
        using var buffer=new MemoryStream();byte[] bytes=new byte[8192];int n;while((n=await input.ReadAsync(bytes))>0){if(buffer.Length+n>Importer.MaxBytes)throw new SafeError("IMPORT_TOO_LARGE");buffer.Write(bytes,0,n);}return new UTF8Encoding(false,true).GetString(buffer.ToArray());
    }
    async Task ReadQr()
    {
        await Guard(async()=>{
            var files=await StorageProvider.OpenFilePickerAsync(new(){Title=L.Text("IMPORT_QR"),AllowMultiple=false,FileTypeFilter=[FilePickerFileTypes.ImageAll]});if(files.Count==0)return;
            await using var stream=await files[0].OpenReadAsync();using var codec=SkiaSharp.SKCodec.Create(stream);if(codec==null||codec.Info.Width>4096||codec.Info.Height>4096)throw new SafeError("INVALID_IMPORT");
            using var bitmap=SkiaSharp.SKBitmap.Decode(codec,new SkiaSharp.SKImageInfo(codec.Info.Width,codec.Info.Height,SkiaSharp.SKColorType.Bgra8888));if(bitmap==null)throw new SafeError("INVALID_IMPORT");
            var source=new ZXing.RGBLuminanceSource(bitmap.Bytes,bitmap.Width,bitmap.Height,ZXing.RGBLuminanceSource.BitmapFormat.BGRA32);var result=new ZXing.BarcodeReaderGeneric{Options=new(){PossibleFormats=[ZXing.BarcodeFormat.QR_CODE],TryHarder=true}}.Decode(source);if(result==null)throw new SafeError("INVALID_IMPORT");ShowImport(result.Text);
        });
    }
    void ShowSubscription(string url="",string name="")=>SubscriptionEditor(url,name,null);
    void SubscriptionEditor(string url,string name,string? editing)
    {
        var panel=Page();bool known=PublicFeed.IsKnown(url);var sourceHint=Label(known?PublicFeed.DisplayName(url):"",16,"Accent");sourceHint.Name="PublicSourceIdentity";sourceHint.IsVisible=known;panel.Children.Add(sourceHint);
        var title=Field(panel,"COLLECTION_NAME",known&&name.Length==0?PublicFeed.DisplayName(url):name);
        var address=known?new TextBox{Text=url}:Field(panel,"SUBSCRIPTION_URL",url);var preview=new StackPanel{Spacing=6};panel.Children.Add(preview);
        var accept=new CheckBox{Content=L.Text("MAC_IMPORT_ACCEPT_PARTIAL"),IsVisible=false,MinHeight=44};panel.Children.Add(accept);
        (Uri Uri,ImportReview Review,string Name,SubscriptionUsage20? Usage,string Provider,SubscriptionClient.Payload? Status,SubscriptionPlan Plan)? draft=null;
        int revision=0;CancellationTokenSource? pending=null;Button? save=null,apply=null,reviewButton=null;
        void RefreshImport(){bool ready=!busy&&draft!=null&&(!draft.Value.Review.RequiresConsent||accept.IsChecked==true);if(save!=null)save.IsEnabled=ready;if(apply!=null){apply.IsEnabled=ready;apply.IsVisible=draft!=null;}if(reviewButton!=null){reviewButton.IsEnabled=!busy;SetActionText(reviewButton,busy&&pending!=null?"MAC_IMPORT_LOADING":draft!=null?"MAC_IMPORT_REVIEW_AGAIN":"REVIEW_IMPORT");}}
        accept.PropertyChanged+=(_,e)=>{if(e.Property==CheckBox.IsCheckedProperty)RefreshImport();};
        void Invalidate(){revision++;pending?.Cancel();draft=null;accept.IsChecked=false;accept.IsVisible=false;preview.Children.Clear();RefreshImport();}
        address.TextChanged+=(_,_)=>{Invalidate();bool managed=PublicFeed.IsKnown(address.Text??"");sourceHint.Text=PublicFeed.DisplayName(address.Text??"");sourceHint.IsVisible=managed;if(address.Parent is Control row)row.IsVisible=!managed;};title.TextChanged+=(_,_)=>Invalidate();
        reviewButton=ActionButton("REVIEW_IMPORT",()=>_=Guard(async()=>{
            if(busy)return;Invalidate();busy=true;
            int expectedRevision=revision;string enteredName=title.Text??"";string enteredUrl=address.Text??"";
            using var cancellation=new CancellationTokenSource();pending=cancellation;subscriptionPreviewStop=cancellation;RefreshImport();
            try{
                var uri=SubscriptionUrls.Validate(enteredUrl);
                if(PublicFeed.Retired(uri.AbsoluteUri))throw new SafeError("SOURCE_CHANGED");
                var payload=PublicFeed.IsKnown(uri.AbsoluteUri)?await PublicFeed.Fetch(uri.AbsoluteUri,cancellation.Token,state.HttpPort,subscriptionFetcher):await subscriptionFetcher(uri,state.HttpPort,cancellation.Token);
                if(cancellation.IsCancellationRequested||expectedRevision!=revision||route!="ADD_SUBSCRIPTION")return;
                var review=ReadSnapshot(uri,payload);RenderImportReview(preview,review,false);if(review.Profiles.Count==0)return;
                var usage=SubscriptionUsage20.Parse(payload.UserInfo,payload.Body,payload.Date);
                string provider=SubscriptionInput.ProviderName(payload.Title);if(provider.Length==0)provider=ProviderTitle(payload.Body);
                _=SubscriptionMerge.Apply(data,uri,review.Profiles,enteredName,usage,provider);
                var status=await ReadPanelStatus(uri,cancellation.Token);
                if(cancellation.IsCancellationRequested||expectedRevision!=revision||route!="ADD_SUBSCRIPTION")return;
                accept.Content=L.Text(review.TlsAdjustedCount>0?"MAC_TLS_IMPORT_CONSENT":"MAC_IMPORT_ACCEPT_PARTIAL");draft=(uri,review,enteredName,usage,provider,status,PlanSource(uri,review,enteredName,usage,provider,status,payload,editing));preview.Children.Add(Label(UsageText(usage),13,"Muted",true));accept.IsVisible=review.RequiresConsent;
            }catch(SafeError error)when(cancellation.IsCancellationRequested&&error.Code=="CANCELLED"){}
            catch(OperationCanceledException)when(cancellation.IsCancellationRequested){}
            finally{if(ReferenceEquals(subscriptionPreviewStop,cancellation))subscriptionPreviewStop=null;pending=null;busy=false;RefreshImport();}
        },persistDiagnostics:false),true);reviewButton.Name="SubscriptionPreview";panel.Children.Add(reviewButton);
        async Task ApplyImport(){
            RequireIdle();if(busy)return;
            if(draft is not {} reviewed)throw new SafeError("NO_SUPPORTED_IMPORT");
            if(reviewed.Review.RequiresConsent&&accept.IsChecked!=true)throw new SafeError("MAC_IMPORT_REVIEW_REQUIRED");
            using var cancellation=new CancellationTokenSource();subscriptionPreviewStop=cancellation;busy=true;RefreshImport();
            try{
                if(!await ApplySubscription(reviewed.Plan,cancellation.Token))return;
                message=L.Text("MAC_IMPORT_APPLIED");messageTone="Green";GoHome();
            }finally{if(ReferenceEquals(subscriptionPreviewStop,cancellation))subscriptionPreviewStop=null;busy=false;RefreshImport();}
        }
        save=ActionButton("SAVE",()=>_=Guard(ApplyImport),true);panel.Children.Add(save);apply=ActionButton("MAC_IMPORT_APPLY_HOME",()=>_=Guard(ApplyImport),true);apply.Name="ImportApply";panel.Children.Add(apply);RefreshImport();Navigate("ADD_SUBSCRIPTION",panel);
    }
    static string ProviderTitle(string body)
    {
        foreach(string line in SubscriptionUsage20.DecodeBody(body).Split('\n'))if(SubscriptionUsage20.MetadataLine(line,out var key,out var value)&&key=="profile-title"){
            if(value.StartsWith("base64:",StringComparison.OrdinalIgnoreCase)){try{value=Importer.Decode(value[7..]);}catch{return "";}}
            return SubscriptionInput.ProviderName(value);
        }return "";
    }
    string SubscriptionUpdateKey(string source)=>subscriptionUpdates.GetValueOrDefault(source,"") switch{"pending"=>"SUBSCRIPTION_UPDATING","success"=>"MAC_SUBSCRIPTION_UPDATE_OK","partial"=>"LAB_PARTIAL","stale"=>"MAC_STATUS_STALE","failed"=>"MAC_SUBSCRIPTION_UPDATE_FAILED","cancelled"=>"MAC_SUBSCRIPTION_UPDATE_CANCELLED",_=>"UPDATE"};
    bool CanUpdateSubscription=>!busy&&updatingSource.Length==0&&collectionStop==null;
    Button SubscriptionUpdateButton(string source)
    {
        string status=subscriptionUpdates.GetValueOrDefault(source,"");
        var button=ActionButton(SubscriptionUpdateKey(source),()=>_=UpdateSubscription(source));button.Name="SubscriptionUpdate";button.MinHeight=32;button.Padding=new(8,4);button.FontSize=12;
        button.IsEnabled=CanUpdateSubscription;
        if(status=="success")button.Foreground=Tone("Green");else if(status is "stale" or "partial")button.Foreground=Tone("Yellow");else if(status=="failed")button.Foreground=Tone("Red");
        return button;
    }
    Task UpdateSubscription(string source)
    {
        if(!CanUpdateSubscription||state.State is "connecting" or "engine-started")return Task.CompletedTask;
        pendingOpenRefresh.Remove(source);
        return Guard(()=>RefreshSource(source,false),persistDiagnostics:false);
    }

    async Task RefreshSource(string source,bool automatic)
    {
        var sub=data.Subscriptions.First(s=>s.Id==source);
        string url=sub.Url;
        bool free=PublicFeed.KeyOf(url)=="rovunet";
        long epoch=networkEpoch,revision=connectionRevision;
        bool onOpen=pendingOpenRefresh.ContainsKey(source);
        using var cancellation=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        void Recheck(){
            cancellation.Token.ThrowIfCancellationRequested();
            if(exiting||!data.Subscriptions.Any(s=>s.Id==source&&s.Url==url)||automatic&&(!CanRefreshInBackground()||epoch!=networkEpoch||revision!=connectionRevision||
                (onOpen?data.SkipRefreshOnOpen.Contains(source):!data.ScheduledSources.Contains(source))))
                throw new OperationCanceledException();
        }
        // Foreground actions remain available during startup downloads.
        if(!automatic)busy=true;
        refreshStop=cancellation;updatingSource=source;subscriptionUpdates[source]="pending";
        try{
            BuildCards();
            var uri=SubscriptionUrls.Validate(url);if(PublicFeed.Retired(uri.AbsoluteUri))throw new SafeError("SOURCE_CHANGED");
            SubscriptionClient.Payload payload;
            try{
                payload=PublicFeed.IsKnown(url)?await PublicFeed.Fetch(url,cancellation.Token,state.HttpPort,subscriptionFetcher):await subscriptionFetcher(uri,state.HttpPort,cancellation.Token);
            }catch(SafeError e)when(e.Code=="STATUS_NOT_FOUND"&&MacPanelStatus.StatusUri(uri)!=null&&sub.StatusBody.Length>0){
                // A stopped panel account can retain only its status alias. A 404
                // alone, an unbound identity or a temporary hold proves nothing.
                var terminal=await ReadPanelStatus(uri,cancellation.Token);
                Recheck();
                if(TerminalReason(uri,terminal,null)==null)throw;
                var stopPlan=PrepareSubscription(uri,new ImportReview(),sub.Name,null,"",terminal);
                if(!await ApplySubscription(stopPlan,cancellation.Token))throw;
                subscriptionUpdates[source]="success";
                return;
            }
            Recheck();
            var review=automatic?await Task.Run(()=>ReadSnapshot(uri,payload),cancellation.Token):ReadSnapshot(uri,payload);
            Recheck();
            RecordImportReview(review);
            if(review.RequiresConsent&&PublicFeed.KeyOf(url) is "mahsa" or "anonymous"){
                // Only parse original, unadjusted rows here. A mixed response
                // cannot silently grant an insecure TLS exception.
                var strict=await Task.Run(()=>ImportReview.Read(payload.Body),cancellation.Token);
                Recheck();
                if(strict.Profiles.Count==0)throw new SafeError("LAB_PARTIAL");
                if(!automatic&&!await Confirm(ImportReviewSummary(strict)+"\n\n"+L.Text("MAC_IMPORT_ACCEPT_PARTIAL"),cancellation.Token)){
                    subscriptionUpdates[source]="cancelled";return;
                }
                Recheck();
                int added=AddPublicPaths(data.Subscriptions.Single(s=>s.Id==source),payload,strict);
                subscriptionUpdates[source]="partial";
                if(!automatic){message=L.Text("LAB_PARTIAL")+" · "+string.Format(L.Text("LAB_AGG"),added,0,0);messageTone="Yellow";}
                return;
            }
            if(review.Rejected>0||automatic&&review.RequiresConsent)throw new SafeError("LAB_PARTIAL");
            if(review.RequiresConsent&&!await Confirm(ImportReviewSummary(review)+"\n\n"+L.Text("MAC_IMPORT_ACCEPT_PARTIAL"),cancellation.Token)){subscriptionUpdates[source]="cancelled";return;}
            var status=await ReadPanelStatus(uri,cancellation.Token);
            Recheck();
            string provider=SubscriptionInput.ProviderName(payload.Title);if(provider.Length==0)provider=ProviderTitle(payload.Body);
            var plan=PrepareSubscription(uri,review,data.Subscriptions.Single(s=>s.Id==source).Name,SubscriptionUsage20.Parse(payload.UserInfo,payload.Body,payload.Date),provider,status,payload);
            if(automatic&&!plan.Authoritative)throw new SafeError("LAB_PARTIAL");
            if(!await ApplySubscription(plan,cancellation.Token)){subscriptionUpdates[source]="cancelled";return;}
            bool stale=MacPanelStatus.IsV2Feed(uri)&&status==null;subscriptionUpdates[source]=stale?"stale":"success";
            if(!automatic){message=L.Text(stale?"MAC_STATUS_STALE":"SUBSCRIPTION_UPDATED");messageTone=stale?"Yellow":"Green";}
        }catch(OperationCanceledException){subscriptionUpdates[source]=automatic?"stale":"cancelled";throw;}
        catch{subscriptionUpdates[source]=automatic||free?"stale":"failed";throw;}
        finally{
            if(!automatic)busy=false;
            refreshStop=null;updatingSource="";
            if(!exiting){BuildCards();UpdateStatus();}
            if(pendingRecovery is {} recovery){pendingRecovery=null;if(!exiting&&state.State=="disconnected")BeginAutomatic(recovery.Profile,recovery.Mode);}
        }
    }
    void ShowPublic()
    {
        var p=Page();
        p.Children.Add(FreeRoute(true));
        p.Children.Add(FreeRoute(false));
        var caution=Label(L.Text("PUBLIC_CONSENT"),12,"Muted");
        caution.Margin=new(6,8,6,2);
        p.Children.Add(caution);
        foreach(var preset in PublicFeed.Presets){
            string sourceKey=PublicFeed.KeyOf(preset.Url);
            var sources=data.Subscriptions.Where(subscription=>PublicFeed.KeyOf(subscription.Url)==sourceKey).Select(subscription=>subscription.Id).ToHashSet(StringComparer.Ordinal);
            var paths=sources.Count==0?new List<Profile>():data.Profiles.Where(profile=>sources.Contains(profile.SourceId)).ToList();
            var body=new StackPanel{Spacing=8};
            var import=ActionButton("REVIEW_IMPORT",()=>ShowSubscription(preset.Url,PublicFeed.DisplayName(preset.Url)));
            import.FontSize=12;import.MinHeight=36;import.Padding=new(10,4);import.CornerRadius=new(12);
            body.Children.Add(SourceHeader(PublicFeed.DisplayName(preset.Url),sourceKey,import));
            if(paths.Count>0){
                AddFreeSummary(body,paths,true);
                var countries=paths.GroupBy(CountryOf).Select(group=>(Code:group.Key,Count:group.Count()))
                    .OrderBy(group=>group.Code.Length==0).ThenBy(group=>CountryName(group.Code),StringComparer.CurrentCulture).ToList();
                var chips=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6,FlowDirection=L.Direction};
                chips.Children.Add(SourceChip(sources,"",L.Text("COUNTRY_ALL"),paths.Count));
                foreach(var (code,count) in countries)chips.Children.Add(SourceChip(sources,code.Length==0?UnknownCountry:code,CountryChipText(code),count));
                body.Children.Add(new ScrollViewer{Content=chips,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,Name="SourceCountries"});
                // Fastest measured paths from this source first; unmeasured paths keep their order below.
                var fastest=paths.Select(profile=>(Profile:profile,Measurement:DisplayedMeasurement(profile)))
                    .Where(entry=>entry.Measurement is {} m&&(m.Verified||m.Passes>0))
                    .OrderBy(entry=>entry.Measurement!.ElapsedMs).Take(5).ToArray();
                foreach(var (profile,measurement) in fastest){
                    var pick=ActionButton("SELECT",()=>_=Guard(async()=>{await SelectPath(profile);GoHome();}));
                    pick.Content=Label(profile.Name+" · "+measurement!.ElapsedMs+" ms",14);
                    pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    pick.Name="SourceFastest";
                    body.Children.Add(pick);
                }
            }
            p.Children.Add(Card(body));
        }
        Navigate("PUBLIC_SOURCES",p);
    }

    /// <summary>Country chip on the free-source sheet: filters only this source and returns home.</summary>
    Button SourceChip(IReadOnlySet<string> sources,string code,string label,int count)
    {
        bool selected=sources.All(id=>code==""?!data.CollectionCountryFilters.ContainsKey("sub:"+id):CountryHint.Codes(data.CollectionCountryFilters.GetValueOrDefault("sub:"+id,"")).Contains(code));
        var button=new Button{Content=label+" · "+count,Name="SourceCountryChip",Tag=code,MinHeight=34,Padding=new(12,4),CornerRadius=new(17),FontSize=12,Margin=new(0),FlowDirection=L.Direction};
        button.Foreground=selected?Tone("OnAccent"):Tone("Ink");
        ButtonSurface(button,selected?Tone("Accent"):palette.Glass("Soft"),button.Foreground!);
        button.BorderBrush=selected?Tone("Accent"):Tone("Outline");button.BorderThickness=new(1);
        Avalonia.Automation.AutomationProperties.SetName(button,label);
        Avalonia.Automation.AutomationProperties.SetHelpText(button,label);
        button.Click+=(_,_)=>{SetSourceCountryFilter(sources,code);GoHome();};
        return button;
    }

    void ShowBackup()
    {
        var p=Page();p.Children.Add(ActionButton("EXPORT_ALL",()=>_=ExportProfiles(data.Profiles)));var password=Field(p,"PASSWORD","",secret:true);var confirm=Field(p,"CONFIRM_PASSWORD","",secret:true);p.Children.Add(ActionButton("EXPORT_ENCRYPTED",()=>_=Guard(async()=>{if(password.Text!=confirm.Text||string.IsNullOrEmpty(password.Text))throw new SafeError("BUNDLE_PASSWORD_ERROR");if(!await Confirm(L.Text("EXPORT_SECRET_CONFIRM")))return;string bundle=await Task.Run(()=>MacBundleCodec.Seal(data.Profiles,password.Text));await SaveText(bundle,"Rovunet-encrypted.txt");}),true));Navigate("BACKUP_EXPORT",p);
    }
    static void CheckShare(IEnumerable<Profile> profiles)=>ProfileSharing.Require(profiles);
    async Task ExportProfiles(IEnumerable<Profile> profiles)
    {
        await Guard(async()=>{var items=profiles.ToArray();CheckShare(items);if(!await Confirm(L.Text("EXPORT_SECRET_CONFIRM")))return;string json=ProfileSharing.Document(items);await SaveText(json,"Rovunet-export.json");});
    }
    async Task SaveText(string text,string name)
    {
        var file=await StorageProvider.SaveFilePickerAsync(new(){Title=L.Text("SAVE"),SuggestedFileName=name});if(file==null)return;await using var stream=await file.OpenWriteAsync();if(stream.CanSeek)stream.SetLength(0);await using var writer=new StreamWriter(stream,new UTF8Encoding(false));await writer.WriteAsync(text);
    }
    void ShareQr(List<Profile> profiles)
    {
        _=Guard(async()=>{CheckShare(profiles);if(!await Confirm(L.Text("EXPORT_SECRET_CONFIRM")))return;string text=ProfileSharing.Document(profiles,qr:true);var pixels=new ZXing.BarcodeWriterPixelData{Format=ZXing.BarcodeFormat.QR_CODE,Options=new ZXing.QrCode.QrCodeEncodingOptions{Width=360,Height=360,Margin=2,CharacterSet="UTF-8"}}.Write(text);var bitmap=new WriteableBitmap(new(pixels.Width,pixels.Height),new(96,96),Avalonia.Platform.PixelFormat.Bgra8888,Avalonia.Platform.AlphaFormat.Opaque);using(var locked=bitmap.Lock())Marshal.Copy(pixels.Pixels,0,locked.Address,pixels.Pixels.Length);var panel=Page();panel.Children.Add(new Image{Source=bitmap,Width=300,Height=300});panel.Children.Add(ActionButton("SAVE_PNG",()=>_=Guard(async()=>{var file=await StorageProvider.SaveFilePickerAsync(new(){SuggestedFileName="Rovunet-QR.png"});if(file==null)return;await using var stream=await file.OpenWriteAsync();if(stream.CanSeek)stream.SetLength(0);bitmap.Save(stream, PngBitmapEncoderOptions.Default);})));Navigate("SHARE_QR",panel);});
    }
    void RequireIdle(){if(busy)throw new SafeError("MAC_OPERATION_BUSY");if(state.State is "connected" or "connecting" or "engine-started")throw new SafeError("MAC_DISCONNECT_FIRST");}
    void ShowPending(string key){var p=Page();p.Children.Add(Label(L.Text("MAC_PENDING"),17));p.Children.Add(Label(L.Text("MAC_NOT_TESTED"),13,"Muted"));Navigate(key,p);}
    void ShowHelp(){var p=Page();p.Children.Add(Label(L.Text("SELECT_PATH"),16));p.Children.Add(Label(L.Text("MAC_LOCAL_PROXY_ONLY"),14));p.Children.Add(Label(L.Text("MAC_NOT_TESTED"),14,"Muted"));Navigate("HELP",p);}
    void ShowDiagnostics(){var p=Page();p.Children.Add(Label(L.Text("MAC_DIAGNOSTICS_HINT"),13,"Muted"));string Report()=>SafeDiagnostics.Json(RuntimeInformation.RuntimeIdentifier,state.State,ConnectionVerified(),data.SystemProxy&&!data.SystemTun,state.State=="connected"&&data.SystemProxy&&!data.SystemTun,data.SystemTun,state.TunActive);var output=new TextBox{Text=Report(),IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,FlowDirection=FlowDirection.LeftToRight,FontFamily=L.TechnicalFont,MinHeight=240,MaxHeight=400};p.Children.Add(output);p.Children.Add(ActionButton("COPY",()=>_=Guard(async()=>{output.Text=Report();if(Clipboard!=null)await Clipboard.SetTextAsync(output.Text);})));p.Children.Add(ActionButton("UPDATE",()=>output.Text=Report()));p.Children.Add(ActionButton("SAVE",()=>_=Guard(()=>SaveText(Report(),"Rovunet-diagnostics.json"))));Navigate("DIAGNOSTICS",p);}
}
