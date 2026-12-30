using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Controls;
using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    internal async Task<bool> RunSourceAlignment(string report)
    {
        var checks=new Dictionary<string,bool>();
        string phase="renderer";
        const string oldUrl="https://old.example.invalid/list";
        const string newUrl="https://new.example.invalid/list";
        const string oldPath="socks5://127.0.0.1:19451#Saved";
        const string newPath="socks5://127.0.0.1:19452#Replacement";
        string oldSource=Importer.Fingerprint(oldUrl),newSource=Importer.Fingerprint(newUrl);
        async Task<string> Script(string js)=>
            await html29!.CoreWebView2.ExecuteScriptAsync(js).WaitAsync(TimeSpan.FromSeconds(4));
        async Task<bool> Wait(string js)
        {
            for(int i=0;i<100;i++){
                if(htmlReady29&&await Script("Boolean("+js+")")=="true")return true;
                await Task.Delay(35);
            }
            return false;
        }
        string ButtonWith(string label)=>"[...document.querySelectorAll('.native-page button')].find(b=>b.getAttribute('aria-label')==="+JsonSerializer.Serialize(label)+")";
        async Task Click(string expression)
        {
            if(!await Wait(expression+"!=null"))throw new InvalidOperationException("Missing action");
            await Script("("+expression+").click()");
        }
        try {
            L.Language=data.Language="en";data.Theme="dark";Width=480;Height=840;ApplyTheme();Build();Activate();
            await StartHtml29();
            phase="psiphon_flags";
            var connection=new TaskCompletionSource<Profile>(TaskCreationOptions.RunContinuationsAsynchronously);
            routingConnectFixture28=profile=>{connection.TrySetResult(profile);return Task.CompletedTask;};
            var sources=Dispatcher.InvokeAsync(PublicSourcesPage);
            const string select="document.querySelector('.native-page .country-select')";
            checks["psiphon_dropdown_flags_and_bare_auto"]=await Wait(
                select+"?.options.length===13&&[..."+select+".options].slice(1).every(o=>o.querySelector('img')?.naturalWidth>0)&&"+
                select+".options[1].textContent==='DE'&&[..."+select+".options].some(o=>o.textContent==='US'&&o.querySelector('img').src.endsWith('/us.png'))&&"+
                "!"+select+".options[0].querySelector('img')&&!"+select+".querySelector('selectedcontent img')");
            checks["public_source_list_and_separate_available_connection"]=await Wait(
                "document.querySelector('.native-page')?.textContent.includes('Mahsa')&&document.querySelector('.native-page')?.textContent.includes('Anonymous')&&"+
                ButtonWith(L.Text("ADD_SUBSCRIPTION"))+"==null&&"+ButtonWith(L.Text("CONNECT")+" · "+PsiphonDisplay08)+"!=null&&"+
                ButtonWith(L.Text("CONNECT")+" · Aether · WARP")+"!=null&&"+ButtonWith(L.Text("CONNECT")+" · WARP + Psiphon")+"!=null&&"+
                "!document.querySelector('.native-page')?.textContent.includes('Tor · Snowflake')");
            await Script("(()=>{const s="+select+";s.value=String([...s.options].findIndex(o=>o.textContent==='US'));s.dispatchEvent(new Event('change',{bubbles:true}));})()");
            checks["selected_us_keeps_graphic"]=await Wait(select+"?.querySelector('selectedcontent img')?.src.endsWith('/us.png')&&"+
                select+".querySelector('selectedcontent').textContent==='US'");
            var picker=Visuals<ComboBox>(pageStack[^1].PageVisual).Single(x=>Equals(x.Tag,"FREE_QUICK_COUNTRY"));
            checks["native_picker_carries_flag_and_same_code"]=picker.SelectedItem is FreeCountryOption{Code:"US",Flag:not null}
                &&picker.Items[0] is FreeCountryOption{Code:"",Flag:null};
            await Click(ButtonWith(L.Text("CONNECT")+" · "+PsiphonDisplay08));
            var selected=await connection.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await sources.Task.WaitAsync(TimeSpan.FromSeconds(5));
            checks["selected_region_reaches_existing_connect_path"]=FreeRoutes08.Kind(selected.Raw)=="free-psiphon"&&FreeRoutes08.Region(selected.Raw)=="US";
            foreach(var (kind,region) in new[]{("free-warp",""),("free-warp-psiphon","DE")}){
                phase=kind;
                if(!await Wait("document.querySelector('.hero')!==null"))
                    throw new InvalidOperationException("The previous source page did not close");
                var route=new TaskCompletionSource<Profile>(TaskCreationOptions.RunContinuationsAsynchronously);
                routingConnectFixture28=profile=>{route.TrySetResult(profile);return Task.CompletedTask;};
                var opened=Dispatcher.InvokeAsync(PublicSourcesPage);
                if(!await Wait(select+"?.options[1]?.textContent==='DE'"))throw new InvalidOperationException("Missing country picker");
                await Script("(()=>{const s="+select+";s.selectedIndex=1;s.dispatchEvent(new Event('change',{bubbles:true}));})()");
                var country=Visuals<ComboBox>(pageStack[^1].PageVisual).Single(x=>Equals(x.Tag,"FREE_QUICK_COUNTRY"));
                for(int i=0;i<60&&country.SelectedIndex!=1;i++)await Task.Delay(25);
                if(country.SelectedItem is not FreeCountryOption{Code:"DE"})throw new InvalidOperationException("Country selection did not reach the native control");
                await Click(ButtonWith(L.Text("CONNECT")+" · "+AetherDisplay08(kind)));
                var profile=await route.Task.WaitAsync(TimeSpan.FromSeconds(5));
                await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));
                checks[kind+"_uses_expected_region"]=FreeRoutes08.Kind(profile.Raw)==kind&&FreeRoutes08.Region(profile.Raw)==region;
            }
            routingConnectFixture28=null;
            phase="personal_add_menu";
            await Click("document.querySelector('.add')");
            string addSubscription="[...document.querySelectorAll('.menu button')].find(b=>b.getAttribute('aria-label')==="+JsonSerializer.Serialize(L.Text("ADD_SUBSCRIPTION"))+")";
            await Click(addSubscription);
            checks["personal_subscription_opens_from_add_menu"]=await Wait("document.querySelectorAll('.native-page input[type=text]').length>=2");
            if(pageStack.Count>0)pageStack[^1].Close();

            phase="empty_snapshots";
            CommitSubscription20(new Uri(oldUrl),[Importer.Single(oldPath)],"Original");
            foreach(string broken in new[]{"","<html>Unavailable</html>","[]","{\"version\":1,\"items\":[],\"items\":[]}" }){
                subscriptionFetchFixture28=(_,_,_)=>Task.FromResult(new SubscriptionClient.Payload(broken,null,""));
                await UpdateCollection20(oldSource);
                if(data.Profiles.All(p=>p.SourceId!=oldSource))throw new InvalidOperationException("Malformed feed cleared the card");
            }
            checks["malformed_or_untyped_empty_preserves_saved_paths"]=true;
            subscriptionFetchFixture28=(_,_,_)=>Task.FromResult(new SubscriptionClient.Payload(PublicFeed.EmptySnapshot,null,""));
            await RefreshStartupCards23();
            checks["startup_explicit_empty_removes_only_members_and_keeps_source"]=data.Profiles.All(p=>p.SourceId!=oldSource)
                &&data.Subscriptions.Any(s=>s.Id==oldSource)&&data.Profiles.Contains(selected);
            using(var aes=Aes.Create()){
                aes.Key=Encoding.ASCII.GetBytes("ca815ecfdb1f153a");
                string cipher=Convert.ToBase64String(aes.EncryptCbc(Encoding.UTF8.GetBytes("""{"mci":[],"mtn":[]}"""),
                    Encoding.ASCII.GetBytes("lvcas56410c97lpb"),PaddingMode.PKCS7));
                var emptyMahsa=await PublicFeed.FetchUsing28(PublicFeed.MahsaUrl,
                    (_,_,_)=>Task.FromResult(new SubscriptionClient.Payload(cipher,null,"")));
                checks["valid_encrypted_mahsa_empty_keeps_explicit_meaning"]=PublicFeed.IsExplicitEmpty(emptyMahsa.Body);
            }

            phase="edit_link";
            CommitSubscription20(new Uri(oldUrl),[Importer.Single(oldPath)],"Original");
            var prior=data.Profiles.Single(p=>p.SourceId==oldSource);
            data.PinnedProfileIds.Add(prior.Id);
            var item=CollectionMenu([prior]).Items.OfType<MenuItem>().FirstOrDefault(i=>Equals(i.Tag,"EDIT"));
            checks["card_offers_link_edit"]=item?.Header?.ToString()?.Contains(L.Text("SUBSCRIPTION_URL"))==true;
            var requests=new List<Uri>();
            SubscriptionClient.HttpFixture=_=>new UpdateFixtureHandler28((request,_)=>{
                requests.Add(request.RequestUri!);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(newPath)});
            });
            var edit=BuildSubscriptionPage28(oldSource);edit.Show();
            var address=Visuals<TextBox>(edit.PageVisual).Single(x=>Equals(x.Tag,"SUBSCRIPTION_URL_INPUT"));
            address.Text=newUrl;QueueHtml29();
            var save=ButtonWith(L.Text("SAVE"));
            await Click(save);
            if(!await Wait("document.querySelector('.native-page')?.textContent.includes("+JsonSerializer.Serialize(L.Text("IMPORT_REVIEW_CONFIRM"))+")"))
                throw new InvalidOperationException("No link preview");
            checks["link_preview_preserves_original_until_save"]=requests.Count==1&&requests[0].AbsoluteUri==newUrl
                &&data.Subscriptions.Single().Url==oldUrl&&data.Profiles.Any(p=>p.Id==prior.Id);
            await Click(save);
            checks["link_edit_replaces_card_and_isolates_previous_identity"]=await Wait("document.querySelector('.hero')!==null")
                &&requests.Count==1&&data.Subscriptions.Single() is { } saved&&saved.Id==newSource&&saved.Url==newUrl&&saved.Name=="Original"
                &&data.Profiles.Single(p=>p.SourceId==newSource).Raw==newPath&&data.Profiles.All(p=>p.Id!=prior.Id)
                &&!data.PinnedProfileIds.Contains(prior.Id);
        }
        catch(Exception error){checks["exception_"+phase]=false;File.WriteAllText(report+".error",error.ToString());}
        finally{
            routingConnectFixture28=null;SubscriptionClient.HttpFixture=null;subscriptionFetchFixture28=null;
            foreach(var page in pageStack.ToArray().Reverse())page.Close();
        }
        bool passed=checks.Count==14&&checks.Values.All(ok=>ok);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks},new JsonSerializerOptions{WriteIndented=true}));
        return passed;
    }
}
