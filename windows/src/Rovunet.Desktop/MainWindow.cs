using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed partial class MainWindow : Window
{
    readonly UserData data;
    readonly bool fixtureMode;
    readonly Dictionary<string, StatusSnapshot> statuses = [];
    readonly Dictionary<string, string> statusBodies = [];

    readonly System.Windows.Threading.DispatcherTimer statusExpiry = new();
    readonly RouteGeneration routeGeneration=new();
    AgentClient? agentClientValue;
    AgentClient? client { get=>agentClientValue;set {if(!ReferenceEquals(agentClientValue,value)){routeGeneration.Advance();agentClientValue=value;}} }
    AgentReply state = new();
    StackPanel cards = null!; TextBlock connectionText = null!, detail = null!, errorText = null!; Button connect = null!;
    Border shield = null!; CheckBox proxy = null!; bool busy, closing, allowClose;
    AgentClient? lostClient;
    NetworkTunSession? tunSession;
    SmartTun26? smartTun26;
    bool fullTunSession;
    CancellationTokenSource? tunProbeLifetime;
    string lastError = ""; long lastConnectMs, lastDisconnectMs;
    public static string Version => Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.1.1-preview.1";
    static Brush Tone(string key) => (Brush)Application.Current.FindResource(key);
    static Brush Muted => Tone("Muted");
    static Brush Accent => Tone("Accent");
    static Brush Green => Tone("Green");
    static Brush Red => Tone("Red");
    static Brush Amber => Tone("Amber");
    public MainWindow(UserData data, bool uiSmoke = false)
    {
        
        this.data = data; if(data.LiveLatencyRevision<1){data.LiveLatency=true;data.LiveLatencyRevision=1;} fixtureMode=uiSmoke; Title = uiSmoke ? "Rovunet — UI fixture" : "Rovunet"; allowClose = uiSmoke;
        if(!fixtureMode)warmRenderer25=PrepareRenderer25();
        if(!fixtureMode)RetireOfficialFree();
        NormalizeCollections26();
        foreach(var p in data.Profiles)if(SshHostKey.Required(p)&&data.SshKeys.ContainsKey(p.Id)&&!data.SshKeyScopes.ContainsKey(p.Id))data.SshKeyScopes[p.Id]=SshHostKey.Scope(p);
        Style = (Style)Application.Current.FindResource(typeof(Window));
        
        var area = SystemParameters.WorkArea;
        
        Width = UiPolicy.WindowSize(data.WindowWidth > 0 ? data.WindowWidth : 560, area.Width, 560);
        Height = UiPolicy.WindowSize(Math.Max(data.WindowHeight,680), area.Height, 680);
        MinWidth = Math.Min(480, Width); MinHeight = Math.Min(560, Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        foreach(var sub in data.Subscriptions){
            if(sub.Usage!=null)subscriptionUsage20[sub.Id]=sub.Usage;
            if(sub.StatusBody.Length>0||sub.StatusSchemaVersion==2||V2Feed21(sub.Url))LoadPrivateStatus21(sub);
            else if(sub.Usage!=null){try{statuses[sub.Id]=sub.Usage.Snapshot(sub.Id);}catch{}}
        }
        ApplyTheme();Build();WireAdaptiveBounds21();
        SizeChanged += (_, args) => {
            if (!args.WidthChanged || closing) return;
            if (htmlReady29) ResizeHtml41(args.NewSize.Width);
            else if (NavigationDepth > 0) ResizeInnerPage(args.NewSize.Width);
            else if ((args.NewSize.Width < ContextThreshold) != compactLayout) RebuildForResize();
        };
        SizeChanged += (_, args) => {
            if (!args.HeightChanged || closing || heroCard19 == null) return;
            if (htmlReady29) nativeLayoutDeferred41 = true;
            else RefreshHeroCollapse19();
        };
        foreach (var (id, m) in data.Measurements) measurements[id] = new() { Verified = m.Verified, ElapsedMs = m.ElapsedMs, Error = m.Error, ProbeStage=m.Stage,ProbeFallbackUsed=m.ProbeFallbackUsed };
        RefreshCards();
        Loaded += async (_, _) =>
        {
            // Do not let feed imports contend with WebView creation and first navigation.
            Task renderer = WantsHtml29 ? StartHtml29() : Task.CompletedTask;
            if (uiSmoke) return;
            try { tray = new TrayIcon(ShowExisting, ToggleTrayConnection, () => _ = ExitApplication()); }
            catch { data.CloseToTray = false; lastError = "TRAY_UNAVAILABLE"; }
            if(Recovery.NeedsStartupAgent())await Run(async () => await AgentClient.Recover());
            await renderer;
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            if(closing)return;
            usageRefresh20.Tick+=async(_,_)=>await RefreshAllUsage20();usageRefresh20.Start();
            _ =RefreshStartupCards23();
        };
        Closing += (_, e) =>
        {
            if(!closing&&NavigationDepth>0){e.Cancel=true;pageStack[^1].Close();return;}
            if (allowClose) return;
            e.Cancel = true;
            if (data.CloseToTray && tray != null && !closing) { SaveWindowSize(); Hide(); tray.HiddenNotice(); }
            // ExitApplication may Show or Close the window. WPF disallows
            // both while a Closing event is being dispatched.
            else if(!closing) _ = Dispatcher.InvokeAsync(ExitApplication);
        };
        Closed += (_, _) => { usageRefresh20.Stop();usageLifetime20.Cancel();statusExpiry.Stop(); durationTimer.Stop();CancelRouting28(true); CancelSleepTimer(); tray?.Dispose(); SystemEvents.PowerModeChanged -= OnPower;SystemEvents.UserPreferenceChanged-=OnPreferenceChanged; };
        if (!uiSmoke) {SystemEvents.PowerModeChanged += OnPower; SystemEvents.UserPreferenceChanged+=OnPreferenceChanged;}
        statusExpiry.Tick += (_, _) => { statusExpiry.Stop(); RefreshCards(); };
        sleepTicker.Tick += (_, _) => TickSleepTimer();
        durationTimer.Tick += async (_, _) => { RefreshDuration(); RefreshTrafficText(); await PollTelemetry(); };
        routingTimer28.Tick+=async(_,_)=>await TickRouting28();
        // The counter clock belongs to the connection, including browser/tray use.
        Activated += (_, _) => { if (state.State == "connected") { durationTimer.Start(); RefreshTrafficText(); } };
        SourceInitialized += (_, _) => UpdateTitleTheme();
        PreviewKeyDown += (_, e) =>
        {
            if(NavigationDepth>0)return;
            if(e.Key==Key.Escape&&currentCollection is {Running:true}){CancelCollectionTest();e.Handled=true;return;}
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { ShowSearch(); e.Handled=true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.OemComma) { SettingsDialog(); e.Handled = true; }
            if (e.Key == Key.F5) { ProbeDialog(); e.Handled = true; }
            if (e.Key == Key.F1) { Help(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.I or Key.N) { ImportDialog(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D) { RequestDisconnect(); e.Handled = true; }
        };
    }
    void OnPower(object sender, PowerModeChangedEventArgs e)
    { if (e.Mode == PowerModes.Suspend) Dispatcher.Invoke(() => { _ = SuspendConnection(); }); }
    async Task SuspendConnection()
    {
        if (closing) return;
        timerDisconnectClient = client; // Intentional stop also covers OS suspend.
        RequestDisconnect();
        try
        {
            if (operationDone != null && !operationDone.Task.IsCompleted) await operationDone.Task.WaitAsync(TimeSpan.FromSeconds(35));
            if (!closing && (client != null || state.State != "disconnected")) await Run(Disconnect);
        }
        catch { lastError = "RECOVERY_REQUIRED"; SetState(new() { State = "error", Error = lastError }); }
    }
    TextBlock Text(string value, double size = 14, Brush? brush = null) => new() { Text = value, FontSize = Typography.Size(size),FontWeight=Typography.Body, Foreground = brush ?? (Brush)FindResource("Ink"), Margin = new(4, 3, 4, 3), TextWrapping = TextWrapping.Wrap };
    Action<Exception>? uiEventError15;
    Button Button(string key, Action action, bool primary = false)
    {
        var b = new Button { Uid=key, Content = L.Text(key), HorizontalAlignment = HorizontalAlignment.Stretch, BorderThickness = new(1), BorderBrush = GlassEdge(Tone("Outline")), Background = GlassSurface("Selected") };
        if (primary) { b.Background = Accent; b.Foreground = SystemParameters.HighContrast ? SystemColors.HighlightTextBrush : darkTheme ? Tone("Bg") : Brushes.White; b.FontWeight = FontWeights.SemiBold; }
        b.Click += (_, _) => { try { action(); } catch (Exception e) { if(fixtureMode)uiEventError15?.Invoke(e);lastError = e is SafeError se ? se.Code : "UNEXPECTED_ERROR"; if (errorText != null) SetState(state); } }; System.Windows.Automation.AutomationProperties.SetName(b, L.Text(key)); return b;
    }
    void Save() { if(fixtureMode){storeSaveFixture28?.Invoke();return;}PrivateStore.Save("profiles.dpapi", data); }
    // Which card is chosen or open is a view preference: paint it at once and let
    // the encrypted file land in the background, so a tap never waits on the disk.
    // Fixtures keep the synchronous path so they can assert the written store.
    void SaveView() { if(fixtureMode){Save();return;}PrivateStore.SaveInBackground(PrivateStore.Root,"profiles.dpapi",data); }
    Profile? Selected => data.Profiles.FirstOrDefault(p => p.Id == data.SelectedId);
    async Task Run(Func<Task> operation)
    {
        if (fixtureMode && !networkFixtureMode && routingConnectFixture28==null || busy || closing) return; busy = true; operationDone = new(TaskCreationOptions.RunContinuationsAsynchronously); lastError = ""; SetState(state);
        try { await operation(); }
        catch (Exception e) { if (connectCancelled && client == null && (e is OperationCanceledException || e is SafeError { Code: "AGENT_FAILED" or "CANCELLED" })) { lastError = ""; SetState(new()); } else { lastError = connectCancelled ? "CANCELLED" : e is SafeError se ? se.Code : "UNEXPECTED_ERROR"; if (state.State == "connecting" || state.State == "connected" && client == null) SetState(new() { State = "error", Error = lastError }); } }
        finally { busy = false; connectCancelled = false; operationDone?.TrySetResult(); SetState(state); BuildCards(); if (lostClient != null && !closing) await Run(HandleLost); _=TickRouting28(); }
    }
    async Task Connect()
    {
        var p = Selected ?? throw new SafeError("SELECT_PATH");connectionAttempt28=p; string support = SupportPolicy.Reason(p, data.IncludeExperimental); if (support.Length > 0) throw new SafeError(support); if(fixtureMode&&routingConnectFixture28!=null){await routingConnectFixture28(p);return;} ResetTelemetry();
        var resolverPlan = GlobalResolvers.ForConnection(p, data.GlobalResolverEnabled, data.GlobalResolverList);
        p = resolverPlan.Effective;
        if (resolverPlan.Notice.Length > 0) lastError = resolverPlan.Notice;
        SetState(new(){State="connecting"});
        if(p.OvpnConfig.Length>0 && data.SystemTun && (data.TunKillSwitch||data.SplitTunnelApps.Count!=0))throw new SafeError("TUN_START_FAILED");
        if(p.OvpnConfig.Length==0&&data.SystemTun&&!await NetworkTunClient.Available(CancellationToken.None))throw new SafeError("TUN_SERVICE_UNAVAILABLE");
        await PrepareAutomaticCertificates29(p);
        p = await ApplyDnsPool(p);
        string slipPin = StoredSlipPin(p);
        if (TransportPlan.UsesSlip(p.Raw) && slipPin.Length == 0)throw new SafeError("CERT_AUTO_UNAVAILABLE");
        // Synthetic UI fixtures must not contend with the owner's network lease or recovery journal.
        client = new AgentClient(probeOnly:fixtureMode&&networkFixtureMode); var current = client;
        client.Lost += () => Dispatcher.BeginInvoke(async () =>
        {
            if (current != client || closing) return;
            lostClient = current; if (!busy) await Run(HandleLost);
        });
        SetState(new() { State = "connecting" });
        try
        {
            await current.Start(); var result = await current.Send(new() { Action = "connect", Profile = p, SystemProxy = proxy.IsChecked == true && !data.SystemTun, SystemProxyMode=data.SystemProxyMode, BypassLan=data.BypassLan, EnableUdp=data.SystemTun && data.TunUdp, RequireTunPeers=data.SystemTun, LocalHttpPort=fixtureMode?0:data.LocalHttpPort, LocalSocksPort=fixtureMode?0:data.LocalSocksPort, SlipCertificate = slipPin, SlipInterval = SlipInterval(p), SshTlsCa=StoredSshTlsCa(p), HostKey = StoredSshKey(p),ChainIdentities=ChainIdentityOptions25(p) });
            for(int trustAttempt=0;result.State=="trust"&&trustAttempt<4;trustAttempt++)
            {
                var trustProfile=TrustLayer25(p,result);
                if (!automaticConnecting28 && !connectCancelled && !closing && Confirm(L.Text(result.Error) + "\n\n" + trustProfile.Name + "\n" + L.Text("SSH_TRUST_HINT"), result.Fingerprint))
                {
                    data.SshKeys[trustProfile.Id] = result.HostKey; data.SshKeyScopes[trustProfile.Id]=SshHostKey.Scope(trustProfile); Save();
                    result = await current.Send(new() { Action = "connect", Profile = p, SystemProxy = proxy.IsChecked == true && !data.SystemTun, SystemProxyMode=data.SystemProxyMode, BypassLan=data.BypassLan, EnableUdp=data.SystemTun && data.TunUdp, RequireTunPeers=data.SystemTun, LocalHttpPort=fixtureMode?0:data.LocalHttpPort, LocalSocksPort=fixtureMode?0:data.LocalSocksPort, SlipCertificate = slipPin, SlipInterval = SlipInterval(p), SshTlsCa=StoredSshTlsCa(p), HostKey = ChainProfiles.IsChain(p.Raw)?StoredSshKey(p):result.HostKey,ChainIdentities=ChainIdentityOptions25(p) });
                }
                else result = new() { State = "disconnected", Error = "CANCELLED" };
            }
            lastConnectMs = result.ElapsedMs; if (result.State == "connected") { await StartTun(p, result); activeProfile = p; connectedSince = DateTimeOffset.UtcNow;RecordConnectedUse17(p); }
            SetState(result); if (result.State != "connected") { await current.DisposeAsync(); if (client == current) client = null; }
        }
        catch {
            string cleanup=await StopTun();
            await current.DisposeAsync(); if (client == current) client = null;
            if(cleanup.Length>0)throw new SafeError(cleanup);
            throw;
        }
    }
    int? SlipInterval(Profile p) => data.FastSlipProfiles.Contains(p.Id) ? 400 : null;
    void SlipTimingDialog(Profile p)
    {
        var dialog = Dialog("SLIP_INTERVAL", 520, 340);
        var stack = new StackPanel { Margin = new(24) };
        stack.Children.Add(Text(L.Text("SLIP_TIMING_HINT"), 14, Muted));
        void Apply(bool fast)
        {
            bool previous = data.FastSlipProfiles.Contains(p.Id);
            if (fast) data.FastSlipProfiles.Add(p.Id); else data.FastSlipProfiles.Remove(p.Id);
            try { Save(); } catch { if (previous) data.FastSlipProfiles.Add(p.Id); else data.FastSlipProfiles.Remove(p.Id); throw; }
            dialog.DialogResult = true;
        }
        var imported = Button("IMPORT_TIMING", () => Apply(false), SlipInterval(p) == null);
        imported.Content = L.Text("IMPORT_TIMING") + " · " + Importer.Fields(p.Raw)[6] + " ms";
        stack.Children.Add(imported); stack.Children.Add(Button("FAST_TIMING", () => Apply(true), SlipInterval(p) != null));
        dialog.Content = stack; dialog.ShowDialog();
    }
    string StoredSlipPin(Profile p) => TransportPlan.UsesSlip(p.Raw) ? data.SlipCertificates.GetValueOrDefault(SlipCertificate.Scope(p), "") is {Length:>0} manual?manual:AutomaticSlipPin29(p) : "";
    bool ChooseSlipCertificate(Profile p)
    {
        var picker = new OpenFileDialog { Title = L.Text("SLIP_CERT_CHOOSE"), Filter = "PEM (*.pem;*.crt;*.cer)|*.pem;*.crt;*.cer" };
        if (picker.ShowDialog(this) != true) return false;
        if (new FileInfo(picker.FileName).Length > 32768) throw new SafeError("SLIP_CERT_INVALID");
        var pem = SlipCertificate.ReadPublic(File.ReadAllText(picker.FileName));
        string scope = SlipCertificate.Scope(p);
        bool had=data.SlipCertificates.TryGetValue(scope,out var old);data.SlipCertificates[scope] = pem;
        try{Save();}catch{if(had)data.SlipCertificates[scope]=old!;else data.SlipCertificates.Remove(scope);throw;}return true;
    }
    async Task ResolveTunRecovery()
    {
        if(client!=null || tunSession!=null)throw new SafeError("BROKER_RECOVERY_REQUIRED");
        await NetworkTunClient.RecoverPrevious(CancellationToken.None);
        SetState(new());
    }

    async Task ResolveRecovery()
    {
        if (client != null) await Disconnect();
        try { await AgentClient.Recover(); }
        catch (SafeError e) when (e.Code == "PROXY_RECOVERY_CONFLICT")
        {
            if (!Confirm(L.Text("KEEP_CURRENT_CONFIRM"))) throw;
            await AgentClient.Recover(true);
        }
        SetState(new());
    }
    async Task HandleLost()
    {
        var lost = lostClient; lostClient = null;
        if (lost == null || lost != client) return;
        string tunFailure = await StopTun();
        bool timerRequested = ReferenceEquals(timerDisconnectClient, lost);
        if (timerRequested) timerDisconnectClient = null;
        await lost.DisposeAsync(); client = null; RecordTraffic(new()); await recoverConnection();
        SetState(new() { State = timerRequested && tunFailure.Length==0 ? "disconnected" : "error", Error = tunFailure.Length>0 ? tunFailure : timerRequested ? "" : "AGENT_EXITED" });
    }
    async Task<bool> InstallNetworkService()
    {
        string exe=Path.Combine(AppContext.BaseDirectory,"Rovunet.NetworkBroker.exe");
        if(!File.Exists(exe)) throw new SafeError("TUN_SERVICE_UNAVAILABLE");
        if(!Confirm(L.Text("TUN_INSTALL_CONFIRM"))) return false;
        try
        {
            using var process=Process.Start(new ProcessStartInfo(exe){UseShellExecute=true,Verb="runas",ArgumentList={"--install-service"}})??throw new SafeError("TUN_SERVICE_UNAVAILABLE");
            await process.WaitForExitAsync();
            if(process.ExitCode!=0) throw new SafeError("TUN_SERVICE_UNAVAILABLE");
        }
        catch(System.ComponentModel.Win32Exception e) when(e.NativeErrorCode==1223){return false;}
        if(!await NetworkTunClient.Available(CancellationToken.None)) throw new SafeError("TUN_SERVICE_UNAVAILABLE");
        return true;
    }
    async Task StartTun(Profile p, AgentReply result)
    {
        if(p.OvpnConfig.Length>0){
            if(!result.TunActive||!result.TunnelEstablished)throw new SafeError("TUN_START_FAILED");
            return;
        }
        if(!data.SystemTun) return;
        if(result.State!="connected"||result.SocksPort==0) throw new SafeError("TUN_START_FAILED");
        bool free=FreeRoutes08.Handles(p.Raw);
        if(free&&result.FreeEnginePid<=0)throw new SafeError("TUN_PEER_REQUIRED");
        System.Net.IPAddress[] peers;
        if(free)peers=[];
        else if(TunBootstrap25.Supports(p)){
            if(!System.Net.IPAddress.TryParse(result.PinnedTunPeer,out var peer))throw new SafeError("TUN_PEER_REQUIRED");
            peers=[TunBootstrap25.Select([peer])];
        }else peers=await TunPlan29.ResolvePeerAddresses(p,CancellationToken.None);
        tunProbeLifetime=new();
        if(connectCancelled||closing)throw new OperationCanceledException();
        var controller=smartTun26=new SmartTun26();
        var lifetime=tunProbeLifetime.Token;
        tunSession=await Task.Run(async ()=>{
            NetworkTunSession opened;
            try{opened=await controller.Start(p,result,peers,data,lifetime);}
            catch{controller.Record("failed");throw;}
            controller.Record("connected");return opened;
        },lifetime);
        result.TunActive=tunSession.IsActive;
        fullTunSession=result.TunActive && data.SplitTunnelApps.Count==0;
        if(connectCancelled||closing)throw new OperationCanceledException();
        if(fullTunSession&&controller.After is {} probe){
            result.Verified=probe.Verified;
            RecordTunProbe(probe,FreeRoutes08.UsesWarp(FreeRoutes08.Kind(p.Raw))?FreeRoutes08.WarpHealthTargets[0]:data.LatencyUrl);
        }
    }
    async Task<string> StopTun()
    {
        using var session=tunSession;
        var controller=smartTun26;smartTun26=null;
        fullTunSession=false;
        tunProbeLifetime?.Cancel();tunProbeLifetime?.Dispose();tunProbeLifetime=null;
        tunSession=null;
        if(session==null)return "";
        try{await session.Stop(CancellationToken.None);if(controller!=null)await Task.Run(()=>{controller.RememberAfterStop(session);controller.Record("inactive");});return "";}
        catch(SafeError e){return e.Code;}
        catch(Exception e) when(e is IOException or OperationCanceledException or InvalidOperationException)
        {return "BROKER_RECOVERY_REQUIRED";}
    }
    async Task Disconnect()
    {
        if(fixtureMode && !networkFixtureMode){SetState(new());return;}
        SetState(new() { State = "disconnecting" });
        string failure = await StopTun();
        if (client != null)
        {
            try { var reply = await client.Send(new() { Action = "disconnect" }); lastDisconnectMs = reply.ElapsedMs; if(failure.Length==0)failure = reply.Error; RecordTraffic(reply); }
            catch (SafeError e) { if(failure.Length==0)failure = ReferenceEquals(timerDisconnectClient, client) && e.Code == "AGENT_FAILED" ? "" : e.Code; }
            finally { if (ReferenceEquals(timerDisconnectClient, client)) timerDisconnectClient = null; await client.DisposeAsync(); client = null; }
        }
        try { await recoverConnection(); }
        catch (SafeError error) { if(failure.Length==0)failure=error.Code; }
        SetState(new() { State = failure.Length == 0 ? "disconnected" : "error", Error = failure });
    }
    async Task DisconnectForSwitch()
    {
        await Disconnect();
        if(state.State!="disconnected")throw new SafeError(state.Error.Length>0?state.Error:"BROKER_RECOVERY_REQUIRED");
    }
    string AccountText(StatusView? view)
    {
        if (view == null || !view.Trustworthy || view.Status == null) return L.Text(view?.Status == null ? "ACCOUNT_UNKNOWN" : view.Status.Metering is "partial" or "unavailable" ? "ACCOUNT_INCOMPLETE" : "ACCOUNT_STALE");
        var s = view.Status;
        if (s.State == "expired") return L.Text("ACCOUNT_EXPIRED"); if (s.State == "limit_reached") return L.Text("ACCOUNT_LIMIT");
        string amount = s.RemainingBytes.HasValue ? "\u2066" + (s.RemainingBytes.Value / 1073741824d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " GiB\u2069 " + L.Text("REMAINING") : L.Text("UNLIMITED_TRAFFIC");
        string time = s.ExpiresAt.HasValue ? "\u2066" + Math.Max(0, (s.ExpiresAt.Value - view.ServerNow!.Value).TotalDays).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "\u2069 " + L.Text("DAYS_REMAINING") : L.Text("UNLIMITED_TIME");
        return amount + " · " + time;
    }
    void Delete(Profile p)
    {
        if (busy || state.State == "connected") return;
        if (!Confirm(L.Text("DELETE_CONFIRM"))) return;
        try { DeleteSavedProfile(p.Id); } catch { lastError = "PRIVATE_STORE_FAILED"; }
        SetState(state); BuildCards();
    }
    void SubscriptionDialog()=>SubscriptionDialog(null,null);
    void SubscriptionDialog(string? selectedSource,string? initialUrl){if(!busy)BuildSubscriptionPage28(selectedSource,initialUrl).ShowDialog();}
    DialogWindow BuildSubscriptionPage28(string? selectedSource=null,string? initialUrl=null)
    {
        var editing=selectedSource==null?null:data.Subscriptions.FirstOrDefault(s=>s.Id==selectedSource);
        var d = Dialog(editing==null?"SUBSCRIPTIONS":"EDIT", 620, 500); var content = new StackPanel { Margin = new(24) };
        content.Children.Add(Text(L.Text("SUBSCRIPTION_HINT"), 14, Muted));
        var choose = new ComboBox { Margin = new(4, 12, 4, 8), MinHeight = 34, DisplayMemberPath = "Name", ItemsSource = data.Subscriptions,
            Visibility=editing==null?Visibility.Visible:Visibility.Collapsed };
        var subscriptionName=new TextBox{Text=selectedSource!=null?data.Subscriptions.FirstOrDefault(s=>s.Id==selectedSource)?.Name??"":"",Tag="SUBSCRIPTION_NAME"};content.Children.Add(OutlinedField("COLLECTION_NAME",subscriptionName));var input=new TextBox{FlowDirection=FlowDirection.LeftToRight,MinHeight=48,Tag="SUBSCRIPTION_URL_INPUT"};var inputFrame=OutlinedField("SUBSCRIPTION_URL",input);var urlEditor=new StackPanel();urlEditor.Children.Add(inputFrame);urlEditor.Children.Add(SubscriptionClipboardActions33(d,input,inputFrame));content.Children.Add(urlEditor);
        string managedUrl="";bool settingSource=false;var managedLabel=Text("",15);managedLabel.Tag="PUBLIC_SOURCE_IDENTITY";managedLabel.Visibility=Visibility.Collapsed;content.Children.Add(managedLabel);

        var publicHint = Text(L.Text("PUBLIC_CONSENT"), 12, Muted); publicHint.Visibility = Visibility.Collapsed; content.Children.Add(publicHint);
        var publicConsent=new CheckBox{Content=L.Text("PUBLIC_ACCEPT"),Visibility=Visibility.Collapsed};content.Children.Add(SettingsRow(publicConsent));
        string CurrentUrl()=>managedUrl.Length>0?managedUrl:input.Text.Trim();
        void SelectSource(string url){
            settingSource=true;try{var preset=PublicFeed.Resolve(url);managedUrl=preset?.Url??"";input.Text=preset==null?url:"";urlEditor.Visibility=inputFrame.Visibility=preset==null?Visibility.Visible:Visibility.Collapsed;managedLabel.Text=preset==null?"":preset.DisplayName+" · "+L.Text("PUBLIC_SOURCE_MANAGED");managedLabel.Visibility=preset==null?Visibility.Collapsed:Visibility.Visible;publicHint.Visibility=publicConsent.Visibility=preset==null?Visibility.Collapsed:Visibility.Visible;publicConsent.IsChecked=false;}finally{settingSource=false;}
        }
        input.TextChanged+=(_,_)=>{if(settingSource)return;if(PublicFeed.Resolve(input.Text.Trim())!=null)SelectSource(input.Text.Trim());else{managedUrl="";managedLabel.Visibility=publicHint.Visibility=publicConsent.Visibility=Visibility.Collapsed;publicConsent.IsChecked=false;}};
        choose.SelectionChanged+=(_,_)=>{if(choose.SelectedItem is Subscription s)SelectSource(ManagedSource28(s)?.Url??s.Url);};
        if(selectedSource!=null)choose.SelectedItem=data.Subscriptions.FirstOrDefault(s=>s.Id==selectedSource);
        if(initialUrl!=null)SelectSource(initialUrl);
        var previewSummary=Text("",13,Muted);previewSummary.Tag="IMPORT_PREVIEW";content.Children.Add(previewSummary);
        var error = Text("", 13, Muted); content.Children.Add(error); var actions = new WrapPanel(); content.Children.Add(actions);
        var cancellation = new CancellationTokenSource();
        d.Closed += (_, _) => {cancellation.Cancel();cancellation.Dispose();};
        string fetchedUrl = ""; List<Profile>? preview = null; CompatibleImport? previewBatch28=null; FreeCatalogCheckpoint? previewFreeCheckpoint=null; bool fetching = false,explicitEmpty=false;
        string FeedError(string code, string sourceId)
        {
            if (code == "STATUS_NOT_FOUND" && statuses.TryGetValue(sourceId, out var snap))
            {
                var view = snap.Evaluate();
                if (view.Status?.State == "expired") return L.Text("ACCOUNT_EXPIRED");
                if (view.Status?.State == "limit_reached") return L.Text("ACCOUNT_LIMIT");
            }
            return L.Text(code);
        }
        string SourceOf(string url)
        {
            try { return Importer.Fingerprint(SubscriptionUrls.Validate(url).AbsoluteUri); }
            catch { return ""; }
        }
        async Task Update()
        {
            preview=null;previewBatch28=null;previewFreeCheckpoint=null;fetchedUrl="";
            if(editing!=null&&(!data.Subscriptions.Contains(editing)||PublicFeed.IsKnown(CurrentUrl())))
                throw new SafeError("ACCOUNT_BINDING_CHANGED");
            if(PublicFeed.IsKnown(CurrentUrl())&&publicConsent.IsChecked!=true)throw new SafeError("PUBLIC_APPROVAL_REQUIRED");
            var uri = SubscriptionUrls.Validate(PublicFeed.CanonicalUrl(CurrentUrl()));
            string source = Importer.Fingerprint(uri.AbsoluteUri);
            var sub = data.Subscriptions.FirstOrDefault(s => s.Url == uri.AbsoluteUri);
            if(sub!=null)source=sub.Id;
            bool publicFeed=PublicFeed.IsKnown(CurrentUrl());if(!publicFeed){await RefreshStatus(uri,sub,cancellation.Token);RequireV2StatusReady21(uri,source);}BuildCards();
            int proxyPort=state.State=="connected"?state.HttpPort:0;
            var payload = publicFeed ? await FetchPublic28(uri.AbsoluteUri,cancellation.Token,proxyPort) : await SubscriptionClient.Fetch(uri,proxyPort,cancellation: cancellation.Token);
            if(!publicFeed)CaptureUsage20(source,payload);
            string body=publicFeed?payload.Body:SubscriptionUsage20.ConfigBody(payload.Body);
            explicitEmpty=(editing!=null||sub!=null)&&PublicFeed.IsExplicitEmpty(body);
            var batch=explicitEmpty?new CompatibleImport():publicFeed?PublicFeed.PreviewUpdate(uri.AbsoluteUri,body,data.IncludeExperimental)
                :Importer.ReadCompatible(body,data.IncludeExperimental);
            payload.BindMembers(batch);previewSummary.Text=ImportSummary(batch);previewSummary.Foreground=PublicFeed.IsPartial(batch)?Amber:Muted;previewBatch28=batch;previewFreeCheckpoint=payload.OfficialFreeCheckpoint;preview=batch.Profiles;
            if(preview.Count==0&&!explicitEmpty)throw new SafeError("NO_SUPPORTED_IMPORT");
            fetchedUrl=uri.AbsoluteUri;
            error.Text = L.Text(publicFeed&&PublicFeed.IsPartial(batch)?"PUBLIC_PARTIAL_READY":"UPDATE_READY");error.Foreground=publicFeed&&PublicFeed.IsPartial(batch)?Amber:Green; BuildCards();
        }
        var update = Button("UPDATE", () => { }); var import = Button(editing==null?"IMPORT":"SAVE", () => { }, true);
        update.Click += async (_, _) =>
        { if (fetching) return; fetching = true; urlEditor.IsEnabled = input.IsEnabled = choose.IsEnabled = false; update.IsEnabled = import.IsEnabled = false; try { await Update(); } catch (Exception e) { preview = null; error.Foreground=Red;error.Text = FeedError(e is SafeError se ? se.Code : "FETCH_FAILED", SourceOf(CurrentUrl())); } finally { fetching = false; urlEditor.IsEnabled = input.IsEnabled = choose.IsEnabled = true; update.IsEnabled = import.IsEnabled = true; } };
        import.Click += async (_, _) =>
        {
            if (fetching) return; fetching = true; urlEditor.IsEnabled = input.IsEnabled = choose.IsEnabled = false; update.IsEnabled = import.IsEnabled = false;
            try
            {
                var uri = SubscriptionUrls.Validate(PublicFeed.CanonicalUrl(CurrentUrl())); if (preview == null || fetchedUrl != uri.AbsoluteUri){await Update();error.Text+="\n"+L.Text("IMPORT_REVIEW_CONFIRM");return;}
                if (!d.IsVisible) return;
                string? keep=choose.SelectedItem is Subscription selected&&(ManagedSource28(selected)?.Key==PublicFeed.Resolve(uri.AbsoluteUri)?.Key&&PublicFeed.IsKnown(uri.AbsoluteUri)||selected.Url==uri.AbsoluteUri)?selected.Id:null;
                if(PublicFeed.IsKnown(uri.AbsoluteUri)&&publicConsent.IsChecked!=true)throw new SafeError("PUBLIC_APPROVAL_REQUIRED");
                if(previewBatch28==null)throw new SafeError("NO_SUPPORTED_IMPORT");
                if(!PublicFeed.IsKnown(uri.AbsoluteUri))keep=PrivateAlias24(uri)??keep;
                var existing=data.Subscriptions.FirstOrDefault(x=>x.Id==(keep??Importer.Fingerprint(uri.AbsoluteUri)));
                if(editing!=null){
                    if(!data.Subscriptions.Contains(editing))throw new SafeError("CANCELLED");
                    if(existing!=null&&existing.Id!=editing.Id)throw new SafeError("ACCOUNT_BINDING_CHANGED");
                    if(existing==null){
                        if(PublicFeed.IsPartial(previewBatch28))throw new SafeError("INVALID_IMPORT");
                        if(!explicitEmpty)PublicFeed.ValidateForApply(uri.AbsoluteUri,previewBatch28);
                        await PrepareManagedReplacement(editing,[],false);
                        if(!data.Subscriptions.Contains(editing)||data.Subscriptions.Any(s=>s.Url==uri.AbsoluteUri))
                            throw new SafeError("CANCELLED");
                        CommitSubscription20(uri,previewBatch28.Profiles,subscriptionName.Text,explicitEmpty:explicitEmpty,replacedSourceId:editing.Id);
                        d.DialogResult=true;return;
                    }
                }
                bool official=PublicFeed.Resolve(uri.AbsoluteUri)?.Key=="rovunet";
                if(official){
                    FreeCatalogCheckpoint.RequireFresh(data.OfficialFreeCheckpoint,previewFreeCheckpoint);
                    existing??=data.Subscriptions.FirstOrDefault(x=>ManagedSource28(x)?.Key=="rovunet");
                }
                if(PublicFeed.Resolve(uri.AbsoluteUri) is {} preset)
                    existing??=data.Subscriptions.FirstOrDefault(x=>ManagedSource28(x)?.Key==preset.Key);
                if(!explicitEmpty&&(!official||previewBatch28.Total!=0))PublicFeed.ValidateForApply(uri.AbsoluteUri,previewBatch28);
                if(existing!=null){
                    if(!PublicFeed.IsKnown(uri.AbsoluteUri)&&PublicFeed.IsPartial(previewBatch28))throw new SafeError("INVALID_IMPORT");
                    await PrepareManagedReplacement(existing,previewBatch28.Profiles,official);
                    if(!data.Subscriptions.Contains(existing))throw new SafeError("CANCELLED");
                }
                if(explicitEmpty){
                    if(existing==null)throw new SafeError("CANCELLED");
                    CommitSubscription20(uri,[],subscriptionName.Text,existing.Id,explicitEmpty:true);
                }
                else CommitPublicBatch28(uri,previewBatch28,subscriptionName.Text,keep,previewFreeCheckpoint);
                BuildCards(); d.DialogResult = true;
            }
            catch (Exception e) { error.Foreground=Red;error.Text = FeedError(e is SafeError se ? se.Code : "FETCH_FAILED", SourceOf(CurrentUrl())); }
            finally { fetching = false; urlEditor.IsEnabled = input.IsEnabled = choose.IsEnabled = true; update.IsEnabled = import.IsEnabled = true; }
        };
        import.MinWidth=280;import.MinHeight=58;import.FontSize=18;import.Padding=new(24,10,24,10);actions.Children.Add(import);
        var summary = Text("", 13, Muted); content.Children.Insert(2, summary);
        choose.SelectionChanged += (_, _) =>
        {
            if (choose.SelectedItem is Subscription selected)
            {
                var count = data.Profiles.Count(p => p.SourceId == selected.Id);
                summary.Text = L.Text("PATHS") + " · " + count + "\n" + L.Text("LAST_UPDATED") + " · " + (data.SubscriptionUpdated.TryGetValue(selected.Id, out var time) ? time.ToLocalTime().ToString("g") : L.Text("UNKNOWN"));
            }
        };
        d.Content = content;return d;
    }
    Task RefreshStatus(Uri uri, Subscription? subscription, CancellationToken cancellation = default) => RefreshPrivateStatus21(uri,subscription,cancellation);
    void ProbeDialog()
    {
        if (busy || client == null || state.State != "connected") return;
        var d = Dialog("VERIFY_HTTPS", 570, 340); var c = new StackPanel { Margin = new(24) }; c.Children.Add(Text(L.Text("PROBE_HINT"), 14, Muted));
        var input = new TextBox { Text = data.LatencyUrl, FlowDirection = FlowDirection.LeftToRight }; c.Children.Add(OutlinedField("LATENCY_URL",input)); var result = Text("", 14); c.Children.Add(result);
        var test = Button("VERIFY_HTTPS", () => { }, true);bool active=false,closePending=false,written=false,cancellationSent=false;CancellationTokenSource? manualStop=null;var connection=client;
        var cancel=Button("STOP_TEST",()=>{});cancel.Visibility=Visibility.Collapsed;cancel.Foreground=Red;d.SetPageAction(cancel,false);
        async Task SendCancellation(){if(!written||cancellationSent)return;cancellationSent=true;try{await connection.CancelProbe();}catch(SafeError e){result.Text=L.Text(e.Code);}}
        cancel.Click+=async(_,_)=>{if(!active)return;cancel.IsEnabled=false;cancel.Content=L.Text("CANCELLING");manualStop?.Cancel();await SendCancellation();};
        d.Closing+=(_,e)=>{if(active){e.Cancel=true;closePending=true;cancel.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));}};
        test.Click += async (_, _) => {
            if(active)return;string url;try{url=SubscriptionUrls.Validate(input.Text).AbsoluteUri;}catch(SafeError e){result.Text=L.Text(e.Code);return;}
            active=true;written=cancellationSent=false;manualStop=new();test.IsEnabled=input.IsEnabled=false;cancel.Content=L.Text("STOP_TEST");cancel.Visibility=Visibility.Visible;cancel.IsEnabled=true;
            var profile=activeProfile??Selected;if(profile!=null){string key=CollectionKey(profile);data.CollectionTestStarted[key]=DateTimeOffset.UtcNow;collectionRuns.Remove(key);liveMeasurements.ExceptWith(data.Profiles.Where(p=>CollectionKey(p)==key).Select(p=>p.Id));}
            try{await Run(async()=>{AgentReply reply;try{
                if(fullTunSession && tunProbeLifetime!=null){
                    using var linked=CancellationTokenSource.CreateLinkedTokenSource(manualStop.Token,tunProbeLifetime.Token);
                    reply=await TunTrafficProbe.Check(url,data.ProbeFallbacks,linked.Token);
                    reply.HttpPort=state.HttpPort;reply.SocksPort=state.SocksPort;
                    RecordTunProbe(reply,url);
                }else reply=await connection.Send(new(){Action="probe",ProbeUrl=url,ProbeFallbacks=data.ProbeFallbacks,ProbeTimeoutMs=25000},manualStop.Token,()=>{written=true;if(manualStop.IsCancellationRequested)_=SendCancellation();});}catch(OperationCanceledException){result.Text=L.Text("CANCELLED");result.Foreground=Muted;return;}bool stopped=reply.Error=="CANCELLED";result.Text=(stopped?L.Text("CANCELLED"):ProbeResultText(reply))+" · "+reply.ElapsedMs+" ms";result.Foreground=stopped?Muted:ProbeInk28(reply);
                if(!stopped&&profile!=null){measurements[profile.Id]=reply;data.Measurements[profile.Id]=new(){Verified=reply.Verified,ProbeFallbackUsed=reply.ProbeFallbackUsed,ElapsedMs=reply.ElapsedMs,Error=reply.Error,Stage=reply.ProbeStage,Attempts=1,Passes=reply.Verified?1:0,SampledAt=DateTimeOffset.UtcNow};liveMeasurements.Add(profile.Id);Save();}
                if(stopped)reply.Error="";SetState(reply);
            });}finally{active=false;manualStop.Dispose();manualStop=null;test.IsEnabled=input.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;if(closePending)d.Close();}
        };
        c.Children.Add(test); d.Content = c; d.ShowDialog();
    }
    void LanguageDialog()
    {
        var d = Dialog("LANGUAGE", 520, 620); var panel = new StackPanel { Margin = new(24) };
        var grid = new WrapPanel();
        foreach (var entry in Languages.All)
        {
            var b = Button("LANGUAGE", () => { L.Language = entry.Code; data.Language = entry.Code; try { Save(); } catch { lastError = "PRIVATE_STORE_FAILED"; } d.DialogResult = true; Build(); });
            b.Content = entry.NativeName; System.Windows.Automation.AutomationProperties.SetName(b,entry.NativeName); b.Tag = "language:" + entry.Code; b.Margin = new(0, 0, 6, 6);
            if (entry.Code == L.Language) b.FontWeight = FontWeights.SemiBold;
            grid.Children.Add(b);
        }
        panel.Children.Add(grid);
        d.Content = panel; d.ShowDialog();
    }
    void Help() => Info("HELP", L.Text("HELP_BODY"));
    void About() => AboutDialog();
    static string SafeProtocol(string protocol) => new[] { "VLESS WS", "VLESS XHTTP", "VLESS REALITY", "VLESS TCP", "SSH", "NaiveProxy", "NaiveProxy + SSH", "Hysteria2", "WireGuard", "AmneziaWG", "SOCKS5", "Soar", "Soar + SSH", "DNSTT", "DNSTT + SSH", "NoizDNS", "NoizDNS + SSH", "VayDNS", "VayDNS + SSH", "Slipstream", "Slipstream + SSH" }.Contains(protocol) ? protocol : "other";
    void ExportDiagnostics()
    {
        var d = new SaveFileDialog { FileName = "Rovunet-diagnostics.json", Filter = "JSON|*.json" }; if (d.ShowDialog(this) != true) return;
        try { File.WriteAllText(d.FileName, JsonSerializer.Serialize(new { report_version = 1, product_version = Version, utc = DateTimeOffset.UtcNow, windows_version = Environment.OSVersion.Version.ToString(), process_arch = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(), connection_state = state.State, https_verified = state.Verified, last_error_code = state.Error.Length > 0 ? state.Error : lastError, last_connect_ms = lastConnectMs, last_disconnect_ms = lastDisconnectMs, recent_error_codes = safeEvents.ToArray(), path_tests = data.Profiles.Select((p, i) => new { row = i + 1, protocol = SafeProtocol(p.Protocol), result = measurements.TryGetValue(p.Id, out var m) ? new { verified = m.Verified, error_code = m.Error, stage = m.ProbeStage, elapsed_ms = m.ElapsedMs } : null }).ToArray(), tun_supported = Environment.Is64BitProcess && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19045) && File.Exists(Path.Combine(AppContext.BaseDirectory, "Rovunet.NetworkBroker.exe")), tun_active = state.TunActive, signature = "unsigned-preview" }, new JsonSerializerOptions { WriteIndented = true })); }
        catch { lastError = "SAVE_FAILED"; SetState(state); }
    }
}
