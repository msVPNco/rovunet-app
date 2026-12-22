using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Rovunet.Core;
using Rovunet.Platform;
using ShapePath=Avalonia.Controls.Shapes.Path;

namespace Rovunet.Desktop;

public sealed partial class MainWindow : Window
{
    AppState data;
    readonly PrivateStore? store;
    readonly KeychainVault? vault;
    readonly MacProxyAuthorization proxyAuthorization=new();
    readonly bool fixture;
    readonly IResolverChecks resolverChecks;
    readonly Func<Profile,CancellationToken,Task<string>> discoverSlipCertificate;
    readonly Func<Profile,CancellationToken,Task<string>> inspectTlsCertificate;
    Palette palette=null!;
    AgentClient? client;
    AgentReply state=new();
    string activeId="",connectingId="",failedId="",route="HOME",currentMessage="",messageTone="Muted";
    string message {get=>currentMessage;set{currentMessage=value;messageTone="Muted";}}
    bool busy,polling,exiting;
    CancellationTokenSource? liveSample;
    bool storeHealthy=true,servicesStarted,recoveryPending;
    string storageFailure="";
    Button? recoveryAction;
    int navigationRevision;
    CancellationTokenSource? connectStop,scanStop,tunnelScanStop,collectionStop,subscriptionPreviewStop;
    string collectionTestKey="",collectionTestPhase="",updatingSource="";int collectionTestCompleted,collectionTestTotal;
    readonly Dictionary<string,string> subscriptionUpdates=[];
    readonly Func<Uri,int,CancellationToken,Task<SubscriptionClient.Payload>> subscriptionFetcher;
    readonly Func<Profile,bool,CancellationToken,Task<Measurement>>? collectionProbe;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly TrafficSampler sampler=new();
    string measuredTraffic="";
    long connectedTick,lastProbeTick;
    DateTimeOffset lastTick=DateTimeOffset.UtcNow;
    TextBlock statusText=null!,statusDetail=null!,statusTraffic=null!,notice=null!,heroTitle=null!,heroDetail=null!;
    TextBlock wideState=null!,widePath=null!,wideTraffic=null!;
    Border hero=null!,sidebar=null!;
    Border heroSpacer=null!;
    Button heroPower=null!;
    ColumnDefinition heroPowerColumn=null!;
    Border powerRing=null!;
    OverflowMarquee heroDetailLine=null!;
    Grid shell=null!;
    ContentControl host=null!;
    ContentControl headerIdentity=null!;
    StackPanel cards=null!;
    ScrollViewer homeScroll=null!;
    Control? currentBody;
    readonly Stack<(string Route,Control? Body,Vector Offset)> pages=[];
    readonly HashSet<string> freshMeasurements=[],testingProfiles=[];
    TrayIcon? tray;
    NativeMenu? appNativeMenu,windowNativeMenu,fileNativeMenu,trayNativeMenu;
    readonly Dictionary<string,NativeMenuItem> appNativeItems=[],fileNativeItems=[],trayNativeItems=[];
    NativeMenuItem? fileNativeHeading;
    string trayLanguage="",trayState="";
    Button? addAnchor;
    Flyout? addFlyout;
    bool Compact=>(Bounds.Width>0?Bounds.Width:Width)<920;
    Profile? Selected=>data.Profiles.FirstOrDefault(p=>p.Id==data.SelectedId);
    IBrush Tone(string key)=>palette[key];
    public MainWindow(AppState? initial=null,bool uiFixture=false,IResolverChecks? checks=null,Func<Profile,CancellationToken,Task<string>>? certificateDiscovery=null,Func<Uri,Task<bool>>? externalLauncher=null,Func<Uri,int,CancellationToken,Task<SubscriptionClient.Payload>>? subscriptionDownload=null,Func<Profile,bool,CancellationToken,Task<Measurement>>? testProbe=null,Func<Profile,CancellationToken,Task<string>>? certificatePinDiscovery=null)
    {
        inspectTlsCertificate=certificatePinDiscovery??MacTlsPolicy.InspectCertificate;resolverChecks=checks??new MacResolverChecks();discoverSlipCertificate=certificateDiscovery??SlipCertificateDiscovery.Fetch;externalLinkLauncher=externalLauncher;fixture=uiFixture||!OperatingSystem.IsMacOS();data=initial??new();subscriptionFetcher=subscriptionDownload??((uri,port,ct)=>SubscriptionClient.Fetch(uri,port,cancellation:ct));collectionProbe=fixture?testProbe:null;
        if(!fixture){vault=new KeychainVault(()=>PrivateStore.MayInitializeKey(PrivateStore.Root));store=new PrivateStore(PrivateStore.Root,vault);LoadStorage(false);}
        PrepareState();
        Build();SizeChanged+=(_,_)=>UpdateWidth();
        KeyDown+=OnKey;
        Opened+=(_,_)=>{StartServices();ClampToScreen();};
        Closing+=(_,e)=>{if(exiting)return;e.Cancel=true;if(data.CloseToTray&&tray!=null){SaveWindowSize();Hide();}else _=Exit();};
        PropertyChanged+=(_,e)=>{
            if((e.Property==IsVisibleProperty&&!IsVisible)||(e.Property==WindowStateProperty&&WindowState==WindowState.Minimized))
                { if(state.State=="connected"){InvalidateProbeEvidence();RefreshLiveCard(activeId);UpdateStatus();} }
        };
        Closed+=(_,_)=>{liveSample?.Cancel();timer.Stop();updateStop?.Cancel();automaticStop?.Cancel();connectStop?.Cancel();scanStop?.Cancel();tunnelScanStop?.Cancel();collectionStop?.Cancel();client?.Dispose();tray?.Dispose();vault?.Dispose();proxyAuthorization.Dispose();NetworkChange.NetworkAddressChanged-=OnNetworkChange;};
    }
    void LoadStorage(bool interactive)
    {
        try{
            if(interactive)vault!.Unlock();
            else CryptographicOperations.ZeroMemory(vault!.GetOrCreateKey());
            var saved=store!.Load<AppState>();data=saved;storeHealthy=true;storageFailure="";
        }catch(Exception e){
            storeHealthy=false;storageFailure=e is SafeError error?error.Code:"PRIVATE_STORE_FAILED";
            SafeDiagnostics.Error("storage",storageFailure,e);
        }
    }
    void PrepareState(){
        // Host ICMP receipts from .17 are not UDP protocol handshakes.
        foreach(string id in data.QuickMeasurements.Where(p=>p.Value.Stage=="icmp").Select(p=>p.Key).ToArray())data.QuickMeasurements.Remove(id);
        foreach(var profile in data.Profiles)MacProtocols.RefreshCapabilities(profile);
        if(!fixture&&storeHealthy)SafeDiagnostics.Restore(data.RecentDiagnostics.Concat(SafeDiagnostics.Events()));
        if(data.LayoutVersion<4&&data.WindowHeight==760)data.WindowHeight=680;data.LayoutVersion=4;
        CollectionViewState.Normalize(data);OverflowMarquee.SetReducedMotion(this,data.ReducedMotion);
        L.Language=data.Language;Title="Rovunet";Width=double.IsFinite(data.WindowWidth)&&data.WindowWidth>=480?data.WindowWidth:560;Height=double.IsFinite(data.WindowHeight)&&data.WindowHeight>=560?data.WindowHeight:680;MinWidth=480;MinHeight=560;WindowStartupLocation=WindowStartupLocation.CenterScreen;
    }
    void StartServices(){
        if(fixture||!storeHealthy||servicesStarted)return;servicesStarted=true;
        InstallTray();timer.Tick+=async(_,_)=>await Poll();timer.Start();NetworkChange.NetworkAddressChanged+=OnNetworkChange;
        // A crashed system-proxy session may need an admin prompt to restore. Show
        // an actionable notice; opening the app itself must not request admin rights.
        try{recoveryPending=new PrivateStore(Path.Combine(PrivateStore.Root,"system-proxy"),vault!).Load<ProxyLeaseJournal>().Services.Count>0;}
        catch(Exception e){recoveryPending=true;SafeDiagnostics.Error("proxy-recovery","MAC_PROXY_RESTORE_PENDING",e);}
        if(recoveryAction!=null)recoveryAction.IsVisible=recoveryPending;
    }
    void ShowLockedStorage(){
        var body=new StackPanel{Spacing=12,Margin=new(28),MaxWidth=500,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FlowDirection=L.Direction};
        body.Children.Add(Label("Rovunet",28));body.Children.Add(Label(L.Text("MAC_UNLOCK_TITLE"),20));
        body.Children.Add(Label(L.Text(storageFailure=="KEYCHAIN_ACCESS_FAILED"?"MAC_UNLOCK_HINT":storageFailure.Length>0?storageFailure:"MAC_UNLOCK_HINT"),14,"Muted"));
        var unlock=ActionButton("MAC_UNLOCK",()=>{LoadStorage(true);if(storeHealthy){PrepareState();Build();StartServices();ClampToScreen();}else ShowLockedStorage();},true);unlock.Name="UnlockStorage";body.Children.Add(unlock);
        body.Children.Add(ActionButton("EXIT",()=>_=Exit()));Content=body;
    }
    void ClampToScreen(){if(Screens.ScreenFromWindow(this) is {} screen){double scale=screen.Scaling,availableWidth=Math.Max(240,screen.WorkingArea.Width/scale-32),availableHeight=Math.Max(320,screen.WorkingArea.Height/scale-32);MinWidth=Math.Min(480,availableWidth);MinHeight=Math.Min(560,availableHeight);Width=Math.Clamp(Width,MinWidth,availableWidth);Height=Math.Clamp(Height,MinHeight,availableHeight);}}
    void SaveWindowSize(){if(fixture||!storeHealthy||WindowState!=Avalonia.Controls.WindowState.Normal)return;try{Commit(d=>{d.WindowWidth=Bounds.Width;d.WindowHeight=Bounds.Height;});}catch(Exception error){Display(error);}}
    void OnNetworkChange(object? sender,EventArgs e)=>Dispatcher.UIThread.Post(()=>{if(state.State=="connected"){InvalidateProbeEvidence(true);BuildCards();UpdateStatus();}});
    void Build()
    {
        addFlyout?.Hide();
        if(host!=null){host.Content=null;host.Presenter?.UpdateChild();}
        Content=null;L.Language=data.Language;FontFamily=L.Font;
        bool systemDark=Application.Current?.ActualThemeVariant==ThemeVariant.Dark;
        if(palette==null)palette=new(data.Theme,systemDark);else palette.Update(data.Theme,systemDark);RequestedThemeVariant=data.Theme=="system"?ThemeVariant.Default:palette.Dark?ThemeVariant.Dark:ThemeVariant.Light;
        Background=palette.Backdrop;Foreground=Tone("Ink");
        if(!storeHealthy){ShowLockedStorage();return;}
        shell=new Grid{ColumnDefinitions=new("260,*"),FlowDirection=L.Direction,Background=palette.Backdrop};
        sidebar=BuildSidebar();shell.Children.Add(sidebar);
        var main=new Grid{RowDefinitions=new("Auto,Auto,*,Auto"),FlowDirection=FlowDirection.LeftToRight};Grid.SetColumn(main,1);shell.Children.Add(main);
        main.Children.Add(BuildHeader());
        hero=BuildHero();hero.IsVisible=currentBody==null;Grid.SetRow(hero,1);main.Children.Add(hero);
        host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,ClipToBounds=true};Grid.SetRow(host,2);main.Children.Add(host);
        cards=new StackPanel{Margin=new(24,10,24,100),Spacing=0,FlowDirection=L.Direction};homeScroll=new ScrollViewer{Content=cards,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        heroSpacer=new Border{Height=0,IsHitTestVisible=false};
        homeScroll.ScrollChanged+=(_,_)=>UpdateHeroGeometry();
        var home=new Grid{FlowDirection=FlowDirection.LeftToRight};home.Children.Add(homeScroll);
        var add=IconButton("ADD","M12,2 V22 M2,12 H22",ShowAddHub,64);add.Name="AddButton";ButtonSurface(add,Tone("AddSurface"),Brush.Parse("#252C46"));add.CornerRadius=new(22);add.BorderBrush=Tone("Accent");add.BorderThickness=new(1);add.HorizontalAlignment=HorizontalAlignment.Right;add.VerticalAlignment=VerticalAlignment.Bottom;add.Margin=new(0,0,26,18);home.Children.Add(add);
        addAnchor=add;
        host.Content=currentBody??home;
        var status=BuildStatus();status.ZIndex=10;Grid.SetRow(status,3);main.Children.Add(status);Content=shell;
        BuildCards();UpdateStatus();UpdateWidth();InstallNativeMenu();
    }
    void UpdateWidth(){
        if(shell==null)return;
        bool showContext=!Compact&&currentBody==null;
        shell.ColumnDefinitions[0].Width=new(showContext?260:0);sidebar.IsVisible=showContext;
        if(headerIdentity!=null&&currentBody==null)headerIdentity.Content=Brand();
        UpdateHeroGeometry();
    }
    void UpdateHeroGeometry()
    {
        if(hero==null||heroPower==null||homeScroll==null||currentBody!=null)return;
        double collapse=Math.Clamp(homeScroll.Offset.Y,0,48),fraction=collapse/48;
        double expanded=Compact?96:124,size=expanded-(expanded-48)*fraction;
        hero.Height=(Compact?128:160)-((Compact?48:80)*fraction);
        heroSpacer.Height=collapse;
        heroPower.MinWidth=heroPower.MinHeight=heroPower.Width=heroPower.Height=size;
        heroPower.CornerRadius=new(size/2);
        powerRing.Width=powerRing.Height=size+12;powerRing.CornerRadius=new((size+12)/2);
        if(heroPower.Content is ShapePath icon)icon.Width=icon.Height=(Compact?40:48)-(Compact?18:26)*fraction;
        heroPowerColumn.Width=new(size+24);heroTitle.FontSize=(Compact?24:28)-4*fraction;
        heroDetailLine.IsVisible=fraction<.9;
    }
    Border BuildSidebar()
    {
        var grid=new Grid{RowDefinitions=new("Auto,*,Auto"),Background=palette.Glass("Sidebar")};
        var brand=Brand();brand.Margin=new(18,16,12,12);grid.Children.Add(brand);
        var list=new StackPanel{Margin=new(12,0,12,0),Spacing=12,FlowDirection=L.Direction};
        wideState=Label("",18);wideState.FontWeight=FontWeight.SemiBold;
        widePath=Label("",14,"Muted");wideTraffic=Label("",14,"Muted",true);
        list.Children.Add(Card(new StackPanel{Spacing=8,Children={wideState,widePath,wideTraffic}}));
        list.Children.Add(ActionButton("CONNECTION_DETAILS",ShowConnectionDetails));
        list.Children.Add(ActionButton("DNS_SCANNER",()=>ShowScanner(Selected)));
        var scroll=new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,1);grid.Children.Add(scroll);
        var footer=new StackPanel{Margin=new(8,0,8,12)};footer.Children.Add(NavButton("HELP",ShowHelp));footer.Children.Add(NavButton("ABOUT",ShowAbout));footer.Children.Add(Label("Rovunet "+BuildVersion.Text,10,"Muted",true));Grid.SetRow(footer,2);grid.Children.Add(footer);
        return new Border{Child=grid,BorderBrush=Tone("Outline"),BorderThickness=new(0,0,1,0)};
    }
    Control BuildHeader()
    {
        if(currentBody!=null)return InternalHeader();
        var grid=new Grid{ColumnDefinitions=new("*,Auto"),Margin=new(18,8,12,6),FlowDirection=FlowDirection.LeftToRight};
        headerIdentity=new ContentControl{Content=Brand(),HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center};
        grid.Children.Add(headerIdentity);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=2};
        searchAction=IconButton("SEARCH",Icons.PathFor("SEARCH"),ActivateSearch);searchAction.Name="HeaderSearch";UpdateSearchAction();actions.Children.Add(searchAction);actions.Children.Add(IconButton("SETTINGS",Icons.PathFor("SETTINGS"),ShowSettings));actions.Children.Add(More(GeneralMenu));
        Grid.SetColumn(actions,1);grid.Children.Add(actions);return grid;
    }
    Button? internalBack;
    Control InternalHeader()
    {
        var grid=new Grid{ColumnDefinitions=new("Auto,*,Auto"),ColumnSpacing=8,Margin=new(14,8,14,8),FlowDirection=L.Direction};
        internalBack=IconButton("BACK", L.Direction==FlowDirection.RightToLeft?"M8,4 L16,12 L8,20":"M16,4 L8,12 L16,20",Back);
        internalBack.Name="HeaderBack";internalBack.FlowDirection=FlowDirection.LeftToRight;
        FrameAction(internalBack);grid.Children.Add(internalBack);
        headerIdentity=new ContentControl{Content=new OverflowMarquee(Label(L.Text(route),20),34),HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center};
        Grid.SetColumn(headerIdentity,1);grid.Children.Add(headerIdentity);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6,FlowDirection=L.Direction};
        searchAction=IconButton("SEARCH",Icons.PathFor("SEARCH"),ActivateSearch);searchAction.Name="HeaderSearch";
        FrameAction(searchAction);actions.Children.Add(searchAction);UpdateSearchAction();
        if(currentBody?.Tag is PageCommit commit){
            if(commit.Button.Parent is Panel previous)previous.Children.Remove(commit.Button);
            actions.Children.Add(commit.Button);
        }
        Grid.SetColumn(actions,2);grid.Children.Add(actions);return grid;
    }
    void FrameAction(Button button)
    {
        button.Classes.Set("framed-action",true);
        button.Background=Tone("Soft");button.BorderBrush=Tone("ControlOutline");button.BorderThickness=new(1);
        button.Resources["ButtonBackgroundPointerOver"]=Tone("Selected");
        button.Resources["ButtonBackgroundPressed"]=Tone("Collection");
        button.Resources["ButtonBorderBrushPointerOver"]=Tone("Accent");
        button.Resources["ButtonBorderBrushPressed"]=Tone("Accent");
        button.Resources["ButtonForegroundPointerOver"]=Tone("Ink");
        button.Resources["ButtonForegroundPressed"]=Tone("Ink");
    }
    Control Brand()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,FlowDirection=FlowDirection.LeftToRight,Spacing=2,VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(new ShapePath{Data=Geometry.Parse("F0 M4,0 H329 C416,0 466,57 466,148 C466,238 416,296 334,296 L476,482 H317 L178,296 H129 V482 H2 Z M127,101 H333 V201 H127 Z M0,516 H476 V534 H0 Z"),Width=36,Height=40,Stretch=Stretch.Uniform,Fill=Brush.Parse(palette.Dark?"#23B2BA":"#0A8490")});
        var name=Label(L.Text("BRAND_WORDMARK"),28);name.Margin=new(0);name.FontWeight=FontWeight.Bold;row.Children.Add(name);return row;
    }
    Border BuildHero()
    {
        var grid=new Grid{ColumnDefinitions=new("120,*"),FlowDirection=L.Direction};
        heroPowerColumn=grid.ColumnDefinitions[0];
        var power=IconButton("CONNECT","M12,2 V11 M6,5 A9,9 0 1 0 18,5",()=>_=ToggleConnect(),96);power.Name="HeroPower";power.CornerRadius=new(60);power.Background=state.State=="connected"?Tone("PowerSurface"):Tone("Accent");power.Foreground=palette.Dark?Brush.Parse("#1B263D"):Brushes.White;power.HorizontalAlignment=HorizontalAlignment.Center;power.VerticalAlignment=VerticalAlignment.Center;
        heroPower=power;
        ButtonSurface(power,power.Background!,power.Foreground!);
        powerRing=new Border{Child=power,Width=108,Height=108,CornerRadius=new(70),BorderBrush=Tone("Accent"),BorderThickness=new(3),Padding=new(3),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};grid.Children.Add(powerRing);var texts=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Spacing=8};heroTitle=Label("",24);heroTitle.FontWeight=FontWeight.Bold;heroDetail=Label("",14,"Muted");heroDetailLine=new OverflowMarquee(heroDetail,24);texts.Children.Add(new OverflowMarquee(heroTitle,36));texts.Children.Add(heroDetailLine);Grid.SetColumn(texts,1);grid.Children.Add(texts);
        var card=Card(grid,26,new(24,10,24,8),128);card.Background=new LinearGradientBrush{StartPoint=new(0,0,RelativeUnit.Relative),EndPoint=new(.8,1,RelativeUnit.Relative),GradientStops=[new(Color.Parse(palette.Dark?"#111B31":"#FDFBFF"),0),new(Color.Parse(palette.Dark?"#080E1C":"#E9E5FA"),1)]};return card;
    }
    Border BuildStatus()
    {
        var body=new StackPanel{Spacing=3,FlowDirection=L.Direction};var row=new Grid{ColumnDefinitions=new("Auto,*,Auto")};
        row.Children.Add(VectorIcon("M12,1 L22,5 V12 C22,18 17,22 12,24 C7,22 2,18 2,12 V5 Z M8,8 H13 Q18,8 16,12 L12,13 L17,18 M8,18 V8",34,state.State=="connected"?"Green":"Muted"));
        var texts=new StackPanel();statusText=Label("",16);statusText.FontWeight=FontWeight.SemiBold;statusDetail=Label("",11,"Muted");texts.Children.Add(new OverflowMarquee(statusText,26));texts.Children.Add(new OverflowMarquee(statusDetail,20));Grid.SetColumn(texts,1);row.Children.Add(texts);
        var details=IconButton("CONNECTION_DETAILS",Icons.PathFor("CONNECTION_DETAILS"),ShowConnectionDetails);Grid.SetColumn(details,2);row.Children.Add(details);body.Children.Add(row);
        statusTraffic=Label("",11,"Muted",true);body.Children.Add(statusTraffic);notice=Label(message,12,"Red");notice.MaxHeight=60;body.Children.Add(notice);
        recoveryAction=ActionButton("MAC_PROXY_RECOVER_NOW",()=>_=Guard(RecoverSystemProxy));recoveryAction.IsVisible=recoveryPending;body.Children.Add(recoveryAction);
        return new Border{Child=body,Background=palette.Glass("StatusSurface"),CornerRadius=new(18,18,0,0),Padding=new(12,10,12,8)};
    }
    readonly Dictionary<string,(Panel Panel,Control Card)> visiblePathCards=[];
    readonly Dictionary<string,TextBlock> resultSummaries=[];
    readonly Dictionary<string,Button> collectionConnections=[];
    string ResultSummary(IEnumerable<Profile> members)
    {
        var profiles=members.ToList();bool quick=profiles.Count>0&&data.LastTestKinds.GetValueOrDefault(AutomaticPathPolicy.Collection(profiles[0]))=="ping";
        var measurements=GroupMeasurements(profiles);int passed=0,failed=0,unavailable=0,total=profiles.Count;
        foreach(var profile in profiles){
            if(!measurements.TryGetValue(profile.Id,out var measurement))continue;
            if(quick?measurement.Passes>0:measurement.Verified)passed++;
            else if(quick&&measurement.Stage=="ping-unavailable")unavailable++;
            else if(measurement.Attempts>0&&measurement.Passes==0)failed++;
        }
        return quick?string.Format(L.Text("MAC_PING_SUMMARY"),passed,failed,unavailable,total-passed-failed-unavailable):string.Format(L.Text("MAC_RESULTS_SUMMARY"),passed,failed,total-passed-failed);
    }
    Dictionary<string,Measurement> GroupMeasurements(IReadOnlyList<Profile> profiles)=>profiles.Count>0&&data.LastTestKinds.GetValueOrDefault(AutomaticPathPolicy.Collection(profiles[0]))=="ping"?data.QuickMeasurements:data.Measurements;
    Measurement? DisplayedMeasurement(Profile profile)=>GroupMeasurements(new[]{profile}).GetValueOrDefault(profile.Id);
    string MeasurementText(Measurement m)=>m.Stage=="ping-unavailable"?L.Text("MAC_PING_UNAVAILABLE"):m.Stage.StartsWith("udp-",StringComparison.Ordinal)?(m.Passes>0?L.Text(m.Stage=="udp-protocol-reply"?"MAC_UDP_REPLY":"MAC_UDP_HANDSHAKE")+" "+m.ElapsedMs+" ms":L.Text(m.Stage switch{"udp-auth-failed"=>"MAC_UDP_AUTH_FAILED","udp-tls-failed"=>"MAC_UDP_TLS_FAILED",_=>"MAC_UDP_UNCONFIRMED"})):m.Stage is "tcp" or "icmp"?(m.Passes>0?m.Stage.ToUpperInvariant()+" "+m.ElapsedMs+" ms":L.Text("MAC_PING_NO_REPLY")):m.Verified||m.Passes>0?"HTTPS "+m.ElapsedMs+" ms":L.Text("FAILED");
    void RefreshLiveCard(string id)
    {
        var profile=data.Profiles.FirstOrDefault(p=>p.Id==id);
        if(profile==null)return;
        if(visiblePathCards.TryGetValue(id,out var visible)){
            int index=visible.Panel.Children.IndexOf(visible.Card);
            if(index>=0){
                var card=BuildPathCard(profile);visible.Panel.Children[index]=card;
                visiblePathCards[id]=(visible.Panel,card);
            }
        }
        string group=AutomaticPathPolicy.Collection(profile);
        if(resultSummaries.TryGetValue(group,out var label))
            label.Text=ResultSummary(data.Profiles.Where(p=>AutomaticPathPolicy.Collection(p)==group));
    }
    void BuildCards()
    {
        if(cards==null)return;visiblePathCards.Clear();resultSummaries.Clear();collectionConnections.Clear();cards.Children.Clear();if(heroSpacer!=null)cards.Children.Add(heroSpacer);
        if(data.Profiles.Count==0){var empty=new StackPanel{Spacing=8};empty.Children.Add(Label(L.Text("EMPTY_TITLE"),19));empty.Children.Add(Label(L.Text("ADD_HUB_HINT"),14,"Muted"));cards.Children.Add(Card(empty));return;}
        if(!data.Profiles.Any(CountryVisible)){var empty=new StackPanel{Spacing=8};empty.Children.Add(Label(L.Text("COUNTRY_NO_MATCH"),19));empty.Children.Add(Label(string.Format(L.Text("COUNTRY_FILTERED"),data.Profiles.Count),14,"Muted"));empty.Children.Add(ActionButton("COUNTRY_ALL",()=>SetCountryFilter("")));cards.Children.Add(Card(empty));return;}
        string? last=data.Profiles.Where(p=>data.LastConnected.ContainsKey(p.Id)).MaxBy(p=>data.LastConnected[p.Id])?.Id;
        foreach(var group in data.Profiles.Where(CountryVisible).OrderByDescending(p=>state.State=="connected"&&p.Id==activeId)
            .ThenByDescending(p=>p.Id==last)
            .ThenByDescending(p=>data.Pinned.Contains(p.Id)).GroupBy(p=>p.SourceId.Length>0?"sub:"+p.SourceId:p.CollectionId)){
            var allMembers=data.Profiles.Where(p=>CollectionViewState.Key(p)==group.Key).ToList();
            var members=group.Where(p=>CollectionCountryVisible(group.Key,p)).ToList();
            var probeMembers=CollectionProbeMembers(group.Key,allMembers);
            if(members.Any(p=>freshMeasurements.Contains(p.Id)))
                members=members.OrderByDescending(p=>state.State=="connected"&&p.Id==activeId)
                    .ThenByDescending(p=>p.Id==last).ThenBy(p=>data.Profiles.IndexOf(p)).ToList();
            var first=members.FirstOrDefault()??allMembers[0];string key=group.Key;bool expanded=data.Expanded.GetValueOrDefault(key,false);string toggleKey=expanded?"HIDE_PATHS":"SHOW_PATHS";var body=new StackPanel{Spacing=0};
            var header=new Grid{ColumnDefinitions=new("*,Auto"),MinHeight=40,Margin=new(8,3,6,3)};
            var names=new StackPanel();names.Children.Add(new OverflowMarquee(Label(CollectionDisplayName(first,allMembers),15),20));names.Children.Add(new OverflowMarquee(Label(L.Text(first.SourceId.Length>0?"COLLECTION_SUBSCRIPTION":"COLLECTION_MANUAL")+" · "+string.Format(L.Text("PATH_COUNT"),probeMembers.Count),11,"Muted"),16));
            var identity=new Grid{ColumnDefinitions=new("Auto,*")};var folder=VectorIcon(Icons.PathFor(first.SourceId.Length>0?"MANAGE_COLLECTIONS":"FOLDER"),21);folder.Margin=new(0,0,7,0);identity.Children.Add(folder);Grid.SetColumn(names,1);identity.Children.Add(names);
            var open=ActionButton(toggleKey,()=>{ToggleCollection(key);});open.Content=identity;open.HorizontalAlignment=HorizontalAlignment.Stretch;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;open.Padding=new(4,0);open.MinHeight=40;header.Children.Add(open);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var toggle=IconButton(toggleKey,expanded?"M4,16 L12,8 L20,16":"M4,8 L12,16 L20,8",()=>{ToggleCollection(key);});toggle.Name="CollectionToggle";actions.Children.Add(toggle);bool testing=collectionStop!=null&&collectionTestKey==key;var test=IconButton(testing?collectionStop!.IsCancellationRequested?"CANCELLING":"STOP_TEST":"MAC_QUICK_PING",testing?"M6,6 H18 V18 H6 Z":Icons.PathFor("TEST_COLLECTION"),()=>{if(testing)StopCollectionTest();else _=TestCollection(probeMembers,tcp:true,phased:true);});test.Name="CollectionTest";test.IsEnabled=probeMembers.Count>0&&collectionStop==null&&!busy||testing&&!collectionStop!.IsCancellationRequested;if(testing)test.Foreground=Tone("Red");actions.Children.Add(test);var connect=IconButton("CONNECT","M12,2 V11 M6,5 A9,9 0 1 0 18,5",()=>_=ConnectCollection(members.FirstOrDefault()??first));
            connect.Name="CollectionConnect";connect.Tag=key;collectionConnections[key]=connect;actions.Children.Add(connect);
            if(first.SourceId.Length>0){
                var update=SubscriptionUpdateButton(first.SourceId);
                update.Content=VectorIcon("M20,11 A8,8 0 1 0 18,17 M20,5 V11 H14",17);
                update.Padding=new(0);actions.Children.Add(update);
            }
            actions.Children.Add(More(()=>FilteredCollectionMenu(probeMembers,allMembers)));
            foreach(var button in actions.Children.OfType<Button>()){
                button.MinWidth=36;button.Width=36;button.MinHeight=36;button.Height=36;button.Padding=new(3);button.HorizontalContentAlignment=HorizontalAlignment.Center;button.VerticalContentAlignment=VerticalAlignment.Center;
            }
            Grid.SetColumn(actions,1);header.Children.Add(actions);body.Children.Add(header);
            var summaryLabel=Label(ResultSummary(probeMembers),11,"Muted");resultSummaries[AutomaticPathPolicy.Collection(first)]=summaryLabel;var summary=new OverflowMarquee(summaryLabel,17){Margin=new(12,0,10,3)};
            if(probeMembers.Count==0)body.Children.Add(Label(L.Text("COUNTRY_NO_MATCH"),12,"Muted"));
            if(testing||expanded&&GroupMeasurements(members).Count>0)body.Children.Add(summary);
            if(testing){var progress=Label(L.Text(collectionTestPhase)+" · "+collectionTestCompleted+" / "+collectionTestTotal,11,"Muted");progress.Name="CollectionTestProgress";progress.Margin=new(18,0,14,4);body.Children.Add(progress);}
            if(first.SourceId.Length>0){
                var sub=data.Subscriptions.FirstOrDefault(s=>s.Id==first.SourceId);
                if(expanded&&AccountDetails(sub) is {} details)body.Children.Add(details);
                else if(AccountSummary(sub) is {} account){
                    var quota=new OverflowMarquee(Label(account.Volume+" · "+account.Time,11,account.Warning?"Red":"Muted",true),17);
                    quota.Margin=new(12,0,10,4);body.Children.Add(quota);
                }else if(sub is { StatusBody.Length:>0 }){
                    var quota=new OverflowMarquee(Label(PanelUsageText(sub).Replace('\n',' '),11,"Muted",true),17);
                    quota.Margin=new(12,0,10,4);body.Children.Add(quota);
                }
            }
            if(expanded){
                var paths=new StackPanel{Margin=new(8,0,8,7),Spacing=0};foreach(var p in members){var pathCard=BuildPathCard(p);paths.Children.Add(pathCard);visiblePathCards[p.Id]=(paths,pathCard);}body.Children.Add(paths);
            }
            var card=Card(body,13,new(0,0,0,6));card.Name="CollectionCard";card.Padding=new(0);card.BoxShadow=default;card.Background=palette.Glass("Collection");cards.Children.Add(card);
        }
        RefreshCollectionConnections();
    }
    void RefreshCollectionConnections()
    {
        string Group(string id)=>data.Profiles.FirstOrDefault(p=>p.Id==id) is {} p?AutomaticPathPolicy.Collection(p):"";
        string active=state.State=="connected"?Group(activeId):"";
        string pending=state.State is "connecting" or "engine-started"?Group(connectingId):"";
        string failure=state.State=="error"?Group(failedId):"";
        foreach(var (key,button) in collectionConnections){
            bool connected=key==active,connecting=key==pending,failed=key==failure;
            string action=connected?"DISCONNECT":connecting?"CANCEL":"CONNECT";
            string label=L.Text(action)+(connected?" · "+L.Text(ConnectionStatusKey()):failed?" · "+L.Text("FAILED"):"");
            AutomationProperties.SetName(button,label);ToolTip.SetTip(button,label);
            button.IsEnabled=connected||connecting||!busy&&CollectionProbeMembers(key,data.Profiles.Where(p=>CollectionViewState.Key(p)==key)).Count>0;
            var background=connected?Tone("PowerSurface"):connecting?Tone("PendingSurface"):Brushes.Transparent;
            var foreground=connected||connecting?Brush.Parse("#1B263D"):Tone(failed?"Red":"Ink");
            ButtonSurface(button,background,foreground);
            button.BorderBrush=connected?Tone("Green"):connecting?Tone("Pending"):failed?Tone("Red"):Brushes.Transparent;
            button.BorderThickness=new(connected||connecting||failed?1:0);
            if(button.Content is ShapePath icon)
                icon.Data=Geometry.Parse(connecting?"M6,6 H18 V18 H6 Z":"M12,2 V11 M6,5 A9,9 0 1 0 18,5");
        }
    }
    Control BuildPathCard(Profile profile)
    {
        var row=new Grid{ColumnDefinitions=new("*,120,132"),MinHeight=46,ClipToBounds=true};
        var texts=new StackPanel{Spacing=0,ClipToBounds=true};var title=Label(profile.Name,15);title.FontWeight=FontWeight.SemiBold;title.LineHeight=18;texts.Children.Add(new OverflowMarquee(title,18));
        string address=ProfileEditing.IsNative(profile.Raw)?Importer.Fields(profile.Raw)[3]:profile.OvpnConfig.Length>0?Ovpn.RemoteHost(profile.OvpnConfig):Uri.TryCreate(profile.Raw,UriKind.Absolute,out var uri)?uri.Host:"";
        var hostLabel=Label(address,12,"Muted",true);hostLabel.LineHeight=14;texts.Children.Add(new OverflowMarquee(hostLabel,14));
        var protocol=Label((CountryOf(profile) is {Length:>0} country?CountryTag.Display(country)+" ":"")+profile.Protocol+(MacTlsPolicy.Approved(data,profile)?" · ⚠ "+L.Text("MAC_TLS_EXCEPTION_ACTIVE"):"")+(activeId==profile.Id&&state.State=="connected"?" · "+L.Text(ConnectionStatusKey()):""),11,MacTlsPolicy.Approved(data,profile)?"Red":activeId==profile.Id?"Green":"Muted",true);protocol.LineHeight=14;texts.Children.Add(new OverflowMarquee(protocol,14));
        var labels=new Grid{ColumnDefinitions=new("Auto,*")};var link=VectorIcon("M10,15 L7,18 A4,4 0 0 1 1,12 L6,7 A4,4 0 0 1 12,7 M14,9 L17,6 A4,4 0 0 1 23,12 L18,17 A4,4 0 0 1 12,17 M8,16 L16,8",24);link.Margin=new(2,0,10,0);labels.Children.Add(link);Grid.SetColumn(texts,1);labels.Children.Add(texts);
        var select=ActionButton("SELECT",()=>{if(data.SelectedId==profile.Id)_=ConnectProfile(profile);else _=Guard(()=>SelectPath(profile));});select.Content=labels;select.Padding=new(2,0);select.Margin=new(0);select.BorderThickness=new(0);select.HorizontalAlignment=HorizontalAlignment.Stretch;select.HorizontalContentAlignment=HorizontalAlignment.Stretch;select.MinHeight=46;select.ClipToBounds=true;row.Children.Add(select);
        var m=DisplayedMeasurement(profile);bool running=testingProfiles.Contains(profile.Id),hasMeasurement=m!=null||running;var measured=new StackPanel{VerticalAlignment=VerticalAlignment.Center,FlowDirection=FlowDirection.LeftToRight,IsVisible=hasMeasurement};if(running)measured.Children.Add(new OverflowMarquee(Label(L.Text("TESTING"),12,"Green"),20));if(m!=null){string tone=m.Stage=="ping-unavailable"?"Muted":freshMeasurements.Contains(profile.Id)?m.Verified||m.Passes>0?"Green":QuickPing.IsQuickStage(m.Stage)?"Muted":"Red":"StaleMetric";if(!running)measured.Children.Add(new OverflowMarquee(Label(MeasurementText(m),12,tone,true),20));if(state.State=="connected"&&activeId==profile.Id&&QuickPing.IsQuickStage(m.Stage)&&data.Measurements.TryGetValue(profile.Id,out var liveMeasurement)&&ConnectionVerified())
            measured.Children.Add(new OverflowMarquee(Label("HTTPS "+liveMeasurement.ElapsedMs+" ms",11,"Green",true),18));
        else measured.Children.Add(new OverflowMarquee(Label(m.SampledAt.ToLocalTime().ToString("HH:mm:ss",CultureInfo.InvariantCulture),11,"StaleMetric",true),18));}Grid.SetColumn(measured,1);row.Children.Add(measured);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};actions.Children.Add(IconButton("EDIT",Icons.PathFor("EDIT"),()=>ShowEditor(profile)));actions.Children.Add(More(()=>PathMenu(profile)));actions.Children.Add(IconButton("DELETE",Icons.PathFor("CLEAR_TESTS"),()=>_=DeleteProfiles([profile])));Grid.SetColumn(actions,2);row.Children.Add(actions);
        var card=Card(row,16,new(0,6,0,0),52);card.Name="PathCard";card.Padding=new(8,2,4,2);card.Background=palette.Glass(data.SelectedId==profile.Id?"Selected":"Soft");card.BorderBrush=Tone(activeId==profile.Id&&state.State=="connected"?"Green":data.SelectedId==profile.Id?"Accent":"Outline");card.BorderThickness=new(activeId==profile.Id?2:1);
        void Adapt(double width){row.ColumnDefinitions[1].Width=new(hasMeasurement?Math.Clamp(width*.23,88,120):0);}
        row.SizeChanged+=(_,e)=>Adapt(e.NewSize.Width);Adapt(Math.Max(240,(Compact?Width:Width-260)-92));return card;
    }
    string UsageText(SubscriptionUsage20? u)
    {
        if(u==null)return L.Text("MAC_UNKNOWN");
        // Only what is left: a remaining volume and a remaining time, never the expiry date.
        long? consumed=u.Upload.HasValue&&u.Download.HasValue?u.Upload.Value+u.Download.Value:null;
        string remaining=u.Total==0?L.Text("MAC_UNLIMITED"):u.Total.HasValue&&consumed.HasValue?Bytes(Math.Max(0,u.Total.Value-consumed.Value)):L.Text("MAC_UNKNOWN");
        string left=u.Expire is >0?ExpiryText(DateTimeOffset.FromUnixTimeSeconds(u.Expire.Value)):u.Expire==0?L.Text("MAC_UNLIMITED"):L.Text("MAC_UNKNOWN");
        DateTimeOffset estimate=u.ServerDate is {} server?server+(DateTimeOffset.UtcNow-u.ReceivedAt):DateTimeOffset.UtcNow;
        string warning=u.Expire is >0&&DateTimeOffset.FromUnixTimeSeconds(u.Expire.Value)<=estimate?L.Text("MAC_USAGE_EXPIRED"):u.Total is >0&&consumed>=u.Total?L.Text("MAC_USAGE_EXHAUSTED"):"";
        return $"{L.Text("MAC_USAGE_REMAINING")} {remaining} · {left}"+(warning.Length>0?"\n"+warning:"");
    }
    void UpdateStatus()
    {
        if(statusText==null)return;
        statusText.Text=L.Text(ConnectionStatusKey());statusText.Foreground=Tone(state.State=="connected"?(ConnectionVerified()?"Green":"Ink"):state.State is "disconnected" or "error"?"Red":"Ink");
        statusDetail.Text=state.State=="connected"?(state.TunActive?L.Text("MAC_TUN_ACTIVE")+" · ":state.SystemProxyActive?L.Text("MAC_SYSTEM_PROXY_ACTIVE")+" · ":"")+L.Text(ConnectionDetailKey()):L.Text(data.SystemTun?"MAC_TUN_IDLE":data.SystemProxy?"MAC_SYSTEM_PROXY_IDLE":"MAC_LOCAL_PROXY_ONLY");notice.Text=message;notice.Foreground=Tone(messageTone);notice.IsVisible=message.Length>0;
        if(state.State=="connected"&&data.Profiles.FirstOrDefault(p=>p.Id==activeId) is {} tlsProfile&&MacTlsPolicy.Approved(data,tlsProfile))statusDetail.Text+=" · ⚠ "+L.Text("MAC_TLS_EXCEPTION_ACTIVE");
        heroTitle.Text=statusText.Text;heroTitle.Foreground=statusText.Foreground;heroDetail.Text=state.State=="connected"?statusDetail.Text:Selected?.Name??L.Text("HOME_CONNECT_HINT");
        heroPower.Background=state.State=="connected"?Tone("PowerSurface"):Tone("Accent");heroPower.Foreground=state.State=="connected"||palette.Dark?Brush.Parse("#1B263D"):Brushes.White;ToolTip.SetTip(heroPower,L.Text(state.State=="connected"?"DISCONNECT":state.State is "connecting" or "engine-started"?"CANCEL":"CONNECT"));
        ButtonSurface(heroPower,heroPower.Background!,heroPower.Foreground!);
        statusTraffic.Text=state.TrafficAvailable&&measuredTraffic.Length>0?measuredTraffic:"↑ — B/s   ↓ — B/s · "+L.Text("MAC_NO_FAKE_METRICS");
        wideState.Text=statusText.Text;wideState.Foreground=statusText.Foreground;widePath.Text=state.State=="connected"?data.Profiles.FirstOrDefault(p=>p.Id==activeId)?.Name??statusDetail.Text:Selected?.Name??statusDetail.Text;wideTraffic.Text=statusTraffic.Text;
        RefreshTray();RefreshCollectionConnections();
        RefreshAppProxyPages();
    }
    async Task Poll()
    {
        if(polling||busy||automaticMeasuring||client==null||state.State!="connected")return;polling=true;
        var source=client;long revision=connectionRevision;
        try{
            if(DateTimeOffset.UtcNow-lastTick>TimeSpan.FromSeconds(15)){InvalidateProbeEvidence(true);}lastTick=DateTimeOffset.UtcNow;
            var update=await source.Send(new(){Action="telemetry"});
            if(revision!=connectionRevision||!ReferenceEquals(source,client))return;
            if(probeEvidence is {} old && !CurrentEvidence() && freshMeasurements.Remove(old.Request.Scope.Profile))RefreshLiveCard(old.Request.Scope.Profile);
            state=update;
            if(state.State=="error")throw new SafeError(state.Error.Length>0?state.Error:"CORE_EXITED");
            if(state.TrafficAvailable){var rates=sampler.Sample(new(state.UploadedBytes,state.DownloadedBytes),Stopwatch.GetTimestamp());measuredTraffic=$"↑ {(rates.UploadPerSecond is {} up?Bytes((long)up):"—")}/s   ↓ {(rates.DownloadPerSecond is {} down?Bytes((long)down):"—")}/s    ↑ {Bytes(state.UploadedBytes)}  ↓ {Bytes(state.DownloadedBytes)}";}
            if(data.SleepTimerMinutes>0&&connectedTick>0&&Stopwatch.GetElapsedTime(connectedTick).TotalMinutes>=data.SleepTimerMinutes){await Disconnect();return;}
            if(!manualProbeInFlight&&automaticStop==null&&collectionStop==null&&liveSample==null&&data.LiveLatency&&IsVisible&&WindowState!=WindowState.Minimized&&Stopwatch.GetElapsedTime(lastProbeTick).TotalSeconds>=7){
                lastProbeTick=Stopwatch.GetTimestamp();
                _=SampleActiveLatency(source,revision,activeId,update.HttpPort);
            }
            UpdateStatus();
        }catch(Exception e){if(revision==connectionRevision&&ReferenceEquals(source,client)){failedId=activeId;state=new(){State="error"};Display(e);client?.Dispose();client=null;activeId="";UpdateStatus();}}finally{polling=false;}
    }
    async Task ToggleConnect(){if(state.State is "connected" or "connecting" or "engine-started"){await Disconnect();return;}if(Selected==null){var choices=data.Profiles.Where(p=>p.CanConnect).ToArray();if(choices.Length==0){ShowAddHub();return;}var choice=choices[Random.Shared.Next(choices.Length)];Commit(d=>d.SelectedId=choice.Id);}await ConnectCollection(Selected!);}
    async Task ConnectProfileCore(Profile profile,bool automatic,CancellationToken cancellation)
    {
        if(busy)return;if(state.State=="connected"&&activeId==profile.Id){await DisconnectCore();return;}
        await DisconnectCore();connectionRevision++;busy=true;failedId="";connectingId=profile.Id;state=new(){State="connecting"};message="";UpdateStatus();connectStop=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try{
            client=new();
            var attempt=client;
            var attemptToken=connectStop.Token;
            client.StageChanged+=stage=>Dispatcher.UIThread.Post(()=>UpdateConnectionStage(attempt,attemptToken,stage));
            var reply=await SendConnect(profile,connectStop.Token);
            if(reply.State=="trust"){
                if(automatic)throw new SafeError("MAC_SCAN_TRUST_FIRST");
                string fingerprint=SshHostKey.Fingerprint(reply.HostKey);
                if(!await Confirm(L.Text("MAC_TRUST_REVIEW")+"\n\n"+SshHostKey.Scope(profile)+"\n"+fingerprint,attemptToken)){client.Dispose();client=null;state=new();return;}
                Commit(d=>d.SshKeys[SshHostKey.Scope(profile)]=SshHostKey.Normalize(reply.HostKey));
                reply=await SendConnect(profile,connectStop.Token);
            }
            if(reply.State=="error")throw new SafeError(reply.Error);
            attemptToken.ThrowIfCancellationRequested();
            state=reply;
            if(reply.State=="connected"){
                activeId=profile.Id;
                connectedTick=Stopwatch.GetTimestamp();
                Commit(d=>{d.SelectedId=profile.Id;d.LastConnected[profile.Id]=DateTimeOffset.UtcNow;if(!automatic)d.PreferredPaths[AutomaticPathPolicy.Collection(profile)]=profile.Id;});
            }
        }catch(OperationCanceledException){client?.Dispose();client=null;activeId="";state=new();}catch(Exception e){Display(e);client?.Dispose();client=null;state=new(){State="error"};failedId=profile.Id;activeId="";}
        finally{connectStop.Dispose();connectStop=null;connectingId="";busy=false;BuildCards();if(state.State=="connected"&&activeId==profile.Id)homeScroll.Offset=default;UpdateStatus();}
    }
    void UpdateConnectionStage(AgentClient source,CancellationToken cancellation,AgentReply stage)
    {
        if(exiting||cancellation.IsCancellationRequested||!ReferenceEquals(client,source)||
            state.State is not("connecting" or "engine-started"))return;
        state=stage;
        UpdateStatus();
    }
    async Task<AgentReply> SendConnect(Profile profile,CancellationToken ct)
    {
        await EnsureSlipIdentity(profile,ct);
        var effective=GlobalResolvers.ForConnection(profile,data.GlobalResolverEnabled,data.GlobalResolverList);if(effective.Notice.Length>0){message=L.Text(effective.Notice);SafeDiagnostics.Record("resolver-override",effective.Notice);}var selected=await ApplyDnsPool(effective.Effective,ct);
        byte[] key=data.SystemProxy&&!data.SystemTun?store?.AcquireSessionKey()??[]:[];
        byte[] authorization=[];
        try{authorization=data.SystemProxy&&!data.SystemTun?proxyAuthorization.Export():[];return await client!.Send(new(){Action="connect",Profile=selected,TlsCertificatePin=MacTlsPolicy.ApprovedPin(data,profile),SystemProxy=data.SystemProxy&&!data.SystemTun,SystemTun=data.SystemTun,TunKillSwitch=data.TunKillSwitch,BypassLan=data.BypassLan,DnsLeakProtection=data.DnsLeakProtection,SplitTunnelApps=data.SplitTunnelApps,ProxyStoreKey=key,ProxyAuthorization=authorization,HostKey=data.SshKeys.GetValueOrDefault(SshHostKey.Scope(profile),""),SlipCertificate=StoredSlipCertificate(profile),LocalHttpPort=data.LocalHttpPort,LocalSocksPort=data.LocalSocksPort},ct);}
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(authorization);}
    }
    async Task DisconnectCore()
    {
        InvalidateProbeEvidence();connectStop?.Cancel();
        if(client!=null){try{if(!busy&&!ReferenceEquals(client,automaticProbeInFlight)){var stopped=await client.Send(new(){Action="stop"});if(stopped.Error.Length>0)message=L.Text(stopped.Error);}}catch{message=L.Text("MAC_PROXY_RESTORE_PENDING");}client.Dispose();client=null;}
        state=new();measuredTraffic="";activeId=connectingId=failedId="";connectedTick=0;UpdateStatus();BuildCards();
    }
    async Task SampleActiveLatency(AgentClient source,long revision,string profileId,int port)
    {
        if(port is <1 or >65535)return;
        using var cancelled=new CancellationTokenSource();
        liveSample=cancelled;
        var request=BeginProbe(ProbeKind.Live);
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancelled.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var watch=Stopwatch.StartNew();bool passed;
            try{
                using var handler=MacTunHttp.Handler(port,state.TunActive,state.TunInterface,TimeSpan.FromSeconds(5));
                using var http=new System.Net.Http.HttpClient(handler);
                string target=HttpsProbePolicy.Targets(data.ProbeUrl,false)[0];
                using var reply=await http.GetAsync(target,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,timeout.Token);
                passed=reply.IsSuccessStatusCode;
                if(passed&&reply.Content.Headers.ContentLength!=0&&reply.StatusCode is not (System.Net.HttpStatusCode.NoContent or System.Net.HttpStatusCode.ResetContent)){
                    passed=await HttpsProbeBody.Check(reply.Content,timeout.Token);
                }
            }catch(Exception e) when(e is System.Net.Http.HttpRequestException or IOException or OperationCanceledException or SafeError){passed=false;}
            if(cancelled.IsCancellationRequested||exiting||busy||!IsVisible||WindowState==WindowState.Minimized||!data.LiveLatency||collectionStop!=null||
                revision!=connectionRevision||!ReferenceEquals(client,source)||profileId!=activeId)return;
            // A live sample is transient: avoid rewriting the entire encrypted profile store every seven seconds.
            if(!RecordProof(request,passed))return;
            data.Measurements[profileId]=new(passed,watch.ElapsedMilliseconds,DateTimeOffset.UtcNow,"https",passed?1:0,1);
            freshMeasurements.Add(profileId);RefreshLiveCard(profileId);UpdateStatus();
        }catch(Exception e){SafeDiagnostics.Error("live-latency","HTTPS_TEST_FAILED",e);}
        finally{liveSample=null;}
    }
    async Task Probe()
    {
        if(client==null||state.State!="connected")throw new SafeError("NOT_CONNECTED");
        if(manualProbeInFlight)return;
        liveSample?.Cancel(); var request=BeginProbe(ProbeKind.Manual); var source=client;
        manualProbeInFlight=true; testingProfiles.Add(request.Scope.Profile);RefreshLiveCard(request.Scope.Profile);
        try {
            var reply=await source.Send(new(){Action="probe",ProbeUrl=request.Scope.Target,ProbeFallbacks=request.Scope.Fallbacks});
            ApplyProbeResult(request,reply);
        } catch(OperationCanceledException) { }
        catch(Exception e) { if(Applicable(request))ApplyProbeResult(request,new(){State="connected",Error=e is SafeError se?se.Code:"HTTPS_TEST_FAILED"}); }
        finally {manualProbeInFlight=false;testingProfiles.Remove(request.Scope.Profile);RefreshLiveCard(request.Scope.Profile);}
    }
    void OnLeavingPage(){navigationRevision++;if(route=="DNS_SCANNER"){scanStop?.Cancel();tunnelScanStop?.Cancel();}if(route=="ADD_SUBSCRIPTION")subscriptionPreviewStop?.Cancel();}
    sealed record PageCommit(Button Button);
    void PinCommit(Control page,Button button){
        if(button.Parent is Panel old)old.Children.Remove(button);
        button.Name??="PageConfirm";button.Width=double.NaN;button.MaxWidth=116;button.Height=button.MinHeight=44;button.MinWidth=68;button.Padding=new(9,4);button.Margin=new(2,0);
        button.ContentTemplate=new Avalonia.Controls.Templates.FuncDataTemplate<string>((title,_)=>{
            var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=5,VerticalAlignment=VerticalAlignment.Center,FlowDirection=L.Direction};
            var icon=VectorIcon("M3,12 L9,18 L21,5",16);icon.FlowDirection=FlowDirection.LeftToRight;
            var color=new Avalonia.Data.Binding("IsEnabled"){Source=button,Converter=new Avalonia.Data.Converters.FuncValueConverter<bool,IBrush>(enabled=>Tone(enabled?"OnAccent":"Muted"))};
            icon.Bind(ShapePath.StrokeProperty,color);row.Children.Add(icon);
            var label=Label(title==L.Text("CORE_SAVE_PROFILE")?L.Text("SAVE"):title??L.Text("CONFIRM"),13);
            label.MaxWidth=68;label.Margin=new(0);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.Bind(TextBlock.ForegroundProperty,color);row.Children.Add(label);return row;});
        button.Bind(AutomationProperties.NameProperty,new Avalonia.Data.Binding("Content"){Source=button,StringFormat=L.Text("MAC_CONFIRM_APPLY")+" · {0}"});
        button.Bind(ToolTip.TipProperty,new Avalonia.Data.Binding("Content"){Source=button,StringFormat=L.Text("MAC_CONFIRM_APPLY")+" · {0}"});
        button.HotKey=new Avalonia.Input.KeyGesture(Avalonia.Input.Key.S,Avalonia.Input.KeyModifiers.Meta);
        page.Tag=new PageCommit(button);
    }
    public void Navigate(string key,Control body)
    {
        OnLeavingPage();body.Classes.Set("internal-page",true);body.FlowDirection=L.Direction;pages.Push((route,currentBody,homeScroll?.Offset??default));route=key;var scroll=new ScrollViewer{Content=body,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Name="PageScroll",Tag=body.Tag};currentBody=scroll;
        if(body is Panel form&&form.Children.OfType<Button>().SingleOrDefault(b=>b.Classes.Contains("page-confirm")) is {} save)PinCommit(scroll,save);
        Build();
    }
    void NavigateFixed(string key,Control body){OnLeavingPage();body.Classes.Set("internal-page",true);body.FlowDirection=L.Direction;pages.Push((route,currentBody,homeScroll?.Offset??default));route=key;currentBody=body;Build();}
    void Back(){OnLeavingPage();if(pages.Count==0){GoHome();return;}var prior=pages.Pop();route=prior.Route;currentBody=prior.Body;if(currentBody?.Tag is SearchPage search)search.Refresh();Build();if(currentBody==null)homeScroll.Offset=prior.Offset;}
    void GoHome(){OnLeavingPage();pages.Clear();currentBody=null;route="HOME";Build();}
    void Commit(Action<AppState> change)
    {
        if(!storeHealthy)throw new SafeError("PRIVATE_STORE_FAILED");
        var next=data.Copy();change(next);Install(next);
    }
    void Install(AppState next)
    {
        if(!storeHealthy)throw new SafeError("PRIVATE_STORE_FAILED");
        if(next.TlsExceptions.Count>0){
            var approved=next.Profiles.Where(p=>MacTlsPolicy.Approved(next,p)).Select(p=>p.Id).ToHashSet();
            foreach(var id in next.TlsExceptions.Keys.Where(id=>!approved.Contains(id)).ToArray())next.TlsExceptions.Remove(id);
        }
        bool probePolicyChanged=data.ProbeUrl!=next.ProbeUrl||data.ProbeFallbacks!=next.ProbeFallbacks;
        CollectionViewState.Normalize(next);store?.Save(next);data=next;OverflowMarquee.SetReducedMotion(this,data.ReducedMotion);
        if(probePolicyChanged)InvalidateProbeEvidence();
    }
    void Display(Exception e)=>ShowError(e,true);
    void ShowError(Exception e,bool persistDiagnostics){string code=e switch{ImportFailure f=>f.Code,SafeError s=>s.Code,OperationCanceledException=>"CANCELLED",_=>"UNEXPECTED_ERROR"};SafeDiagnostics.Error(route,code,e,e is ImportFailure failure?failure.Option:"");if(persistDiagnostics)RememberDiagnostics();message=L.Text(code)+(e is ImportFailure f2&&f2.Option.Length>0?" · "+f2.Option:code=="UNEXPECTED_ERROR"?" · "+e.GetType().Name:"");messageTone=code=="CANCELLED"?"Muted":"Red";if(notice!=null){notice.Text=message;notice.Foreground=Tone(messageTone);notice.IsVisible=true;}}
    void RememberDiagnostics(){if(fixture||!storeHealthy)return;try{Commit(d=>d.RecentDiagnostics=SafeDiagnostics.Events().ToList());}catch{}}
    async Task RecoverSystemProxy(){if(fixture||!File.Exists(Path.Combine(PrivateStore.Root,"system-proxy","profiles.enc")))return;RequireIdle();byte[] key=store!.AcquireSessionKey(),authorization=[];try{authorization=proxyAuthorization.Export();using var recovery=new AgentClient();var reply=await recovery.Send(new(){Action="proxy-recover",ProxyStoreKey=key,ProxyAuthorization=authorization});if(reply.Error.Length>0)throw new SafeError(reply.Error);recoveryPending=false;if(recoveryAction!=null)recoveryAction.IsVisible=false;message=L.Text("MAC_PROXY_RECOVERED");SafeDiagnostics.Record("proxy-recovery","OK");UpdateStatus();}finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(authorization);}}
    Button ActionButton(string key,Action action,bool primary=false)
    {
        var b=new Button{Content=L.Text(key),MinHeight=44,Padding=new(12,8),Margin=new(2),CornerRadius=new(10),Foreground=primary?Tone("OnAccent"):Tone("Ink"),Background=primary?Tone("Accent"):Brushes.Transparent};if(primary)ButtonSurface(b,b.Background!,b.Foreground!);
        else b.AttachedToVisualTree+=(_,_)=>{
            if((b.Content is string || b.Classes.Contains("navigation-action"))&&b.GetVisualAncestors().OfType<Control>().Any(c=>c.Classes.Contains("internal-page")))FrameAction(b);
        };
        if(primary&&key is ("SAVE" or "CORE_SAVE_PROFILE"))b.Classes.Add("page-confirm");AutomationProperties.SetName(b,L.Text(key));b.Click+=(_,_)=>{try{action();}catch(Exception e){Display(e);}};return b;
    }
    void ButtonSurface(Button button,IBrush background,IBrush foreground){button.Background=background;button.Foreground=foreground;foreach(string state in new[]{"PointerOver","Pressed","Disabled"}){button.Resources["ButtonBackground"+state]=background;button.Resources["ButtonForeground"+state]=foreground;button.Resources["ButtonBorderBrush"+state]=background;}}
    Button NavButton(string key,Action action){var b=ActionButton(key,action);b.Classes.Add("navigation-action");b.MinHeight=52;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Background=route==key?palette.Glass("Selected"):Brushes.Transparent;var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=12};row.Children.Add(VectorIcon(Icons.PathFor(key),24));row.Children.Add(Label(L.Text(key),17));b.Content=row;AutomationProperties.SetAutomationId(b,"nav:"+key);return b;}
    Button IconButton(string key,string path,Action action,double size=44){var b=ActionButton(key,action);b.Width=b.Height=size;b.MinHeight=size;b.MinWidth=size;b.Padding=new(6);b.Margin=new(0);b.HorizontalContentAlignment=HorizontalAlignment.Center;b.VerticalContentAlignment=VerticalAlignment.Center;if(path=="M12,3 V5 M12,11 V13 M12,19 V21")path="M12,3 A1,1 0 1 0 12,5 A1,1 0 1 0 12,3 M12,11 A1,1 0 1 0 12,13 A1,1 0 1 0 12,11 M12,19 A1,1 0 1 0 12,21 A1,1 0 1 0 12,19";var icon=VectorIcon(path,size>64?40:24);icon.Bind(ShapePath.StrokeProperty,new Avalonia.Data.Binding("Foreground"){Source=b});b.Content=icon;return b;}
    ShapePath VectorIcon(string geometry,double size=24,string tone="Ink",bool fill=false)=>new(){Data=Geometry.Parse(geometry),Width=size,Height=size,Stretch=Stretch.Uniform,Stroke=fill?null:Tone(tone),Fill=fill?Tone(tone):null,StrokeThickness=1.8,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    TextBlock Label(string text,double size=14,string tone="Ink",bool technical=false)=>new(){Text=text,FontSize=size,Foreground=Tone(tone),Margin=new(2),TextWrapping=TextWrapping.Wrap,FlowDirection=technical?FlowDirection.LeftToRight:L.Direction,FontFamily=technical?L.TechnicalFont:L.Font};
    Border Card(Control child,double radius=18,Thickness? margin=null,double height=double.NaN)=>new(){Child=child,CornerRadius=new(radius),Padding=new(12),Margin=margin??new(0,6),Background=palette.Glass("Card"),BorderBrush=Tone("Outline"),BorderThickness=new(1),Height=height,BoxShadow=BoxShadows.Parse(palette.Dark?"0 6 20 0 #50020812":"0 6 20 0 #30485880")};
    static string Bytes(long n)=>n>=1073741824?(n/1073741824m).ToString("0.0",CultureInfo.InvariantCulture)+" GiB":n>=1048576?(n/1048576m).ToString("0.0",CultureInfo.InvariantCulture)+" MiB":n>=1024?(n/1024m).ToString("0.0",CultureInfo.InvariantCulture)+" KiB":n+" B";
    void OnKey(object? sender,KeyEventArgs e){if(e.Handled)return;if(e.Key==Key.Escape&&currentBody!=null){Back();e.Handled=true;return;}if(e.KeyModifiers.HasFlag(OperatingSystem.IsMacOS()?KeyModifiers.Meta:KeyModifiers.Control)){if(e.Key==Key.F){if(route=="SEARCH"&&currentBody?.Tag is SearchPage search)search.Input.Focus();else ShowSearch();e.Handled=true;return;}if(e.Key==Key.O){_=OpenFile();e.Handled=true;}if(e.Key==Key.OemComma){ShowSettings();e.Handled=true;}if(e.Key==Key.Q){_=Exit();e.Handled=true;}if(e.Key==Key.N){ShowAddHub();e.Handled=true;}}}
    void InstallNativeMenu()
    {
        // Avalonia.Native 12.1.6 binds each exporter to one NativeMenu identity.
        // Replacing an exported root/submenu throws in IAvnMenu.Update. Keep the
        // complete graph alive and update its properties, including language.
        void Add(NativeMenu menu,Dictionary<string,NativeMenuItem> items,string key,Func<Task> action,string? gesture=null){var item=new NativeMenuItem{Header=L.Text(key),Command=new NativeAction(action,Display)};if(gesture!=null)item.Gesture=KeyGesture.Parse(gesture);items.Add(key,item);menu.Items.Add(item);}
        Task Run(Action action){action();return Task.CompletedTask;}
        if(appNativeMenu==null&&Application.Current is {} application){
            appNativeMenu=NativeMenu.GetMenu(application);
            if(appNativeMenu==null){appNativeMenu=new();NativeMenu.SetMenu(application,appNativeMenu);}else appNativeMenu.Items.Clear();
            Add(appNativeMenu,appNativeItems,"ABOUT",()=>Run(ShowAbout));Add(appNativeMenu,appNativeItems,"SETTINGS",()=>Run(ShowSettings),"Meta+OemComma");Add(appNativeMenu,appNativeItems,"MAC_HIDE",()=>Run(Hide),"Meta+H");Add(appNativeMenu,appNativeItems,"EXIT",Exit,"Meta+Q");
        }
        if(windowNativeMenu==null){
            windowNativeMenu=new();fileNativeMenu=new();fileNativeHeading=new(){Menu=fileNativeMenu};windowNativeMenu.Items.Add(fileNativeHeading);
            Add(fileNativeMenu,fileNativeItems,"IMPORT",OpenFile,"Meta+O");Add(fileNativeMenu,fileNativeItems,"ADD_MANUAL",()=>Run(ShowManual),"Meta+N");Add(fileNativeMenu,fileNativeItems,"BACKUP_EXPORT",()=>Run(ShowBackup));NativeMenu.SetMenu(this,windowNativeMenu);
        }
        foreach(var (key,item) in appNativeItems.Concat(fileNativeItems))item.Header=L.Text(key);
        fileNativeHeading!.Header=L.Text("ADD_LINK_FILE");
    }
    void InstallTray()
    {
        if(tray!=null)return;
        try{
            tray=new TrayIcon{Menu=TrayMenu(),Icon=MenuBarMark.Icon(state.State),ToolTipText="Rovunet"};
            MacOSProperties.SetIsTemplateIcon(tray,false);
            tray.IsVisible=true;
            TrayIcon.SetIcons(Application.Current!,new TrayIcons{tray});
            trayLanguage=trayState="";
            RefreshTray();
        }catch(Exception e){tray?.Dispose();tray=null;SafeDiagnostics.Error("tray","MAC_TRAY_FAILED",e);}
    }
    string ConnectionStatusKey()=>state.State switch{
        "connected"=>"CONNECTED",
        "engine-started"=>"MAC_ENGINE_STARTED",
        _=>state.State.ToUpperInvariant()
    };
    void RefreshTray()
    {
        if(tray==null||trayLanguage==data.Language&&trayState==ConnectionStatusKey())return;
        if(trayState!=ConnectionStatusKey())tray.Icon=MenuBarMark.Icon(state.State);
        trayLanguage=data.Language;
        trayState=ConnectionStatusKey();
        string statusKey=ConnectionStatusKey();
        tray.ToolTipText="Rovunet · "+L.Text(statusKey);
        _=TrayMenu();
    }
    void Reveal(){if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Show();Activate();}
    NativeMenu TrayMenu(){
        if(trayNativeMenu==null){trayNativeMenu=new();void Add(string key,Func<Task> action){var item=new NativeMenuItem{Command=new NativeAction(action,Display)};trayNativeItems.Add(key,item);trayNativeMenu.Items.Add(item);}Add("MAC_SHOW_APP",()=>{Reveal();return Task.CompletedTask;});Add("CONNECT",ToggleConnect);Add("SETTINGS",()=>{Reveal();ShowSettings();return Task.CompletedTask;});Add("EXIT",Exit);}
        foreach(var (key,item) in trayNativeItems)item.Header=L.Text(key=="CONNECT"?(state.State=="connected"?"DISCONNECT":state.State is "connecting" or "engine-started"?"CANCEL":"CONNECT"):key);
        return trayNativeMenu;
    }
    async Task Exit(){if(exiting)return;SaveWindowSize();exiting=true;scanStop?.Cancel();tunnelScanStop?.Cancel();collectionStop?.Cancel();if(storeHealthy)await Disconnect();timer.Stop();tray?.Dispose();Close();(Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();}
    async Task<bool> Confirm(string text,CancellationToken cancellation=default,string? certificate=null)
    {
        var dialog=new Window{Title="Rovunet",Width=480,Height=400,MinHeight=200,Background=Tone("Card"),Foreground=Tone("Ink"),FontFamily=L.Font,WindowStartupLocation=WindowStartupLocation.CenterOwner};var body=new Grid{Margin=new(18),RowDefinitions=new("*,Auto,Auto"),FlowDirection=L.Direction};var content=new StackPanel{Spacing=12};
        var prompt=Label(text,16);prompt.Name="ConfirmationMessage";prompt.LineHeight=26;content.Children.Add(prompt);
        if(certificate!=null){
            var digest=Label("SHA-256\n"+string.Join(" ",certificate.Chunk(8).Select(group=>new string(group))),14,technical:true);
            digest.Name="CertificateDigest";var fingerprint=new Border{Child=digest,Margin=new(0,8,0,0),Padding=new(8),CornerRadius=new(8),BorderThickness=new(1),BorderBrush=Tone("ControlOutline"),Background=Tone("Soft")};Grid.SetRow(fingerprint,1);body.Children.Add(fingerprint);
        }
        body.Children.Add(new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});var actions=new WrapPanel{Orientation=Orientation.Horizontal,Margin=new(0,12,0,0)};var yes=ActionButton("CONFIRM",()=>dialog.Close(true),true);var no=ActionButton("CANCEL",()=>dialog.Close(false));FrameAction(no);no.IsCancel=true;actions.Children.Add(no);actions.Children.Add(yes);Grid.SetRow(actions,2);body.Children.Add(actions);dialog.Content=body;cancellation.ThrowIfCancellationRequested();
        var answer=dialog.ShowDialog<bool>(this);
        using var registration=cancellation.Register(()=>Dispatcher.UIThread.Post(()=>dialog.Close(false)));
        bool accepted=await answer;cancellation.ThrowIfCancellationRequested();return accepted;
    }
}
