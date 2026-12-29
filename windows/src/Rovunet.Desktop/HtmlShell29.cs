using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    const string HtmlOrigin29="https://rovunet.local";
    WebView2? html29;
    Grid? htmlHost29;
    bool htmlReady29,htmlStarting29,htmlPending29,htmlInactiveSent29;
    internal bool HtmlFixture29;
    string htmlLastModel29="";
    readonly Dictionary<long,FrameworkElement> htmlActions29=[];
    readonly Dictionary<long,FrameworkElement> htmlActionsPrev29=[];
    // A click can arrive for the model that was on screen a moment ago, while the
    // rebuild that follows a theme or page change has already replaced the ids.
    // Resolve those against the previous posting too instead of dropping them.
    FrameworkElement? HtmlAction29(long id)=>htmlActions29.TryGetValue(id,out var current)?current:htmlActionsPrev29.GetValueOrDefault(id);
    readonly ConditionalWeakTable<FrameworkElement,HtmlIdentity29> htmlIds29=new();
    long htmlNextId29;
    sealed record HtmlIdentity29(long Id);
    ContextMenu? htmlPopup29;
    readonly DispatcherTimer htmlPageTimer29=new(){Interval=TimeSpan.FromMilliseconds(500)};
    readonly DispatcherTimer htmlResize29=new(){Interval=TimeSpan.FromMilliseconds(180)};
    bool WantsHtml29=>!fixtureMode||HtmlFixture29;
    long HtmlId29(FrameworkElement control){long id=htmlIds29.GetValue(control,_=>new(++htmlNextId29)).Id;htmlActions29[id]=control;return id;}
    // Loaded may already be creating the WebView. A ready window alone does
    // not imply the first HTML frame exists. Keep interaction timeouts separate.
    async Task WaitForFixtureHome21()
    {
        if(!fixtureMode||!HtmlFixture29)throw new InvalidOperationException();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        while(clock.Elapsed<TimeSpan.FromSeconds(120)){
            if(htmlReady29 && html29?.CoreWebView2 is {} web &&
               await web.ExecuteScriptAsync("!!document.querySelector('.collection')").WaitAsync(TimeSpan.FromSeconds(4))=="true")return;
            await Task.Delay(50);
        }
        throw new TimeoutException("WebView2 first collection did not render");
    }
    Task<CoreWebView2Environment?>? warmRenderer25;
    static string RendererFolder25=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rovunet","WebView2");
    static async Task<CoreWebView2Environment?> PrepareRenderer25()
    {
        // Start on the UI dispatcher while WPF builds the first view. If the
        // runtime is unavailable the regular startup path handles the fallback.
        try {
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Loaded);
            return await CoreWebView2Environment.CreateAsync(userDataFolder:RendererFolder25);
        }
        catch { return null; }
    }
    async Task StartHtml29()
    {
        if(!WantsHtml29||htmlStarting29||html29!=null||navigationShell==null)return;htmlStarting29=true;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        string stage="host";
        void Trace(string result){
            if(fixtureMode)return;
            try{
                var record=JsonSerializer.Serialize(new{stage,result,elapsedMs=clock.ElapsedMilliseconds,utc=DateTime.UtcNow});
                File.WriteAllText(Path.Combine(Rovunet.Platform.PrivateStore.Root,"renderer-startup.json"),record);
            }catch{/* No diagnostics dependency on startup. */}
        }
        try{
            string dataFolder=fixtureMode?Path.Combine(htmlFixtureFolder29??throw new InvalidOperationException(),"webview-data"):RendererFolder25;
            var native=navigationShell;native.Visibility=Visibility.Collapsed;Content=null;htmlHost29=new Grid();htmlHost29.Children.Add(native);
            var loading=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            loading.Children.Add(new TextBlock{Text="Rovunet",FontWeight=FontWeights.SemiBold,FontSize=26,Foreground=Accent,HorizontalAlignment=HorizontalAlignment.Center});
            loading.Children.Add(new ProgressBar{Width=150,Height=3,Margin=new(0,14,0,0),IsIndeterminate=true,Foreground=Accent});
            htmlHost29.SetResourceReference(Panel.BackgroundProperty,"PageBg");
            htmlHost29.Children.Add(loading);Content=htmlHost29;Opacity=1;
            Trace("loading");await Dispatcher.Yield(DispatcherPriority.Loaded);
            if(closing)return;
            CoreWebView2Environment? environment=null;
            // Keep a slow cold start alive. A transient controller failure gets
            // one fresh control; never navigate until all restrictions are set.
            for(int attempt=0;attempt<2;attempt++){
                try{
                    // A timed-out managed await does not cancel the native WebView controller.
                    // Keep the in-flight task alive and allow a close to interrupt startup.
                    async Task Observe(Task task) {
                        using var lifetime = new CancellationTokenSource();
                        void End(object? sender,EventArgs args)=>lifetime.Cancel();
                        Closed+=End;
                        try{
                            var warning=Task.Delay(TimeSpan.FromSeconds(12),lifetime.Token);
                            if(await Task.WhenAny(task,warning)!=task && !closing)Trace("slow");
                            await task.WaitAsync(TimeSpan.FromMinutes(3),lifetime.Token);
                        }finally{Closed-=End;lifetime.Cancel();}
                    }
                    stage="environment";Trace("loading");
                    var pending=warmRenderer25;warmRenderer25=null;
                    if(pending!=null){await Observe(pending);environment=await pending;}
                    if(closing)return;
                    if(environment==null){
                        var create=CoreWebView2Environment.CreateAsync(userDataFolder:dataFolder);
                        await Observe(create);environment=await create;
                    }
                    if(closing)return;
                    stage="controller";Trace("loading");
                    html29=new WebView2{Visibility=Visibility.Hidden,DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,23,36,55)};
                    htmlHost29.Children.Add(html29);
                    await Observe(html29.EnsureCoreWebView2Async(environment));
                    break;
                }catch(Exception error)when(attempt==0&&!closing&&!fixtureMode&&error is not TimeoutException){
                    Trace("retry-"+error.GetType().Name);
                    if(html29!=null){htmlHost29.Children.Remove(html29);html29.Dispose();html29=null;}
                    await Task.Delay(250);
                    if(closing)return;
                }
            }
            if(closing||html29==null||environment==null)return;
            stage="navigation";Trace("loading");
            using var startup=new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var core=html29.CoreWebView2;
            core.ProcessFailed+=(_,failure)=>{
                if(!closing && failure.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                   or CoreWebView2ProcessFailedKind.RenderProcessExited)HtmlFailed29();
            };
            core.Settings.AreHostObjectsAllowed=false;core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;core.Settings.IsStatusBarEnabled=false;core.Settings.IsZoomControlEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.SetVirtualHostNameToFolderMapping("rovunet.local",Path.Combine(AppContext.BaseDirectory,"HtmlShell"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting+=(_,e)=>{if(e.Uri!=HtmlOrigin29+"/index.html")e.Cancel=true;};
            core.NewWindowRequested+=(_,e)=>e.Handled=true;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting+=(_,e)=>e.Cancel=true;
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(_,e)=>{if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="rovunet.local")e.Response=environment.CreateWebResourceResponse(null,403,"Forbidden","");};
            core.WebMessageReceived+=HtmlMessage29;
            var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ulong document=0;
            bool retrying=false;
            core.NavigationStarting+=(_,e)=>{if(!e.Cancel){document=e.NavigationId;retrying=false;}};
            core.NavigationCompleted+=(_,e)=>{
                if(retrying||e.NavigationId!=document)return;
                if(closing||htmlFailed22)return;
                if(e.IsSuccess){
                    htmlHost29.Children.Remove(loading);html29.Visibility=Visibility.Visible;
                    htmlReady29=true;native.Opacity=0;native.IsHitTestVisible=false;native.Visibility=Visibility.Collapsed;
                    MarqueeLine.RefreshAll(native);htmlLastModel29="";QueueHtml29();loaded.TrySetResult(true);
                }else if(e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled){
                    Trace("failed-"+e.WebErrorStatus);
                    loaded.TrySetResult(false);HtmlFailed29();
                }
            };
            core.Navigate(HtmlOrigin29+"/index.html");
            Activated+=(_,_)=>{htmlInactiveSent29=false;htmlPageTimer29.Start();QueueHtml29();};Deactivated+=(_,_)=>{htmlPageTimer29.Stop();QueueHtml29();};
            // Maximising or restoring fires a burst of StateChanged events; one
            // model rebuild after the window settles avoids the visible stall.
            StateChanged+=(_,_)=>{htmlResize29.Stop();htmlResize29.Start();};
            htmlPageTimer29.Tick+=(_,_)=>{if(NavigationDepth>0&&IsActive)QueueHtml29();};if(IsActive)htmlPageTimer29.Start();
            htmlResize29.Tick+=(_,_)=>{htmlResize29.Stop();QueueHtml29();};
            Closed+=(_,_)=>{htmlPageTimer29.Stop();html29?.Dispose();};
            bool ready;
            try { ready=await loaded.Task.WaitAsync(startup.Token); }
            catch(OperationCanceledException) when(!closing && !fixtureMode && !htmlFailed22 && !loaded.Task.IsCompleted){
                // Retry only the packaged document, preserving the existing origin filters.
                Trace("retry-local-page");
                retrying=true;
                core.Stop();
                core.Navigate(HtmlOrigin29+"/index.html");
                ready=await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30));
            }
            Trace(ready?"ready":"navigation-failed");
        }catch(Exception error){if(!closing){Trace(error.GetType().Name);HtmlFailed29();}}finally{htmlStarting29=false;}
    }
    // Native cards are the fallback view. While the HTML shell is live they are
    // updated lazily, so expanding or selecting inside a large collection never
    // rebuilds hundreds of hidden WPF tiles.
    bool nativeCardsDeferred29;
    bool nativeCardsKept29;
    bool htmlFailed22;
    void HtmlFailed29()
    {
        if(htmlFailed22)return;
        htmlFailed22=true;Opacity=1;
        if(htmlHost29!=null)
            foreach(var child in htmlHost29.Children.OfType<StackPanel>().ToArray())htmlHost29.Children.Remove(child);
        htmlReady29=false;
        if(navigationShell!=null){navigationShell.Visibility=Visibility.Visible;navigationShell.Opacity=1;navigationShell.IsHitTestVisible=true;}
        // Reveal the native tree before rebuilding it: a collapsed element
        // reports no width, and the rebuild reads one to pick compact or wide.
        if(nativeLayoutDeferred41) RebuildForResize();
        // Cards kept across a theme change carry the old palette; the native view
        // is the visible one now, so rebuild them fully.
        if(nativeCardsKept29){nativeCardsKept29=false;Build();}
        else if(nativeCardsDeferred29){nativeCardsDeferred29=false;RefreshCards();}
        RefreshHeroCollapse19();
        if(html29!=null)html29.Visibility=Visibility.Collapsed;
        Notify(L.Text("HTML_RUNTIME_REQUIRED"),Amber);
    }
    DispatcherOperation? pendingModel22;
    void QueueSubscriptionResult22()
    {
        if(!htmlReady29||closing)return;
        // A terminal result must reach even a temporarily inactive WebView.
        // Promote the existing render instead of queuing a duplicate snapshot.
        htmlInactiveSent29=false;
        QueueHtml29();
        if(pendingModel22 is {Status:DispatcherOperationStatus.Pending} pending)
            pending.Priority=DispatcherPriority.DataBind;
    }
    void QueueHtml29()
    {
        if(!htmlReady29||htmlPending29||closing||!fixtureMode&&!IsActive&&htmlInactiveSent29)return;htmlPending29=true;
        pendingModel22=Dispatcher.BeginInvoke(()=>{htmlPending29=false;pendingModel22=null;try{
            htmlActionsPrev29.Clear();foreach(var pair in htmlActions29)htmlActionsPrev29[pair.Key]=pair.Value;htmlActions29.Clear();var model=HtmlModel29();string json=JsonSerializer.Serialize(model);
            if(json!=htmlLastModel29){html29!.CoreWebView2.PostWebMessageAsJson(json);htmlLastModel29=json;}htmlInactiveSent29=!IsActive;
        }catch(Exception error){if(fixtureMode&&htmlFixtureFolder29!=null)File.AppendAllText(Path.Combine(htmlFixtureFolder29,"model-errors.txt"),error.ToString()+"\n");}},DispatcherPriority.Background);
    }
    readonly HashSet<RowView> pendingProbeRows = [];
    readonly HashSet<GroupView> pendingProbeGroups = [];
    bool probeMessagePending, probeLivePending;

    void QueueHtmlProbe(RowView? row, GroupView? group, bool live)
    {
        if (!htmlReady29 || closing) return;
        if (row != null) pendingProbeRows.Add(row);
        if (group != null) pendingProbeGroups.Add(group);
        probeLivePending |= live;
        if (probeMessagePending) return;
        probeMessagePending = true;
        Dispatcher.BeginInvoke(() =>
        {
            probeMessagePending = false;
            try
            {
                if (!htmlReady29 || closing) return;
                var patch = new
                {
                    version = 1, kind = "probe",
                    rows = rows.Where(r => pendingProbeRows.Contains(r) && r.Tile.Visibility == Visibility.Visible
                        && data.OpenCollectionId == CollectionKey(r.Profile)).Select(r => new { id = r.Profile.Id, probe = HtmlProbeRow(r) }),
                    groups = groups.Where(g => pendingProbeGroups.Contains(g) && g.Card.Visibility == Visibility.Visible)
                        .Select(g => new
                        {
                            id = g.Key,
                            running = collectionRuns.GetValueOrDefault(g.Key)?.Running == true,
                            stopping = collectionRuns.GetValueOrDefault(g.Key)?.Running == true && testStop?.IsCancellationRequested == true,
                            testEnabled = g.Test.IsEnabled, progress = g.Progress.Value, total = g.Progress.Maximum,
                            activity = HtmlCardActivity(g),
                            status = g.ClosedLine26?.Visibility == Visibility.Visible ? g.ClosedStatus26?.Text : "",
                            summary = g.Summary.Visibility == Visibility.Visible ? g.Summary.Text : ""
                        }),
                    live = probeLivePending ? new
                    {
                        ping = heroPing.Text, detail = heroDetail.Text, detailColor = HtmlBrush29(heroDetail.Foreground),
                        up = trafficUp.Text, down = trafficDown.Text, total = trafficTotal.Text
                    } : null
                };
                html29!.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(patch));
                htmlLastModel29 = ""; // The last full model no longer describes the live DOM.
            }
            catch (Exception error)
            {
                if (fixtureMode && htmlFixtureFolder29 != null)
                    File.AppendAllText(Path.Combine(htmlFixtureFolder29, "model-errors.txt"), error.ToString() + "\n");
            }
            finally
            {
                pendingProbeRows.Clear();
                pendingProbeGroups.Clear();
                probeLivePending = false;
            }
        }, DispatcherPriority.Background);
    }

    void HtmlMessage29(object? sender,CoreWebView2WebMessageReceivedEventArgs args)
    {
        if(args.Source!=HtmlOrigin29+"/index.html"||closing)return;
        try{
            string json=args.WebMessageAsJson;if(json.Length>131072)return;
            using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=5});var message=doc.RootElement;
            string command=message.GetProperty("command").GetString()??"";
            string value=message.TryGetProperty("value",out var v)?v.GetString()??"":"";
            string id=message.TryGetProperty("id",out var p)?p.ToString():"";
            // Return from WebView2 before actions enter a modal page's DispatcherFrame.
            Dispatcher.BeginInvoke(()=>HtmlCommand30(command,id,value),DispatcherPriority.Normal);
        }catch(Exception error){HtmlCommandError30(error);}
    }
    void HtmlCommand30(string command,string id,string value)
    {
        if(closing)return;
        try{
            switch(command){
                case "ready":htmlLastModel29="";break;
                case "language":if(Languages.IsSupported(value)){htmlPopup29=null;ChangeLanguage(value);}break;
                case "language-picker":{
                    var menu=new ContextMenu();
                    foreach(var entry in Languages.All){
                        var item=new MenuItem{Header=entry.NativeName+(entry.Code==L.Language?" ✓":""),Tag="language:"+entry.Code};
                        var code=entry.Code;item.Click+=(_,e)=>{e.Handled=true;htmlPopup29=null;ChangeLanguage(code);};
                        menu.Items.Add(item);
                    }
                    htmlPopup29=HtmlMenu29(menu);
                }break;
                case "power":HeroConnect();break;
                case "search":homeSearchAction30.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));break;
                case "query":if(value.Length<=2000)search.Text=value;break;
                case "settings":SettingsDialog();break;
                case "general":GeneralPage();break;
                case "home":GoHome();break;
                case "profile":if(data.Profiles.FirstOrDefault(p=>p.Id==id) is {} profile)ActivateProfileCard20(profile);break;
                case "profile-menu":if(rows.FirstOrDefault(r=>r.Profile.Id==id) is {} row&&Visuals<System.Windows.Controls.Button>(row.Tile).FirstOrDefault(button=>Equals(button.Tag,"CARD_MORE"))?.ContextMenu is {} rowMenu)htmlPopup29=HtmlMenu29(rowMenu);break;
                case "group-menu":if(groups.FirstOrDefault(g=>g.Key==id) is {} group)htmlPopup29=HtmlMenu29(group.Menu);break;
                case "toggle":if(groups.FirstOrDefault(g=>g.Key==id) is {} toggle)ToggleCollection(toggle.AllMembers);break;
                case "select-group":if(groups.FirstOrDefault(g=>g.Key==id) is {} pick)SelectCollection(pick.AllMembers);break;
                case "ping":
                    if (currentCollection?.Running != true && groups.FirstOrDefault(g => g.Key == id) is {} ping)
                        QuickPing29(ping.AllMembers);
                    return;
                case "group-power":if(groups.FirstOrDefault(g=>g.Key==id) is {} power)ConnectCollection(power.AllMembers);break;
                case "stop":
                    if (currentCollection is { Running: true } running && running.Key == id)
                        CancelCollectionTest();
                    return;
                case "edit":if(data.Profiles.FirstOrDefault(p=>p.Id==id) is {} edit)Edit(edit);break;
                case "delete":if(data.Profiles.FirstOrDefault(p=>p.Id==id) is {} remove)Delete(remove);break;
                case "add":htmlPopup29=HtmlAddMenu29();break;
                case "free-sources":if(!busy&&NavigationDepth==0){htmlPopup29=null;PublicSourcesPage();}break;
                case "close-menu":htmlPopup29=null;break;
                case "scan-select":
                    if(long.TryParse(id,out long listId)&&HtmlAction29(listId) is ListBox list){var parts=value.Split('|',2);if(parts.Length==2&&list.Items.OfType<ScanEntry>().FirstOrDefault(entry=>entry.Address==parts[1]) is {Selectable:true,Stale:false} entry){if(parts[0]=="true"){if(!list.SelectedItems.Contains(entry))list.SelectedItems.Add(entry);}else list.SelectedItems.Remove(entry);}}break;
                case "scan-page":if(long.TryParse(id,out long pageId)&&HtmlAction29(pageId) is ListBox paged&&int.TryParse(value,out int offset))htmlScanOffsets29[pageId]=ScanPageStart(offset,paged.Items.Count);break;
                case "native":
                    if(!long.TryParse(id,out var action)||HtmlAction29(action) is not {} target||!target.IsEnabled)return;
                    var openedMenu=htmlPopup29;htmlPopup29=null;
                    switch(target){
                        case MenuItem item:if(item.IsCheckable)item.IsChecked=!item.IsChecked;item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(item.StaysOpenOnClick)htmlPopup29=openedMenu;break;
                        case Button button when button.ContextMenu!=null:htmlPopup29=HtmlMenu29(button.ContextMenu);break;
                        case Button button:button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));break;
                        case RadioButton radio:radio.IsChecked=true;break;
                        case CheckBox check:check.IsChecked=value=="true";break;
                        case TextBox text when !text.IsReadOnly&&value.Length<=65536:text.Text=value;break;
                        case PasswordBox password when value.Length<=65536:password.Password=value;break;
                        case ComboBox combo when int.TryParse(value,out int index)&&index>=-1&&index<combo.Items.Count:combo.SelectedIndex=index;break;
                        case TabControl tabs when int.TryParse(value,out int tab)&&tab>=0&&tab<tabs.Items.Count:tabs.SelectedIndex=tab;break;
                        case Expander expander:expander.IsExpanded=value=="true";break;
                        case Slider slider when double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double number)&&double.IsFinite(number):slider.Value=Math.Clamp(number,slider.Minimum,slider.Maximum);break;
                    }break;
            }
            QueueHtml29();
        }catch(Exception error){HtmlCommandError30(error);}
    }
    void HtmlCommandError30(Exception error){if(fixtureMode&&htmlFixtureFolder29!=null)File.AppendAllText(Path.Combine(htmlFixtureFolder29,"command-errors.txt"),error.ToString()+"\n");lastError=error is SafeError safe?safe.Code:"UNEXPECTED_ERROR";Notify(L.Text(lastError),Red);QueueHtml29();}
    void OpenOwnedMenu30(Button anchor,ContextMenu menu){if(htmlReady29){htmlPopup29=HtmlMenu29(menu);QueueHtml29();}else{menu.PlacementTarget=anchor;menu.IsOpen=true;}}
    ContextMenu HtmlAddMenu29()
    {
        var menu=new ContextMenu();menu.Items.Add(MenuAction("ADD_LINK_FILE",ImportDialog));menu.Items.Add(MenuAction("ADD_SUBSCRIPTION",SubscriptionDialog));menu.Items.Add(MenuAction("ADD_MANUAL",NewProfileSelection));menu.Items.Add(MenuAction("PUBLIC_SOURCES",PublicSourcesPage));menu.Items.Add(MenuAction("CHAIN_TITLE",()=>BuildChainEditor25().ShowDialog()));return HtmlMenu29(menu);
    }
    internal string? htmlFixtureFolder29;
}
