using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Rovunet.Core;
namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    string ProbeResultText(AgentReply reply)=>reply.Verified?L.Text(reply.ProbeFallbackUsed?"TEST_OK_FALLBACK":"TEST_OK"):reply.ProbeFailureType=="tls-stream-closed"?L.Text("PROBE_TLS_STREAM_CLOSED36"):reply.Error.Length==0?L.Text("TEST_UNCONFIRMED"):reply.Error=="SSH_TRUST_REQUIRED"?L.Text("TEST_IDENTITY_PENDING"):L.Text(reply.Error);
    TrayIcon? tray;
    TaskCompletionSource? operationDone;
    bool connectCancelled, reportingError;
    Profile? activeProfileValue;
    Profile? activeProfile {get=>activeProfileValue;set {if(activeProfileValue?.Id!=value?.Id||activeProfileValue?.Raw!=value?.Raw)routeGeneration.Advance();activeProfileValue=value;}}
    DateTimeOffset connectedSince;
    readonly DispatcherTimer durationTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    TextBlock globalStatus = null!, durationValue = null!, pathValue = null!, protocolValue = null!, lastTestValue = null!, notice = null!;
    TextBlock httpAddress = null!, socksAddress = null!;
    Button copyHttp = null!, copySocks = null!, verify = null!;
    ProgressBar connectingProgress = null!;
    ScrollViewer mainScroll = null!;
    TextBox search = null!;
    string cardsSignature = "";
    readonly List<RowView> rows = [];
    readonly List<GroupView> groups = [];
    readonly Queue<string> safeEvents = [];
    sealed class RowView
    {
        public required Profile Profile;
        public required Border Tile;
        public required RadioButton Select;
        public required MenuItem Connect;
        public required TextBlock Result;
        public required TextBlock Timing;
        public required TextBlock DirectTiming;
        public required TextBlock DirectLabel;
        public required TextBlock Protocol;
        public required MenuItem Edit;
        public required MenuItem Delete;
    }
    sealed class GroupView
    {
        public string FlagCode = "";
        public required string Key;
        public required List<Profile> Members;
        public required List<Profile> AllMembers;
        public required Border Card;
        public required StackPanel Paths;
        public required Button Toggle;
        public required Button Connect;
        public required Border Header;
        public required TextBlock Summary;
        public StackPanel? Details26;
        public TextBlock? ClosedStatus26;
        public FrameworkElement? ClosedLine26;
        public required TextBlock Account;
        public AccountQuotaTile? Quota;
        public required ContextMenu Menu;
        public required Button Test;
        public required Button Stop;
        public required Button More;
        public required ProgressBar Progress;
    }
    Border Card(UIElement child, Thickness? margin = null) => new ElevatedBorder() { Child = child, Background = GlassSurface("Card"), CornerRadius = new(18), Padding = new(12), Margin = margin ?? new(0, 0, 0, 14), BorderBrush = GlassEdge(Tone("Outline")), BorderThickness = new(1) };
    static TextBlock Technical(TextBlock text) { text.FlowDirection = FlowDirection.LeftToRight; text.FontFamily = new("Consolas, Segoe UI");text.FontWeight=FontWeights.SemiBold; return text; }
    System.Windows.Shapes.Path shieldOutline = null!, shieldMark = null!;
    TextBlock trafficUp = null!, trafficDown = null!, trafficTotal = null!, trafficRecorded = null!, latencyAge = null!;
    System.Windows.Shapes.Polyline trafficLine = null!;
    Border BuildShield(double size, bool connection = false)
    {
        var frame=new System.Windows.Shapes.Path{Data=(Geometry)Application.Current.FindResource("Shield_disconnected"),Fill=Accent};
        var mark=new System.Windows.Shapes.Path{Data=(Geometry)Application.Current.FindResource("ShieldCheck"),Stroke=Accent,StrokeThickness=2.1,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Visibility=Visibility.Collapsed};
        if(connection){shieldOutline=frame;shieldMark=mark;}
        var grid=new Grid{Width=24,Height=24};grid.Children.Add(frame);grid.Children.Add(mark);
        return new Border{Width=size,Height=size,CornerRadius=new(13),Background=Tone("Selected"),Padding=new(8),Child=new Viewbox{Child=grid},FlowDirection=FlowDirection.LeftToRight};
    }
    Button IconButton(string key, string geometry, Action action)
    {
        var b = Button(key, action); b.Template=(ControlTemplate)Application.Current.FindResource("IconButtonTemplate"); b.ToolTip = L.Text(key); b.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse(geometry), Stroke = Tone("Ink"), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 17, Height = 17, Stretch = Stretch.Uniform }; b.Padding = new(7); b.MinHeight = 44; return b;
    }
    bool darkTheme;
    bool compactLayout;
    bool IsAmoled => data.Theme == "amoled";
    bool EffectiveDark()
    {
        if(data.Theme!="system")return data.Theme is "dark" or "amoled";
        try{return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;}catch{return false;}
    }
    void SetTheme(string mode)
    {
        string old=data.Theme;data.Theme=mode;try{Save();}catch{data.Theme=old;throw;}ApplyTheme();Build();
    }
    // The same eight accent identities as Android, retuned for the Windows
    // palette: deeper in light, brighter in dark, with matching soft chip tones.
    static readonly (string Value,string Key,string Light,string Dark,string SelectedLight,string SelectedDark)[] Accents27 =
    [
        ("default","ACCENT_DEFAULT","#5B4EA8","#B3A6FF","#ECEAFB","#272347"),
        ("teal","ACCENT_TEAL","#0F7C74","#5FD9CC","#E1F6F3","#1B3A38"),
        ("blue","ACCENT_BLUE","#2A64C9","#8FB9FF","#E4EEFC","#1C2C46"),
        ("violet","ACCENT_VIOLET","#7A45C9","#C9A9FF","#F0E6FB","#2F2547"),
        ("rose","ACCENT_ROSE","#B23A6B","#FF9EC2","#FCE6EE","#42222F"),
        ("amber","ACCENT_AMBER","#9B6410","#F2C65A","#FBF0D8","#3D3018"),
        ("green","ACCENT_GREEN","#1E7B44","#74E29E","#E1F5E8","#1D3A29"),
        ("slate","ACCENT_SLATE","#48556B","#B0BED6","#E7EAF1","#262C37")
    ];
    static (string Value,string Key,string Light,string Dark,string SelectedLight,string SelectedDark) Accent27(string value) =>
        Accents27.FirstOrDefault(a=>a.Value==value, Accents27[0]);
    void SetAccent(string value)
    {
        string old=data.AccentColor;data.AccentColor=value;
        try{Save();}catch{data.AccentColor=old;throw;}
        ApplyTheme();Build();
    }
    void ToggleTheme()=>SetTheme(darkTheme?"light":"dark");
    void OnPreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs args)
    {
        if(data.Theme!="system" && args.Category!=Microsoft.Win32.UserPreferenceCategory.Accessibility)return;
        Dispatcher.BeginInvoke(()=>{if(!closing && IsLoaded){ApplyTheme();Build();}});
    }
    void SetState(AgentReply value)
    {
        if(state.State!=value.State||state.HttpPort!=value.HttpPort||state.SocksPort!=value.SocksPort)routeGeneration.Advance();
        state = value;RefreshRoutingTimer28(); RefreshLocalProxyPanels19(); if (connectionText == null) return; UpdateSleepTimer();
        if(addButton!=null)addButton.IsEnabled=!busy&&!closing;
        connectionText.Text = L.Text(value.State.ToUpperInvariant()); globalStatus.Text = connectionText.Text;
        Brush color = ConnectionInk28(value.State);
        var display=value.State is "connected" or "connecting" or "disconnecting" or "error"?value.State:"disconnected";
        shieldOutline.Data=(Geometry)Application.Current.FindResource("Shield_"+display);shieldOutline.Fill=color;shieldMark.Stroke=color;shieldMark.Visibility=value.State=="connected"?Visibility.Visible:Visibility.Collapsed;
        detail.Text = L.Text(value.State switch { "connected" => ConnectionDetailKey(), "connecting" => "CONNECTING_HINT", "disconnecting" => "DISCONNECTING_HINT", "error" => "ERROR_HINT", _ => "CONNECTION_IDLE" });
        if (value.State == "connected") detail.Text = (activeProfile ?? Selected)?.Name + " · " + (activeProfile ?? Selected)?.Protocol;
        connectionText.Foreground = globalStatus.Foreground = color;detail.Foreground=value.State=="error"?Red:Muted;
        string key = value.State == "connected" ? "DISCONNECT" : value.State == "connecting" ? "CANCEL" : "CONNECT";
        if (connect != null) { AutomationProperties.SetName(connect, L.Text(key)); connect.IsEnabled = !closing && (value.State is "connecting" or "connected" || !busy); }
        if (verify != null) verify.IsEnabled = !busy && value.State == "connected";
        RefreshHero();
        proxy.IsEnabled = !busy && value.State is not ("connected" or "connecting" or "disconnecting");
        connectingProgress.Visibility = value.State is "connecting" or "disconnecting" ? Visibility.Visible : Visibility.Collapsed;
        httpAddress.Text = value.State == "connected" && value.HttpPort > 0 ? "127.0.0.1:" + value.HttpPort.ToString(CultureInfo.InvariantCulture) : "—";
        socksAddress.Text = value.State == "connected" && value.SocksPort > 0 ? "127.0.0.1:" + value.SocksPort.ToString(CultureInfo.InvariantCulture) : "—";
        copyHttp.IsEnabled = value.State == "connected" && value.HttpPort > 0; copySocks.IsEnabled = value.State == "connected" && value.SocksPort > 0;
        pathValue.Text = value.State == "connected" ? activeProfile?.Name ?? Selected?.Name ?? "—" : "—"; pathValue.ToolTip = pathValue.Text;
        protocolValue.Text = value.State == "connected" ? activeProfile?.Protocol ?? Selected?.Protocol ?? "—" : "—";
        lastTestValue.Text = value.State == "connected" && value.Verified ? value.ElapsedMs.ToString(CultureInfo.InvariantCulture) + " ms" : "—";
        if (value.State == "connected") { if (connectedSince == default) connectedSince = DateTimeOffset.UtcNow;BeginTrafficSampling(); durationTimer.Start(); } else durationTimer.Stop(); RefreshDuration();
        string code = value.Error.Length > 0 ? value.Error : lastError;
        errorText.Visibility = code.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        errorText.Foreground=MessageInk28(code);
        errorText.Text = code.Length > 0 ? (HttpsProbePolicy.Unconfirmed(code)?L.Text("TEST_UNCONFIRMED")+" · ":"")+L.Text(code) + " · " + ErrorHelp(code) : "";
        errorText.Visibility = code.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (code.Length > 0 && (safeEvents.Count == 0 || !safeEvents.Last().EndsWith(" " + code, StringComparison.Ordinal))) { safeEvents.Enqueue(DateTimeOffset.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + code); while (safeEvents.Count > 3) safeEvents.Dequeue(); }
        if(value.State!="connected")rates=new(null,null);RefreshTrafficText();
        tray?.Update(value.State=="connected"?"connected":value.State=="error"||value.State=="disconnected"&&code.Length>0&&code!="CANCELLED"?"error":value.State,CanConnectFromTray20(),busy);
        RefreshPowerButton(); RefreshCards();
    }
    void RefreshDuration() { if (durationValue != null) durationValue.Text = state.State == "connected" ? (DateTimeOffset.UtcNow - connectedSince).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture) : "—"; }
    void RefreshCards()
    {
        RefreshHero();
        if (cards == null) return; string query = search?.Text.Trim() ?? "";
        bool MatchesQuery(Rovunet.Core.Profile p) => query.Length == 0 || p.CountryCode.Equals(query,StringComparison.OrdinalIgnoreCase) ||
                CountryName(p.CountryCode).Contains(query,StringComparison.CurrentCultureIgnoreCase) ||
                p.CountryCode.Length>0 && CountryTag.Display(p.CountryCode)==query || p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || p.Protocol.Contains(query, StringComparison.OrdinalIgnoreCase) || p.CollectionName.Contains(query, StringComparison.CurrentCultureIgnoreCase);
        foreach (var row in rows)
        {
            var p = row.Profile; bool selected = p.Id == data.SelectedId; row.Select.IsChecked = selected; row.Select.IsEnabled = !busy;
            bool activePath=state.State=="connected"&&activeProfile?.Id==p.Id;
            row.Tile.Background = GlassSurface(selected||activePath ? "Selected" : "Soft"); row.Tile.BorderBrush = GlassEdge(activePath?Green:Tone(selected?"Accent":"Outline"));
            row.Protocol.Text = p.Protocol + (activePath ? " · " + L.Text("CONNECTED") : ""); row.Protocol.Foreground=activePath?Green:Muted;
            bool connectedPath=state.State=="connected"&&activeProfile?.Id==p.Id;row.Connect.Header=L.Text(connectedPath?"DISCONNECT":"CONNECT");row.Connect.IsEnabled = !busy&&(connectedPath||p.CanConnect); row.Edit.IsEnabled = !busy; row.Delete.IsEnabled = !busy && state.State != "connected";
            bool visible = MatchesQuery(p); row.Tile.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            RenderProfileProbe(row);
        }
        foreach (var group in groups)
        {
            bool open = data.OpenCollectionId==group.Key; bool reveal=open&&group.Paths.Visibility!=Visibility.Visible;group.Paths.Visibility = open ? Visibility.Visible : Visibility.Collapsed;if(reveal)Reveal(group.Paths); group.Toggle.Content = new System.Windows.Shapes.Path {Data=Geometry.Parse(open?"M4,16 L12,8 L20,16":"M4,8 L12,16 L20,8"),Stroke=Tone("Ink"),StrokeThickness=1.7,Width=16,Height=10,Stretch=Stretch.Uniform}; group.Toggle.ToolTip=L.Text(open?"HIDE_PATHS":"SHOW_PATHS"); group.Connect.IsEnabled = (state.State is "connected" or "connecting" && group.AllMembers.Any(p=>p.Id==ConnectionOwner17?.Id)) || !busy && CountryTestScope(group.AllMembers).Any(p=>p.CanConnect);
            bool selectedCollection=group.Members.Any(p=>p.Id==data.SelectedId);bool activeCollection=group.AllMembers.Any(p=>p.Id==ConnectionOwner17?.Id);group.Header.BorderBrush=group.Card.BorderBrush=GlassEdge(activeCollection&&state.State=="connected"?Green:selectedCollection?Accent:Tone("Outline")); if(group.Connect.Content is System.Windows.Shapes.Path icon)icon.Stroke=activeCollection&&state.State=="connected"?Green:Tone("Ink"); string action=activeCollection&&state.State=="connecting"?"CANCEL":activeCollection&&state.State=="connected"?"DISCONNECT":"CONNECT";group.Connect.ToolTip=L.Text(action);AutomationProperties.SetName(group.Connect,L.Text(action));
            var results=group.Members.Select(p=>(p,m:data.Measurements.GetValueOrDefault(p.Id))).Where(x=>x.m!=null&&LatestRound(x.p,x.m)).Select(x=>x.m!).ToArray();int passed=results.Count(m=>m.Verified),unknown=results.Count(m=>!m.Verified&&HttpsProbePolicy.Unconfirmed(m.Error));group.Summary.Text=string.Format(CultureInfo.CurrentCulture,L.Text("COLLECTION_RESULT_COUNTS"),passed,results.Length-passed-unknown,group.Members.Count-results.Length)+(unknown>0?" · "+string.Format(L.Text("GROUP_UNCONFIRMED_COUNT"),unknown):"");if(group.Members.Count==0)group.Summary.Text=L.Text("COUNTRY_NO_MATCH");group.Summary.Visibility=results.Length>0||group.Members.Count==0?Visibility.Visible:Visibility.Collapsed;
            RefreshCollectionMenu(group.Menu,group.AllMembers);OrderPinnedPaths(group);
            UpdateAccountQuota(group);
            group.Card.Visibility = query.Length == 0 || group.Members.Any(MatchesQuery) ? Visibility.Visible : Visibility.Collapsed;
            RenderCollectionProgress(group);
            RefreshCollectionLayout26(group,open);
        }
        PromoteActive23();
        ApplyUsageOrder17();
        QueueHtml29();
        ScheduleStatusExpiry();
    }

    void ScheduleStatusExpiry()
    {
        statusExpiry.Stop();
        var now = DateTimeOffset.UtcNow;
        var pending = statuses.Values.Select(s => 901 - Stopwatch.GetElapsedTime(s.ReceivedTick).TotalSeconds)
            .Concat(data.Measurements.Values.Select(m => 901 - (now - m.SampledAt).TotalSeconds))
            .Concat(data.PingMeasurements.Where(p => livePings29.Contains(p.Key)).Select(p => 901 - (now - p.Value.SampledAt).TotalSeconds))
            .Where(seconds => seconds > 0).ToArray();
        if (pending.Length == 0) return;
        statusExpiry.Interval = TimeSpan.FromSeconds(pending.Min());
        statusExpiry.Start();
    }

    void RenderProfileProbe(RowView row)
    {
        var p = row.Profile;
        // An imported or reloaded store may already have the tunnel result
        // before any in-session measurements are available. Keep it muted.
        if(!measurements.TryGetValue(p.Id,out var measured)&&data.Measurements.TryGetValue(p.Id,out var history))
            measured=new(){Verified=history.Verified,ElapsedMs=history.ElapsedMs,Error=history.Error,ProbeStage=history.Stage,ProbeFallbackUsed=history.ProbeFallbackUsed};
        bool has=measured!=null;
        row.Result.Visibility = row.Timing.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        if (measured != null)
        {
            data.Measurements.TryGetValue(p.Id, out var saved);
            bool fresh = saved != null && liveMeasurements.Contains(p.Id) && LatestRound(p, saved)
                && UiPolicy.MeasurementFresh(saved.SampledAt, DateTimeOffset.UtcNow);
            row.Result.Text = ProbeResultText(measured);
            if (saved?.Attempts > 1) row.Result.Text += " · " + saved.Passes + "/" + saved.Attempts;
            if (!fresh) row.Result.Text += " · " + L.Text("RESULT_STALE");
            row.Result.Foreground = ProbeInk28(measured, fresh);
            row.Result.ToolTip = row.Result.Text;
            row.Timing.Foreground = fresh && measured.Verified ? Green : Muted;
            row.Timing.Text = measured.Verified ? measured.ElapsedMs.ToString(CultureInfo.InvariantCulture) + " ms" : "—";
            row.Timing.ToolTip = L.Text("TUNNEL_LATENCY_TOOLTIP") + (saved == null ? "" : "\n" + saved.SampledAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        }
        RenderCollectionRow(row);
        RenderPing29(row);
        if (state.State == "connected" && activeProfile?.Id == p.Id)
            RenderActiveLatency(row);
    }

    void RefreshProbeRow(Profile profile, CollectionRun? run = null)
    {
        var row = rows.Find(view => view.Profile.Id == profile.Id);
        if (row != null) RenderProfileProbe(row);
        var group = run == null ? null : groups.Find(view => view.Key == run.Key);
        if (group != null) UpdateCollectionProgress(group, run!);
        QueueHtmlProbe(row, group, live: run == null);
    }

    static System.Windows.Shapes.Path FilledMoreIcon28()
    {
        var geometry=new GeometryGroup();foreach(double y in new[]{4d,10d,16d})geometry.Children.Add(new EllipseGeometry(new Point(10,y),2,2));geometry.Freeze();
        var dots=new System.Windows.Shapes.Path{Data=geometry,Width=20,Height=20,Stretch=Stretch.None,IsHitTestVisible=false,SnapsToDevicePixels=true};dots.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Ink");
        return dots;
    }
    Button MoreButton(ContextMenu menu)
    {
        var button=Button("MORE",()=>{});button.Width=button.Height=44;button.Padding=new(8);button.Tag="CARD_MORE";
        button.Template=(ControlTemplate)Application.Current.FindResource("IconButtonTemplate");button.Content=FilledMoreIcon28();button.ToolTip=L.Text("MORE");button.ContextMenu=menu;button.Click+=(_,_)=>{menu.PlacementTarget=button;menu.IsOpen=true;};return button;
    }
    void SwitchPath(Profile p)
    {
        if (busy || !SupportPolicy.Allowed(p, data.IncludeExperimental)) return;
        CancelRouting28();
        _ = Run(async () => {
            var previous = fullTunSession && state.State=="connected" && state.Verified ? activeProfile : null;
            if (client!=null || fullTunSession) await DisconnectForSwitch();
            if (connectCancelled || closing) return;
            var oldId=data.SelectedId;
            data.SelectedId=p.Id;
            try { Save(); } catch { data.SelectedId=oldId; throw; }
            await Connect();
            if (previous==null || previous.Id==p.Id || !fullTunSession || state.Verified ||
                connectCancelled || closing || !data.Profiles.Any(row=>row.Id==previous.Id)) return;
            await DisconnectForSwitch();
            if (connectCancelled || closing) return;
            data.SelectedId=previous.Id;
            try { Save(); } catch { data.SelectedId=p.Id; throw; }
            await Connect();
            if (state.State=="connected" && fullTunSession && state.Verified)
                Notify(L.Text("TEST_UNCONFIRMED")+" · "+p.CollectionName+" "+p.Name+" → "+L.Text("CONNECTED")+" · "+previous.CollectionName+" "+previous.Name);
        });
    }
    void Notify(string text,Brush? ink=null) { if (notice != null) { notice.Text = text;notice.Foreground=ink??Green; notice.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;QueueHtml29(); } }
    string ErrorHelp(string code) => L.Text(code switch { "SLIP_CERT_REQUIRED" or "SLIP_CERT_INVALID" => "ACTION_CERT", "SSH_TRUST_REQUIRED" or "SSH_KEY_CHANGED" => "SSH_TRUST_HINT", "PROXY_RECOVERY_CONFLICT" or "RECOVERY_REQUIRED" or "PROXY_RECOVERY_FAILED" => "ACTION_RECOVER", "INVALID_IMPORT" => "IMPORT_HINT", _ => "ACTION_CONNECTION" });
    void SaveWindowSize() { if (WindowState == WindowState.Normal) { data.WindowWidth = ActualWidth; data.WindowHeight = ActualHeight; } try { Save(); } catch { lastError = "SAVE_FAILED"; } }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    public void ShowExisting() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle); }
    void RequestDisconnect()
    {
        certificateStop29?.Cancel();
        tunProbeLifetime?.Cancel();
        CancelRouting28(true);
        poolStop?.Cancel();
        if (busy) { timerDisconnectClient = client; connectCancelled = true; testStop?.Cancel(); AbortCollectionProbes(); client?.Abort(); }
        else _ = Run(Disconnect);
    }
    public async Task ExitApplication()
    {
        if (closing) return; closing = true; certificateStop29?.Cancel();CancelRouting28(true);ShowExisting(); SaveWindowSize(); poolStop?.Cancel(); testStop?.Cancel(); AbortCollectionProbes();
        if(!await CloseNavigation()){closing=false;return;}
        if (busy) { connectCancelled = true; tunProbeLifetime?.Cancel(); client?.Abort(); if (operationDone != null) { try { await operationDone.Task.WaitAsync(TimeSpan.FromSeconds(35)); } catch { closing = false; lastError = "RECOVERY_REQUIRED"; SetState(state); return; } } }
        SetState(new() { State = "disconnecting" });
        try { await Disconnect(); allowClose = true; Close(); }
        catch { closing = false; lastError = "RECOVERY_REQUIRED"; SetState(new() { State = "error", Error = lastError }); }
    }
    public async Task RecoverUiError()
    {
        if (reportingError) return; reportingError = true; testStop?.Cancel(); AbortCollectionProbes(); client?.Abort();
        try { if (operationDone != null && !operationDone.Task.IsCompleted) await operationDone.Task.WaitAsync(TimeSpan.FromSeconds(35)); await Disconnect(); }
        catch { lastError = "RECOVERY_REQUIRED"; }
        finally { lastError = lastError.Length > 0 ? lastError : "UNEXPECTED_ERROR"; SetState(new() { State = "error", Error = lastError }); Info("ERROR", L.Text(lastError)); reportingError = false; }
    }
    void ApplyTheme()
    {
        if(!Application.Current.Resources.Contains("DesktopChromeLoaded")){
            var chrome=new ResourceDictionary{Source=new Uri("/Rovunet;component/DesktopStyles.xaml",UriKind.Relative)};
            foreach(System.Collections.DictionaryEntry entry in chrome)Application.Current.Resources[entry.Key]=entry.Value;
            Application.Current.Resources["DesktopChromeLoaded"]=true;
        }
        if(!Application.Current.Resources.Contains("Appearance18Loaded")){
            var skin=new ResourceDictionary{Source=new Uri("/Rovunet;component/Appearance18.xaml",UriKind.Relative)};
            foreach(System.Collections.DictionaryEntry entry in skin)Application.Current.Resources[entry.Key]=entry.Value;
            var raised=new Style(typeof(Button),(Style)Application.Current.FindResource(typeof(Button)));raised.Setters.Add(new Setter(Control.TemplateProperty,Application.Current.FindResource("RaisedButtonTemplate")));Application.Current.Resources[typeof(Button)]=raised;
            Application.Current.Resources["Appearance18Loaded"]=true;
        }
        glassSurfaces.Clear();
        darkTheme = EffectiveDark();
        ApplyApprovedPalette21();
        if (SystemParameters.HighContrast) foreach (var (key, brush) in new (string, Brush)[] { ("Bg", SystemColors.WindowBrush), ("Card", SystemColors.WindowBrush), ("Soft", SystemColors.WindowBrush), ("Sidebar", SystemColors.WindowBrush), ("Ink", SystemColors.WindowTextBrush), ("Muted", SystemColors.WindowTextBrush), ("Accent", SystemColors.HighlightBrush), ("Selected", SystemColors.WindowBrush), ("Outline", SystemColors.WindowTextBrush), ("Green", SystemColors.WindowTextBrush), ("Red", SystemColors.WindowTextBrush), ("Amber", SystemColors.WindowTextBrush) }) Application.Current.Resources[key] = brush;
        if(SystemParameters.HighContrast)Application.Current.Resources["ScanCyan"]=SystemColors.WindowTextBrush;
        Application.Current.Resources["PageBg"]=HomeBackdrop();
        ApplyUnifiedSurfaces25();
    }
}
