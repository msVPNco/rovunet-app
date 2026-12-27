using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Rovunet.Core;
namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    internal async Task<bool> RunHtmlNavigation30(string report)
    {
        var checks=new Dictionary<string,bool>();string phase="start",folder=Path.GetDirectoryName(report)!;Directory.CreateDirectory(folder);
        try{
            data.Profiles=[Importer.Single("socks5://127.0.0.1:19453#Navigation fixture")];data.Profiles[0].CollectionId="navigation30";data.OpenCollectionId="navigation30";data.SelectedId=data.Profiles[0].Id;data.CollectionExpansionRevision=1;
            string language=Environment.GetEnvironmentVariable("ROVUNET_HTML30_LANGUAGE")??"en",theme=Environment.GetEnvironmentVariable("ROVUNET_HTML30_THEME")??"dark";if(!new[]{"en","fa","ru","zh-CN"}.Contains(language)||!new[]{"dark","light","amoled"}.Contains(theme))throw new InvalidOperationException("Invalid fixture variant");
            L.Language=data.Language=language;data.Theme=theme;Width=480;Height=850;ApplyTheme();Build();await StartHtml29();Activate();html29!.Focus();
            async Task<bool> Wait(string expression){for(int i=0;i<100;i++){if(html29.CoreWebView2!=null&&await html29.CoreWebView2.ExecuteScriptAsync("Boolean("+expression+")").WaitAsync(TimeSpan.FromSeconds(4))=="true")return true;await Task.Delay(40);}return false;}
            async Task Click(string expression){if(!await Wait(expression+"!=null"))throw new InvalidOperationException("Missing action at "+phase);await html29.CoreWebView2.ExecuteScriptAsync("("+expression+").click()").WaitAsync(TimeSpan.FromSeconds(4));}
            string Find(string label,string prefix="")=>"[...document.querySelectorAll("+JsonSerializer.Serialize(prefix+"button")+")].find(button=>button.getAttribute('aria-label')==="+JsonSerializer.Serialize(label)+")";
            async Task Back(){await Click(Find(L.Text("BACK"),".native-page "));checks[phase+"_back_to_home"]=await Wait("document.querySelector('.hero')!==null");}
            checks["shell_loaded"]=await Wait("document.querySelector('.hero')!==null");
            checks["requested_theme_is_actually_rendered"]=await Wait("document.body.dataset.theme==="+JsonSerializer.Serialize(theme));
            phase="toolbar_settings";await Click(Find(L.Text("SETTINGS"),".topbar "));checks[phase+"_opens_by_html_click"]=await Wait("document.querySelector('.native-page input[type=checkbox]')!==null");
            var firstCheck=Visuals<CheckBox>(pageStack[^1].PageVisual).First();bool prior=firstCheck.IsChecked==true;await Click("document.querySelector('.native-page input[type=checkbox]')");await Task.Delay(200);checks["second_html_message_updates_open_settings"]=firstCheck.IsChecked!=prior;await Back();
            phase="manual";await Click("document.querySelector('.add')");await Wait("document.querySelector('.menu')!==null");await Click(Find(L.Text("ADD_MANUAL"),".menu "));checks["protocol_picker_opens_from_add_menu"]=await Wait("document.querySelector('button[aria-label=SOCKS5]')!==null");
            phase="all_manual_forms";
            string[] expectedProtocols=["REALITY","XHTTP","VLESS WS","VLESS Encryption","gRPC","HTTPUpgrade","SSH","SOCKS5","Trojan","VMess","Shadowsocks","NaiveProxy","DNSTT","NoizDNS","VayDNS","Soar","Slipstream","Hysteria2","WireGuard","AmneziaWG","mKCP","AnyTLS","TUIC","Mieru","Tor","DoH","TrustTunnel"];
            string[] available = JsonSerializer.Deserialize<string[]>(await html29.CoreWebView2.ExecuteScriptAsync("Array.from(document.querySelectorAll('.native-page [data-protocol]'),b=>b.getAttribute('aria-label'))"))??[];
            checks["picker_complete"]=expectedProtocols.ToHashSet().SetEquals(available)&&available.Length==expectedProtocols.Length;
            const string pageBounds="(()=>{const p=document.querySelector('.page-scroll'),bar=p?.querySelector('.n-toolbar');return !!bar && p.scrollWidth<=p.clientWidth+1 && bar.scrollWidth<=bar.clientWidth+1 && [...p.querySelectorAll('label[for]')].every(l=>!!l.control)})()";
            foreach(string protocol in available.Distinct()){
                phase="form_"+protocol;
                string picker=Find(protocol,".native-page ");
                if(!await Wait(picker+"!=null"))throw new InvalidOperationException("Missing protocol: "+protocol);
                await html29.CoreWebView2.ExecuteScriptAsync("("+picker+").scrollIntoView({block:'center'})");
                string offsetBefore=await html29.CoreWebView2.ExecuteScriptAsync("Math.round(document.querySelector('.page-scroll').scrollTop)");
                await Click(picker);
                bool opened=await Wait("document.querySelector('.page-scroll')?.dataset.depth==='2'&&!!document.querySelector('.native-page input,.native-page textarea,.native-page select')");
                checks[phase+"_opens"]=opened&&NavigationDepth==2;
                if(!opened)throw new InvalidOperationException("Could not open "+protocol);
                checks[phase+"_layout"]=await Wait(pageBounds);
                await Click(Find(L.Text("BACK"),".native-page "));
                checks[phase+"_returns"]=await Wait("document.querySelector('.page-scroll')?.dataset.depth==='1'&&!!document.querySelector('[data-protocol]')&&Math.abs(document.querySelector('.page-scroll').scrollTop-"+offsetBefore+")<=2");
                if(NavigationDepth!=1)throw new InvalidOperationException("Could not leave "+protocol);
            }
            phase="manual";
            foreach(string preset in new[]{"Aether · WARP","Psiphon","WARP + Psiphon"}){
                await Click(Find(preset,".native-page "));
                checks[preset+"_country"]=await Wait("document.querySelector('.native-page select')?.options.length==="+(preset=="Aether · WARP"?1:13));
                await Click(Find(L.Text("BACK"),".native-page "));
                checks[preset+"_back"]=await Wait("document.querySelector('[data-protocol]')!==null");
            }
            await Click(Find("SOCKS5",".native-page "));checks["nested_protocol_form_opens_from_html"]=await Wait("document.querySelector('.native-page input[type=text]')!==null");checks["nested_protocol_depth_is_two"]=NavigationDepth==2;
            await Click(Find(L.Text("BACK"),".native-page "));checks["nested_back_returns_to_picker"]=await Wait("document.querySelector('button[aria-label=SOCKS5]')!==null");await Back();
            phase="card_edit";await Click("document.querySelector('.profile .actions button:first-child')");checks["card_edit_opens_from_html"]=await Wait("document.querySelector('.native-page input[type=text]')!==null");
            checks["back_save_title_share_compact_toolbar"]=await Wait("(()=>{const bar=document.querySelector('.n-toolbar'),a=bar?.querySelectorAll('button');if(a?.length!==2)return false;const x=a[0].getBoundingClientRect(),y=a[1].getBoundingClientRect();return Math.abs(x.y-y.y)<1&&bar.getBoundingClientRect().height<=56})()");
            using(var image=File.Create(Path.Combine(folder,"edit-"+language+"-"+theme+".png")))await html29.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
            await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const input=document.querySelector('.native-page input[type=text]');input.value='Saved from HTML';input.dispatchEvent(new Event('change',{bubbles:true}));})()");await Click(Find(L.Text("SAVE"),".page-actions "));checks["toolbar_save_closes_editor"]=await Wait("document.querySelector('.hero')!==null");checks["toolbar_save_applies_edited_profile"]=data.Profiles[0].Name=="Saved from HTML";
            phase="import";await Click("document.querySelector('.add')");await Wait("document.querySelector('.menu')!==null");await Click(Find(L.Text("ADD_LINK_FILE"),".menu "));checks["import_has_selectable_html_tabs"]=await Wait("document.querySelectorAll('.n-tabs button').length>=2");await Click("document.querySelectorAll('.n-tabs button')[1]");checks["qr_tab_switches_content"]=await Wait("document.querySelector('.n-tabs button:nth-child(2)')?.getAttribute('aria-selected')==='true'&&document.querySelector('.native-page textarea')===null");await Back();
            phase="subscription";await Click("document.querySelector('.add')");await Wait("document.querySelector('.menu')!==null");await Click(Find(L.Text("ADD_SUBSCRIPTION"),".menu "));checks["subscription_opens_from_html"]=await Wait("document.querySelectorAll('.native-page input[type=text]').length>=2");await Back();
            // Exercise local page factories with synthetic records; do not invoke save, export or network actions.
            var fixtureProfile=data.Profiles[0];
            var fixtureDns=Importer.Single(ManualProfiles.Dns("slipstream","slipstream-socks","s.example.invalid","127.0.0.1:5353","udp","","127.0.0.1","22","fixture","fixture"));
            var fixtureSub=new Rovunet.Core.Subscription{Id="audit",Name="Sample",Url="https://example.invalid/sub"};
            var localPages=new (string Key,Action Open)[]{
                ("chain",()=>BuildChainEditor25().Show()),
                ("bank",()=>BuildResolverBankPicker(null,_=>{}).Show()),
                ("routing",()=>BuildRoutingPage28([fixtureProfile]).Show()),
                ("raw",()=>BuildRawEditor(fixtureProfile).Show()),
                ("dns_editor",()=>BuildDnsProfileEditor(fixtureDns).Show()),
                ("subscription_details",()=>BuildSubscriptionDetails28(fixtureSub).Show()),
                ("updates",()=>BuildAppUpdatePage28(checkOnOpen:false).Show()),
                ("language",LanguageDialog),
                ("help",Help),
                ("move",()=>MoveProfiles([fixtureProfile])),
                ("rename",()=>Rename([fixtureProfile])),
                ("general",GeneralPage),
                ("collections",CollectionManagement),
                ("backup",BackupExport),
                ("connection",ConnectionDetails),
                ("dns_check",DnsDialog),
                ("resolver",()=>BuildResolverFinder(null).Show()),
                ("sources",PublicSourcesPage),
                ("resolver_save",()=>SaveScannedResolvers(["192.0.2.1"])),
                ("timing",()=>SlipTimingDialog(fixtureDns)),
                ("confirm",()=>{Confirm("Local review");}),
                ("bundle",()=>{BundlePassword(this,true);})
            };
            foreach(var route in localPages){
                phase="local_"+route.Key;
                if(NavigationDepth!=0)throw new InvalidOperationException("Expected home before "+phase);
                var operation=Dispatcher.InvokeAsync(route.Open);
                bool rendered=await Wait("document.querySelector('.page-scroll')?.dataset.depth==='1'&&!!document.querySelector('.n-toolbar button')&&!!document.querySelector('.page-title')?.textContent.trim()");
                checks[phase+"_opens"]=rendered&&NavigationDepth==1;
                if(!rendered)throw new InvalidOperationException("No page for "+phase);
                checks[phase+"_bounds"]=await Wait(pageBounds);
                if(route.Key=="chain")checks["two_initial_chain_layers"]=await Wait("document.querySelectorAll('[data-chain-layer]').length===2");
                if(route.Key=="bundle")checks["bundle_passwords_masked"]=await Wait("document.querySelectorAll('.native-page input[type=password]').length===2");
                await Back();
                await operation.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            // The one-click entry uses the actual HTML -> native button -> saved profile
            // -> Connect path. Replace only the network boundary with a fixture here;
            // the WindowsSmoke free08 suite independently tests real HTTPS traffic.
            phase="free_quick_actions";
            var calls=new List<Profile>();
            routingConnectFixture28=p=>{calls.Add(p);return Task.CompletedTask;};
            int initialProfiles=data.Profiles.Count;
            foreach(string kind in new[]{"free-warp","free-psiphon","free-warp-psiphon","free-warp-psiphon"}){
                int before=calls.Count;
                var operation=Dispatcher.InvokeAsync(PublicSourcesPage);
                var action=Find(L.Text("CONNECT")+" · "+FreeRoutes08.Title(kind),".native-page ");
                if(!await Wait(action+"!=null"))throw new InvalidOperationException("Free quick button missing");
                if(!await Wait("document.querySelector('.native-page select')?.options.length===13"))throw new InvalidOperationException("Free country selection missing");
                await html29.CoreWebView2.ExecuteScriptAsync("(()=>{const s=document.querySelector('.native-page select');s.selectedIndex=1;s.dispatchEvent(new Event('change',{bubbles:true}));})()");
                var country=Visuals<ComboBox>(pageStack[^1].PageVisual).Single(c=>Equals(c.Tag,"FREE_QUICK_COUNTRY"));
                for(int i=0;i<60&&country.SelectedIndex!=1;i++)await Task.Delay(25);
                if(country.SelectedIndex!=1)throw new InvalidOperationException("Free country selection did not reach native");
                await Click(action);
                bool home=await Wait("document.querySelector('.hero')!==null");
                await operation.Task.WaitAsync(TimeSpan.FromSeconds(5));
                for(int i=0;i<100&&(calls.Count==before||busy);i++)await Task.Delay(25);
                checks["quick_"+kind+"_"+before]=home&&calls.Count==before+1&&FreeRoutes08.Kind(calls[^1].Raw)==kind&&FreeRoutes08.Region(calls[^1].Raw)==(kind=="free-warp"?"":"DE")&&data.SelectedId==calls[^1].Id;
            }
            checks["quick_free_reuses_existing_route"]=data.Profiles.Count==initialProfiles+3&&calls.Count==4&&calls[2].Id==calls[3].Id;
            routingConnectFixture28=null;
            phase="wide_general_navigation";Width=1120;Build();QueueHtml29();await Wait("!document.querySelector('.workspace').classList.contains('compact')");await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector('.page-title')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("SETTINGS"),".native-page "));checks["wide_menu_settings_opens_from_html"]=await Wait("document.querySelector('.native-page input[type=checkbox]')!==null");await Back();
            phase="about";await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector('.page-title')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("ABOUT"),".native-page "));checks["wide_menu_about_opens_from_html"]=await Wait("document.querySelector('.native-page img')!==null");await Back();
            phase="resolver";await Click(Find(L.Text("SECTION_GENERAL"),".topbar "));if(!await Wait("document.querySelector('.page-title')?.textContent==="+JsonSerializer.Serialize(L.Text("SECTION_GENERAL"))))throw new InvalidOperationException("General menu did not open");await Click(Find(L.Text("DNS_SCANNER"),".native-page "));checks["resolver_menu_opens_from_html"]=await Wait("document.querySelector('.native-page')!==null");await Back();
            checks["no_network_agent_or_owner_store_used"]=client==null&&testing==null&&state.State=="disconnected";
        }catch(Exception error){checks["exception_at_"+phase]=false;File.WriteAllText(report+".error",error.ToString());}
        finally{routingConnectFixture28=null;foreach(var page in DialogWindow.OpenPages.Where(p=>p.PageHost==this).Reverse().ToArray())page.Close();htmlPageTimer29.Stop();durationTimer.Stop();}
        bool passed=checks.Count>0&&checks.Values.All(v=>v);File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,entry="actual HTML click -> WebMessageReceived -> existing native action -> nested HTML page -> HTML back",ownerStoreTouched=false,liveNetwork=false},new JsonSerializerOptions{WriteIndented=true}));return passed;
    }
}
