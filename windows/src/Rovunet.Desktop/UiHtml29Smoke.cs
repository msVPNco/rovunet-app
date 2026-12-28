using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunHtml29(string report)
    {
        var checks=new Dictionary<string,bool>();string folder=Path.GetDirectoryName(report)!;Directory.CreateDirectory(folder);var start=DateTimeOffset.UtcNow;
        try{
            htmlFixtureFolder29=folder;HtmlFixture29=true;
            data.Profiles=Enumerable.Range(0,4).Select(i=>{var p=Importer.Single("socks5://127.0.0.1:"+(19400+i)+"#"+Uri.EscapeDataString(i==0?"REALITY 1 · Germany · Frankfurt · نام طولانی برای بررسی متن لغزان و مرز دقیق آن":"Profile "+i));p.CollectionId="html29";p.CollectionName="canada";return p;}).ToList();
            data.SelectedId=data.Profiles[0].Id;data.OpenCollectionId="html29";data.CollectionExpansionRevision=1;data.MarqueeMotion="on";Width=480;Height=900;Build();await StartHtml29();
            async Task<bool> Wait(string expression,int timeout=15000){var until=DateTime.UtcNow.AddMilliseconds(timeout);while(DateTime.UtcNow<until){if(html29?.CoreWebView2!=null&&htmlReady29&&await html29.CoreWebView2.ExecuteScriptAsync("Boolean("+expression+")")=="true")return true;await Task.Delay(40);}return false;}
            checks["actual_webview2_loaded_local_shell"]=await Wait("document.querySelectorAll('.profile').length===4",30000);
            if(!checks.Values.Last())throw new InvalidOperationException("HTML shell did not produce its initial model");
            await html29!.CoreWebView2.ExecuteScriptAsync("Promise.all([document.fonts.load('600 18px Vazirmatn','\\u0633'),document.fonts.load('600 18px Inter','A')]).then(lists=>{document.body.dataset.rvFonts=lists.every(list=>list.length>0&&list.every(f=>f.status==='loaded'))?'loaded':'missing'}).catch(()=>{document.body.dataset.rvFonts='error'})");
            checks["bundled_persian_and_latin_fonts_load"]=await Wait("document.body.dataset.rvFonts==='loaded'");
            foreach(string language in new[]{"fa","en","ru","zh-CN"})foreach(string theme in new[]{"dark","light","amoled"})foreach(int width in new[]{480,1120}){
                L.Language=data.Language=language;data.Theme=theme;Width=width;ApplyTheme();Build();QueueHtml29();string key=language+theme+width;
                checks[key+"_real_dom_theme_language"]=await Wait("document.body.dataset.theme==="+JsonSerializer.Serialize(theme)+"&&document.documentElement.lang==="+JsonSerializer.Serialize(language)+"&&document.querySelectorAll('.profile').length===4");
                checks[key+"_approved_header"]=await Wait("(()=>{const h=document.querySelector('.topbar'),b=h.querySelector('.brand'),actions=h.querySelectorAll('button');return h.dataset.design==='review02'&&b.textContent==='Rovunet'&&actions.length===4&&actions[1].getAttribute('aria-label')==="+JsonSerializer.Serialize(L.Text("COPY_APP_LINK"))+"&&actions[3].getBoundingClientRect().right<=h.getBoundingClientRect().right+1&&actions[0].getBoundingClientRect().left>=h.getBoundingClientRect().left-1&&!document.querySelector('.sidebar')})()");
                checks[key+"_no_horizontal_overflow"]=await Wait("document.documentElement.scrollWidth<=document.documentElement.clientWidth");
                checks[key+"_compact_profile_geometry"]=await Wait("Math.abs(document.querySelector('.profile').getBoundingClientRect().height-66)<1");
                checks[key+"_approved_card_control_order"]=await Wait("document.querySelector('.collection-top .actions button:first-child').dataset.test==='quick-ping'&&document.querySelector('.collection-top .actions button:nth-child(2)').hasAttribute('aria-expanded')&&document.querySelectorAll('.profile .actions button').length===8&&document.querySelector('.profile .actions button:last-child').getAttribute('aria-label')==="+JsonSerializer.Serialize(L.Text("MORE")));
                checks[key+"_list_stays_portrait"]=await Wait("(()=>{const r=document.querySelector('.home-split>.content').getBoundingClientRect();return r.width<=441&&r.width>=350&&!document.querySelector('.home-scroll .hero')&&!!document.querySelector('.connection-dock .power')})()");
                File.WriteAllText(Path.Combine(folder,"progress.json"),JsonSerializer.Serialize(new{key,checks,active=IsActive}));
                checks[key+"_monitor_matches_viewport"]=await Wait("(()=>{const panel=document.querySelector('.monitor');return !!panel && (panel.clientWidth>0)===matchMedia('(min-width:800px)').matches && panel.scrollWidth<=panel.clientWidth+1})()");
                checks[key+"_action_icons_centered_in_square_buttons"]=await Wait("(()=>[...document.querySelectorAll('.home-split .actions button')].every(b=>{const r=b.getBoundingClientRect(),s=b.querySelector('svg').getBoundingClientRect();return Math.abs(r.width-r.height)<1&&Math.abs(r.x+r.width/2-s.x-s.width/2)<1&&Math.abs(r.y+r.height/2-s.y-s.height/2)<1}))()");
                // Review 26 R2 (live): the stacked + / power pair stays in the dock at every
                // width (macOS dock layout); the monitor keeps its wide power control hidden.
                checks[key+"_only_visible_power_matches_viewport"]=await Wait("(()=>{const wide=matchMedia('(min-width:800px)').matches;const p=[...document.querySelectorAll('[data-power]')].filter(n=>n.getClientRects().length>0&&n.getBoundingClientRect().width>0);const m=document.querySelector('.monitor .monitor-power');return p.length===1&&p[0].dataset.power==='compact'&&!!p[0].closest('.connection-dock .dock-actions .power-frame')&&(!wide||!m||m.getClientRects().length===0)&&(!wide||p[0].getBoundingClientRect().height>=44)})()");
                checks[key+"_free_sources_shortcut_visible"]=await Wait("document.querySelector('.free-entry')?.getClientRects().length>0");
                if(language=="fa"||language=="en"){
                    using var image=File.Create(Path.Combine(folder,language+"-"+theme+"-"+width+".png"));await html29!.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                }
            }
            L.Language=data.Language="fa";data.Theme="dark";Width=480;ApplyTheme();Build();Activate();html29!.Focus();QueueHtml29();await Wait("document.documentElement.lang==='fa'&&document.querySelector('.profile')!==null");
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.free-entry').click()");
            checks["home_free_shortcut_opens_existing_sources_page"]=await Wait("document.querySelector('.native-page')?.textContent.includes("+JsonSerializer.Serialize(L.Text("SOURCE_ROVUNET"))+")&&document.querySelector('.native-page')?.textContent.includes('Aether')&&document.querySelector('.native-page')?.textContent.includes('Tor · Snowflake')");
            await CloseNavigation();QueueHtml29();await Wait("document.querySelector('.free-entry')!==null");
            string selected=data.SelectedId,order=string.Join(',',data.Profiles.Select(p=>p.Id));
            // A real pointer click focuses the card before the click fires.
            await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const n=document.querySelectorAll('.profile')[1];n.focus();n.click();})()");await Task.Delay(120);
            checks["html_first_click_selects_without_reordering_or_connecting"]=data.SelectedId!=selected&&state.State=="disconnected"&&string.Join(',',data.Profiles.Select(p=>p.Id))==order;
            // The rebuilt list must keep keyboard focus on the card the user clicked.
            checks["card_click_keeps_focus_on_clicked_card"]=await Wait("document.activeElement?.dataset?.profile==="+JsonSerializer.Serialize(data.SelectedId)+"&&document.querySelector('.profile.selected')?.dataset.profile==="+JsonSerializer.Serialize(data.SelectedId));
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.profile .actions button:nth-child(2)').click()");
            checks["html_menu_has_ping_and_accurate_https"]=await Wait("document.querySelector('.menu')?.textContent.includes("+JsonSerializer.Serialize(L.Text("QUICK_PING"))+")&&document.querySelector('.menu')?.textContent.includes("+JsonSerializer.Serialize(L.Text("DETAILED_HTTPS"))+")");
            if(!checks["html_menu_has_ping_and_accurate_https"])File.WriteAllText(Path.Combine(folder,"menu-debug.json"),await html29.CoreWebView2.ExecuteScriptAsync("document.body.innerText"));
            await html29.CoreWebView2.ExecuteScriptAsync("window.chrome.webview.postMessage({command:'close-menu'})");await Wait("!document.querySelector('.menu')");
            SettingsDialogFixture29();await Wait("document.querySelector('.native-page')!==null");
            checks["settings_projected_as_html_controls"]=await Wait("document.querySelectorAll('.native-page button').length>2&&document.querySelectorAll('.native-page input').length>0");
            await CloseNavigation();QueueHtml29();await Wait("document.querySelector('.hero')!==null");
            var form=Dialog("SETTINGS");var fields=new StackPanel();var input=new TextBox{Text="initial"};var check=new CheckBox{Content="Fixture option"};var choice=new ComboBox{ItemsSource=new[]{"One","Two"},SelectedIndex=0};int clicks=0;var action=Button("SAVE",()=>clicks++);fields.Children.Add(input);fields.Children.Add(check);fields.Children.Add(choice);fields.Children.Add(action);form.Content=fields;form.Show();QueueHtml29();await Wait("document.querySelector('.native-page input[type=text]')?.value==='initial'");
            await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const input=document.querySelector('.native-page input[type=text]');input.focus();input.value='Updated from HTML';input.dispatchEvent(new Event('input',{bubbles:true}));})()");await Task.Delay(250);
            checks["html_typing_updates_native_field"]=input.Text=="Updated from HTML";
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.native-page input[type=checkbox]').click()");await Task.Delay(120);checks["html_checkbox_updates_native_state"]=check.IsChecked==true;
            await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const select=document.querySelector('.native-page select');select.selectedIndex=1;select.dispatchEvent(new Event('change',{bubbles:true}));})()");await Task.Delay(120);checks["html_select_updates_native_state"]=choice.SelectedIndex==1;
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-native=\""+HtmlId29(action)+"\"]').click()");await Task.Delay(120);checks["html_button_calls_existing_handler_once"]=clicks==1;form.Close();QueueHtml29();await Wait("document.querySelector('.hero')!==null");
            var menuCheck=new MenuItem{Header="Fixture menu option",IsCheckable=true};var checkMenu=new ContextMenu();checkMenu.Items.Add(menuCheck);htmlPopup29=HtmlMenu29(checkMenu);QueueHtml29();await Wait("document.querySelector('.menu')!==null");await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.menu button').click()");await Task.Delay(120);checks["html_checkable_menu_changes_state"]=menuCheck.IsChecked;await Wait("!document.querySelector('.menu')");
            var import=BuildAddConfiguration(0);import.Show();QueueHtml29();checks["import_form_is_html_and_usable"]=await Wait("document.querySelector('.native-page textarea')!==null&&document.querySelectorAll('.native-page button').length>=3");import.Close();
            var subscription=BuildSubscriptionPage28(null,null);subscription.Show();QueueHtml29();checks["subscription_form_is_html_and_usable"]=await Wait("document.querySelectorAll('.native-page input[type=text]').length>=2");subscription.Close();
            var resolver=BuildResolverFinder(null);resolver.Show();QueueHtml29();checks["resolver_setup_has_html_fields_and_buttons"]=await Wait("document.querySelectorAll('.native-page input').length>0&&document.querySelectorAll('.native-page button').length>3");resolver.Close();
            var results=Dialog("SCAN_RESULTS");var entries=Enumerable.Range(0,160).Select(i=>new ScanEntry{Address="192.0.2."+(i+1)+":53",Selectable=true,Result=new(){Transport="tcp",Pass=true,Dns=true,ElapsedMS=12}}).ToArray();var resultList=new ListBox{ItemsSource=entries,SelectionMode=SelectionMode.Multiple};results.Content=resultList;results.Show();QueueHtml29();
            checks["html_resolver_results_bound_visible_page"]=await Wait("document.querySelectorAll('.scan-result').length===150");await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.scan-result input').click()");await Task.Delay(120);checks["html_resolver_checkbox_selects_existing_entry"]=resultList.SelectedItems.Contains(entries[0]);
            if(!await Wait("document.querySelector('.scan-list > .scan-paging button:last-child')?.disabled===false"))throw new InvalidOperationException("Next resolver page control missing");
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.scan-list > .scan-paging button:last-child').click()");
            checks["html_resolver_paging_preserves_remaining_results"]=await Wait("document.querySelectorAll('.scan-result').length===10&&document.querySelector('.scan-list')?.dataset.scanPage.endsWith(':150')&&document.querySelector('.scan-result input')?.dataset.scanKey.endsWith(':192.0.2.151:53')&&[...document.querySelectorAll('.scan-result input')].at(-1)?.dataset.scanKey.endsWith(':192.0.2.160:53')&&document.querySelector('.scan-paging button:last-child')?.disabled===true");
            if(!await Wait("document.querySelector('.scan-list > .scan-paging button:first-child')?.disabled===false"))throw new InvalidOperationException("Previous resolver page control missing");
            await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.scan-list > .scan-paging button:first-child').click()");
            checks["html_resolver_selection_survives_paging"]=await Wait("document.querySelectorAll('.scan-result').length===150&&document.querySelector('.scan-list')?.dataset.scanPage.endsWith(':0')&&document.querySelector('.scan-result input')?.checked===true")&&resultList.SelectedItems.Contains(entries[0]);results.Close();
            QueueHtml29();await Wait("document.querySelector('.hero')!==null");
            string snapshot=data.SelectedId;await html29.CoreWebView2.ExecuteScriptAsync("window.chrome.webview.postMessage({command:'execute',id:'0',value:'not-an-allowed-action'})");await Task.Delay(80);checks["unknown_bridge_command_is_inert"]=snapshot==data.SelectedId;
            string local=html29.CoreWebView2.Source;html29.CoreWebView2.Navigate("https://blocked.example.invalid/");await Task.Delay(100);checks["external_navigation_is_blocked"]=html29.CoreWebView2.Source==local;
            // Exercise both preferences inside this owned WebView; never change the OS setting.
            await html29.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia","{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}");
            checks["explicit_motion_on_overrides_reduced_preference"]=await Wait("getComputedStyle(document.querySelector('.profile .roll-track')).animationName!=='none'");
            data.MarqueeMotion="off";QueueHtml29();checks["explicit_motion_off_stops_animation"]=await Wait("getComputedStyle(document.querySelector('.profile .roll-track')).animationName==='none'");
            data.MarqueeMotion="on";QueueHtml29();
            await html29.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia","{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"no-preference\"}]}");
            Activate();html29.Focus();QueueHtml29();checks["html_active_window_can_animate"]=await Wait("document.body.classList.contains('active')&&document.querySelector('.profile .roll').dataset.overflow==='true'&&getComputedStyle(document.querySelector('.profile .roll-track')).animationPlayState==='running'&&getComputedStyle(document.querySelector('.profile .roll-track')).animationName!=='none'");
            await Task.Delay(2300);
            // Clock readings are from the actual renderer, not wall-clock estimates.
            string before=await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.profile .roll-track').getAnimations()[0]?.currentTime??-1");
            htmlLastModel29="";QueueHtml29();await Task.Delay(120);string after=await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.profile .roll-track').getAnimations()[0]?.currentTime??-1");
            checks["telemetry_render_keeps_marquee_progress"]=double.TryParse(before,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double first)&&double.TryParse(after,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double second)&&first>=2000&&second>=first&&second-first<700;
            var other=new Window{Owner=this,Width=200,Height=120,ShowInTaskbar=false,Title="Rovunet focus fixture"};other.Show();other.Activate();
            checks["explicit_motion_on_survives_blur"]=await Wait("!document.body.classList.contains('active')&&getComputedStyle(document.querySelector('.profile .roll-track')).animationPlayState==='running'");
            string frozen=await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.profile .roll-track').getAnimations()[0]?.currentTime??-1");await Task.Delay(180);string held=await html29.CoreWebView2.ExecuteScriptAsync("document.querySelector('.profile .roll-track').getAnimations()[0]?.currentTime??-1");
            checks["inactive_marquee_clock_advances"]=double.TryParse(frozen,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double blurStart)&&double.TryParse(held,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double blurEnd)&&blurEnd>blurStart;

            other.Close();Activate();html29.Focus();QueueHtml29();
            foreach(string stateName in new[]{"connecting","connected","disconnecting","disconnected"}){activeProfile=data.Profiles[0];SetState(new(){State=stateName});QueueHtml29();checks[stateName+"_html_title_updates_without_language_change"]=await Wait("document.querySelector('.hero-title')?.textContent==="+JsonSerializer.Serialize(L.Text(stateName.ToUpperInvariant())));checks[stateName+"_power_color_matches_state"]=await Wait("document.querySelector('.power').classList.contains('connected')==="+(stateName=="connected"?"true":"false"));}
            await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const spacer=document.createElement('div');spacer.style.height='1800px';document.querySelector('.home-scroll').append(spacer);document.querySelector('.home-scroll').scrollTop=300;})()");
            checks["scroll_keeps_connection_dock_pinned"]=await Wait("(()=>{const f=document.querySelector('.connection-dock'),s=document.querySelector('.home-scroll'),r=f.getBoundingClientRect();return s.scrollTop>=300&&r.bottom<=document.documentElement.clientHeight&&r.top>=s.getBoundingClientRect().bottom-1&&f.querySelector('.power')!==null})()");
            checks["dock_title_and_button_stay_inside"]=await Wait("(()=>{const card=document.querySelector('.hero').getBoundingClientRect();return ['.power-frame','.hero-title'].every(s=>{const r=document.querySelector(s).getBoundingClientRect();return r.top>=card.top&&r.bottom<=card.bottom})})()");
            checks["html_uses_local_packaged_assets"]=html29.CoreWebView2.Source==HtmlOrigin29+"/index.html";
        }catch(Exception error){checks["exception"]=false;File.WriteAllText(report+".error",error.ToString());}
        finally{durationTimer.Stop();htmlPageTimer29.Stop();certificateFetchFixture29=null;}
        bool passed=checks.Count>0&&checks.Values.All(value=>value);File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,realWebView2=true,ownerStoreTouched=false,liveRemoteNetwork=false,startUtc=start,endUtc=DateTimeOffset.UtcNow,pid=Environment.ProcessId},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
    void SettingsDialogFixture29()=>Dispatcher.BeginInvoke(()=>SettingsDialog());

    // Uses the actual window SizeChanged and WebView bridge, not Build() as a
    // substitute for resizing. Only synthetic data and an isolated WebView folder.
    internal async Task<bool> RunHtmlResize41(string report)
    {
        var checks=new Dictionary<string,bool>();var samples=new List<object>();
        string folder=Path.GetDirectoryName(report)!;Directory.CreateDirectory(folder);
        var heartbeat=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(16)};
        var clock=System.Diagnostics.Stopwatch.StartNew();double lastBeat=0,maxGap=0;
        heartbeat.Tick+=(_,_)=>{double now=clock.Elapsed.TotalMilliseconds;if(lastBeat>0)maxGap=Math.Max(maxGap,now-lastBeat);lastBeat=now;};
        async Task<bool> Wait(string expression,int timeout=15000){var until=DateTime.UtcNow.AddMilliseconds(timeout);while(DateTime.UtcNow<until){if(htmlReady29&&html29?.CoreWebView2!=null&&await html29.CoreWebView2.ExecuteScriptAsync("Boolean("+expression+")")=="true")return true;await Task.Delay(25);}return false;}
        string Quote(string value)=>JsonSerializer.Serialize(value);
        async Task Shot(string name){using var image=File.Create(Path.Combine(folder,name+".png"));await html29!.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);}
        try{
            storeSaveFixture28=()=>{};HtmlFixture29=true;htmlFixtureFolder29=folder;
            // The felt cost of a tap includes the encrypted store write the real
            // app performs; a no-op saver would hide it. A temp folder keeps the
            // owner's own store untouched.
            string storeFolder=Path.Combine(folder,"store");Directory.CreateDirectory(storeFolder);
            // Pay the one-time store warmup the app pays at startup, so the tap
            // measurement is the steady-state cost the owner sees.
            Rovunet.Platform.PrivateStore.SaveIn(storeFolder,"warmup.dpapi",new{at=DateTimeOffset.UtcNow});File.Delete(Path.Combine(storeFolder,"warmup.dpapi"));
            int saves41=0;long saveMs41=0;
            foreach(int count in new[]{200,500}){
                data.Profiles=Enumerable.Range(0,count).Select(i=>{var p=Importer.Single("socks5://127.0.0.1:"+(19000+i)+"#"+Uri.EscapeDataString("Synthetic path "+i+" · نام طولانی مسیر آزمایشی"));p.CollectionId="resize41-"+(i%6);p.CollectionName=i%6==5?"مجموعهٔ آزمایشی با نام بسیار طولانی فارسی برای سنجش حرکت متن":"Synthetic collection "+(i%6);return p;}).ToList();
                data.SelectedId=data.Profiles[0].Id;data.OpenCollectionId="resize41-0";data.CollectionExpansionRevision=1;data.MarqueeMotion="on";
                L.Language=data.Language="en";data.Theme="dark";Width=480;Height=900;ApplyTheme();Build();await StartHtml29();Activate();html29!.Focus();QueueHtml29();
                // Wait for this profile set's own render, not the previous one's
                // DOM, or the first timed resize measures that pending render.
                checks[count+"_loaded"]=await Wait("document.querySelectorAll('.collection').length===6&&document.querySelectorAll('.profile').length==="+((count+5)/6));
                await Task.Delay(200);
                var core=html29.CoreWebView2;
                // Timed real resizes; the 240ms settle is excluded from inputMs,
                // but included in the end-to-end settleMs and heartbeat window.
                heartbeat.Start();
                foreach(int width in new[]{1120,480,1120,480}){
                    var nativeRow=rows[0].Tile;await core.ExecuteScriptAsync("window.resizeNode41=document.querySelector('.home-scroll');window.resizeFocus41=document.querySelector('.profile');window.resizeFocus41.focus();window.resizeNode41.scrollTop=30");
                    maxGap=0;lastBeat=clock.Elapsed.TotalMilliseconds;var watch=System.Diagnostics.Stopwatch.StartNew();Width=width;double inputMs=watch.Elapsed.TotalMilliseconds;
                    await Task.Delay(240);bool compact=width<ContextThreshold;
                    bool settled=await Wait("document.querySelector('.workspace').classList.contains('compact')==="+(compact?"true":"false"));
                    double settleMs=watch.Elapsed.TotalMilliseconds;
                    bool nativeSame=ReferenceEquals(nativeRow,rows[0].Tile);
                    bool domSame=await core.ExecuteScriptAsync("window.resizeNode41===document.querySelector('.home-scroll')")=="true";
                    bool focusSame=await core.ExecuteScriptAsync("window.resizeFocus41===document.activeElement")=="true";
                    bool scrollSame=await core.ExecuteScriptAsync("Math.abs(document.querySelector('.home-scroll').scrollTop-30)<1")=="true";
                    samples.Add(new{count,width,inputMs,settleMs,maxDispatcherGapMs=maxGap,nativeCardsPreserved=nativeSame,domPreserved=domSame,focusPreserved=focusSame,scrollPreserved=scrollSame});
                    checks[count+"_"+samples.Count+"_resize_preserves_native_cards"]=nativeSame;
                    checks[count+"_"+samples.Count+"_resize_preserves_dom_focus"]=domSame&&focusSame&&scrollSame;
                    checks[count+"_"+samples.Count+"_resize_settles"]=settled;
                    checks[count+"_"+samples.Count+"_resize_no_second_stall"]=inputMs<500&&maxGap<750;
                }
                foreach(var next in new[]{WindowState.Maximized,WindowState.Normal}){
                    var nativeRow=rows[0].Tile;maxGap=0;lastBeat=clock.Elapsed.TotalMilliseconds;var watch=System.Diagnostics.Stopwatch.StartNew();WindowState=next;double inputMs=watch.Elapsed.TotalMilliseconds;await Task.Delay(300);
                    samples.Add(new{count,windowState=next.ToString(),inputMs,settleMs=watch.Elapsed.TotalMilliseconds,maxDispatcherGapMs=maxGap,nativeCardsPreserved=ReferenceEquals(nativeRow,rows[0].Tile)});
                    checks[count+"_"+next+"_preserves_native_cards"]=ReferenceEquals(nativeRow,rows[0].Tile);
                    checks[count+"_"+next+"_no_second_stall"]=inputMs<500&&maxGap<750;
                }
                heartbeat.Stop();
                // Select via the real HTML click handler, then close its group.
                string selectedBefore=data.SelectedId;
                await core.ExecuteScriptAsync("document.querySelectorAll('.profile')[1].click()");
                checks[count+"_click_selects_disconnected"]=await Wait("document.querySelectorAll('.profile')[1]?.classList.contains('selected')&&document.querySelectorAll('.profile.selected').length===1")&&state.State=="disconnected"&&data.SelectedId!=selectedBefore;
                // An overflowing Latin line must leave the box to the left and keep
                // going; it used to be pushed right and bounce back.
                checks[count+"_latin_overflow_scrolls_outward"]=await Wait("(()=>{const n=[...document.querySelectorAll('.profile-name')].find(n=>n.dataset.overflow==='true');if(!n)return false;const t=parseFloat(getComputedStyle(n).getPropertyValue('--travel'));const a=n.firstElementChild.getAnimations()[0];return t<0&&Math.abs(t)>2&&a&&a.playState==='running'})()");
                checks[count+"_persian_overflow_scrolls_outward"]=await Wait("(()=>{const n=[...document.querySelectorAll('.collection-name')].find(n=>n.dataset.overflow==='true');if(!n)return false;if(getComputedStyle(n).direction!=='rtl')return false;const t=parseFloat(getComputedStyle(n).getPropertyValue('--travel'));return t>2})()");
                string selectedGroup=CollectionKey(Selected!);string groupSelector="[data-group="+Quote(selectedGroup)+"] .collection-head";
                await core.ExecuteScriptAsync("document.querySelector("+Quote(groupSelector+" .actions button[aria-expanded]")+").click()");
                checks[count+"_closed_selected_group_visible"]=await Wait("document.querySelectorAll('.profile').length===0&&document.querySelector("+Quote(groupSelector)+")?.classList.contains('selected')");
                // Opening a different group must not move the selection indicator.
                string other=groups.First(g=>g.Key!=selectedGroup).Key;
                await core.ExecuteScriptAsync("document.querySelector("+Quote("[data-group="+Quote(other)+"] .collection-head .actions button[aria-expanded]")+").click()");
                checks[count+"_other_group_keeps_selection"]=await Wait("document.querySelector("+Quote(groupSelector)+")?.classList.contains('selected')&&document.querySelectorAll('.profile').length>0");
                foreach(string language in new[]{"fa","en"})foreach(string theme in new[]{"dark","light","amoled"}){
                    L.Language=data.Language=language;data.Theme=theme;ApplyTheme();Build();QueueHtml29();
                    checks[count+"_selected_"+language+"_"+theme]=await Wait("document.documentElement.lang==="+Quote(language)+"&&document.body.dataset.theme==="+Quote(theme)+"&&(()=>{const n=document.querySelector("+Quote(groupSelector)+");if(!n?.classList.contains('selected'))return false;const s=getComputedStyle(n);return s.boxShadow.includes('inset')&&s.borderTopColor!==getComputedStyle(document.querySelector('.collection-head:not(.selected)')).borderTopColor})()");
                    if(count==500&&language=="fa")await Shot("selected-collapsed-"+theme);
                }
                var focusWindow=new Window{Owner=this,Width=200,Height=120,ShowInTaskbar=false,Title="Synthetic focus fixture"};focusWindow.Show();focusWindow.Activate();
                checks[count+"_selection_survives_blur"]=await Wait("document.querySelector("+Quote(groupSelector)+")?.classList.contains('selected')");focusWindow.Close();Activate();
                // Tapping a card itself is a choice: the ring and the open list move
                // to that card, which is what the owner expects when disconnected.
                // Measure the whole felt path: encrypted store write (real), then
                // the page's own build and label measurement reported by app.js.
                storeSaveFixture28=()=>{var save=System.Diagnostics.Stopwatch.StartNew();Rovunet.Platform.PrivateStore.SaveInBackground(storeFolder,"profiles.dpapi",data);save.Stop();saveMs41=save.ElapsedMilliseconds;saves41++;};
                await core.ExecuteScriptAsync("window.__perf41={}");
                var tap=System.Diagnostics.Stopwatch.StartNew();
                await core.ExecuteScriptAsync("document.querySelector("+Quote("[data-group="+Quote(other)+"] .collection-label")+").click()");
                checks[count+"_card_tap_selects_that_collection"]=await Wait("document.querySelector("+Quote("[data-group="+Quote(other)+"] .collection-head")+")?.classList.contains('selected')&&document.querySelector("+Quote("[data-group="+Quote(other)+"] .profiles")+")!==null");
                checks[count+"_card_tap_releases_previous"]=await Wait("!document.querySelector("+Quote(groupSelector)+")?.classList.contains('selected')");
                tap.Stop();
                string perf41=await core.ExecuteScriptAsync("JSON.stringify(window.__perf41||{})");
                using var perfDoc=JsonDocument.Parse(JsonSerializer.Deserialize<string>(perf41)??"{}");
                long jsBuildMs=perfDoc.RootElement.TryGetProperty("buildMs",out var buildValue)?buildValue.GetInt64():-1;
                long jsMeasureMs=perfDoc.RootElement.TryGetProperty("measureMs",out var measureValue)?measureValue.GetInt64():-1;
                // A card with hundreds of paths must open without a multi-second stall.
                samples.Add(new{count,cardTapMs=tap.ElapsedMilliseconds,jsBuildMs,jsMeasureMs,saveMs=saveMs41,saves=saves41});
                checks[count+"_card_tap_under_1200ms"]=tap.ElapsedMilliseconds<1200;
                checks[count+"_card_tap_saves_once"]=saves41>=1&&saveMs41<400;
                checks[count+"_card_tap_builds_under_250ms"]=jsBuildMs>=0&&jsBuildMs<250;
                checks[count+"_card_tap_measure_under_250ms"]=jsMeasureMs>=0&&jsMeasureMs<250;
            }
            // Choosing an accent must keep Settings open instead of dropping the
            // user back on Home.
            _ = Dispatcher.BeginInvoke(()=>SettingsDialog());
            checks["settings_page_open_for_accent"]=await Wait("document.querySelector('.native-page')!==null");
            string accentBefore=data.AccentColor;
            await html29!.CoreWebView2.ExecuteScriptAsync("(()=>{const b=document.querySelectorAll('.native-page .n-button.swatch')[1];if(b)b.click()})()");
            // The click travels through the WebView bridge, so wait for the state
            // itself instead of assuming the DOM check implies the command ran.
            async Task<bool> State(Func<bool> ready){var until=DateTime.UtcNow.AddSeconds(15);while(DateTime.UtcNow<until){if(ready())return true;await Task.Delay(25);}return false;}
            checks["accent_click_keeps_settings_open"]=await State(()=>data.AccentColor!=accentBefore)
                &&await Wait("document.querySelector('.native-page')!==null")&&NavigationDepth>0;
            string themeBefore=data.Theme;
            // A theme switch must not send the app to the basement while a large
            // collection is loaded: time the switch end to end.
            var themeWatch=System.Diagnostics.Stopwatch.StartNew();
            await html29!.CoreWebView2.ExecuteScriptAsync("(()=>{const b=[...document.querySelectorAll('.native-page .n-button')].find(n=>n.getAttribute('aria-label')==="+Quote(L.Text("LIGHT_THEME"))+");if(b)b.click()})()");
            bool themeStateOk=await State(()=>data.Theme=="light");long themeStateMs=themeWatch.ElapsedMilliseconds;
            bool themePageOk=await Wait("document.querySelector('.native-page')!==null");long themePageMs=themeWatch.ElapsedMilliseconds;
            checks["theme_click_keeps_settings_open"]=themeStateOk&&themePageOk&&NavigationDepth>0;
            if(!checks["theme_click_keeps_settings_open"])
                File.WriteAllText(Path.Combine(folder,"theme-debug.json"),await html29!.CoreWebView2.ExecuteScriptAsync("JSON.stringify({theme:document.body.dataset.theme,depth:document.querySelectorAll('.native-page').length,labels:[...document.querySelectorAll('.native-page .n-button')].map(b=>b.getAttribute('aria-label')).slice(0,40)})"));
            bool themePainted=await Wait("document.body.dataset.theme==='light'");
            themeWatch.Stop();
            samples.Add(new{themeSwitch=true,ms=themeWatch.ElapsedMilliseconds,stateMs=themeStateMs,pageMs=themePageMs,painted=themePainted,profiles=data.Profiles.Count});
            checks["theme_switch_under_900ms"]=themeWatch.ElapsedMilliseconds<900&&themePainted;
            if(themeBefore!="light"){data.Theme=themeBefore;ApplyTheme();QueueHtml29();}
            await CloseNavigation();QueueHtml29();await Wait("document.querySelector('.hero')!==null");
            // Review17: use actual HTML menu clicks and leave a second card present.
            L.Language=data.Language="en";data.CollectionCountryFilters.Clear();data.CountryFilter="DE";
            var m1=Importer.Single("socks5://127.0.0.1:19801#Mahsa Germany");
            var m2=Importer.Single("socks5://127.0.0.1:19802#Mahsa Canada");
            var w=Importer.Single(FreeRoutes08.Create("free-warp-psiphon",""));
            foreach(var p in new[]{m1,m2}){p.CollectionId="mahsa17";p.CollectionName="Mahsa";}
            m1.CountryCode="DE";m2.CountryCode="CA";w.CollectionId="free17";w.CollectionName="WARP + Psiphon";
            data.Profiles=[m1,m2,w];data.SelectedId=w.Id;data.OpenCollectionId="mahsa17";collectionRuns.Clear();Build();QueueHtml29();
            string mh="document.querySelector('[data-group=mahsa17]')",fw="document.querySelector('[data-group=free17]')";
            checks["country17_two_cards_initially"]=await Wait(mh+"?.querySelectorAll('.profile').length===2&&"+fw+"!=null");
            await html29!.CoreWebView2.ExecuteScriptAsync(mh+".querySelector('.actions button:last-child').click()");
            // Windows can return the native country name (Deutschland), regardless of UI language.
            var germany=groups.Single(g=>g.Key=="mahsa17").Menu.Items.OfType<MenuItem>().Single(i=>Equals(i.Tag,"DE"));
            string targetButton="[...document.querySelectorAll('.menu button')].find(b=>b.getAttribute('aria-label')==="+Quote(germany.Header.ToString()!)+"&&!b.disabled)";
            checks["country17_menu_has_germany"]=await Wait("!!("+targetButton+")");
            await html29.CoreWebView2.ExecuteScriptAsync("("+targetButton+")?.click()");
            checks["country17_real_html_filter_keeps_other_card"]=await Wait(mh+"?.querySelectorAll('.profile').length===1&&"+fw+"!=null")&&CountryFilter17("mahsa17")=="DE"&&CountryFilter17("free17")=="";
            activeProfile=m1;connectionAttempt28=w;SetState(new(){State="connecting"});QueueHtml29();
            checks["country17_actual_html_connecting_owns_only_target"]=await Wait(fw+"?.querySelector('.collection-activity')?.textContent.includes('Connecting')&&!("+mh+"?.querySelector('.collection-activity')?.textContent||'').includes('Connecting')");
            await Shot("review17-filter-connecting");SetState(new());activeProfile=null;connectionAttempt28=null;SetCountryFilter("mahsa17","");
            _ = Dispatcher.BeginInvoke(()=>PublicSourcesPage());
            checks["public_sources_open"]=await Wait("document.querySelector('.native-page')!==null");
            // A key-carrying build must offer the real Free button; a public build
            // must explain itself and offer no action at all.
            checks["free_card_matches_build"]=await Wait(RovunetFreeCatalog.Enabled
                ?"[...document.querySelectorAll('.native-page .n-surface')].some(n=>n.textContent.includes("+Quote(L.Text("SOURCE_ROVUNET"))+")&&n.querySelectorAll('button').length===1&&!n.querySelector('input,a'))"
                :"[...document.querySelectorAll('.native-page .n-surface')].some(n=>n.textContent.includes("+Quote(L.Text("SOURCE_ROVUNET"))+")&&n.textContent.includes("+Quote(L.Text("ROVUNET_FREE_UNAVAILABLE"))+")&&!n.querySelector('button,input,a'))");
            await Shot("free-unavailable");await CloseNavigation();QueueHtml29();await Wait("document.querySelector('.hero')!==null");
            // Native fallback must catch up to a width change skipped by HTML.
            Width=1120;await Task.Delay(240);HtmlFailed29();
            checks["native_fallback_current_layout"]=!htmlReady29&&navigationShell?.Opacity==1&&navigationShell.IsHitTestVisible&&compactLayout==(ActualWidth<ContextThreshold);
        }catch(Exception error){checks["exception"]=false;File.WriteAllText(report+".error",error.ToString());}
        finally{heartbeat.Stop();durationTimer.Stop();htmlPageTimer29.Stop();htmlResize29.Stop();storeSaveFixture28=null;}
        bool passed=checks.Count>0&&checks.Values.All(value=>value);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,samples,realWebView2=true,ownerStoreTouched=false,liveRemoteNetwork=false,storageLatencyMeasured=false,version=Version},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
}
