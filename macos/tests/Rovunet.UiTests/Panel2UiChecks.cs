using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

static class Panel2UiChecks
{
 static object? Call(MainWindow w,string method,params object?[] args)=>typeof(MainWindow).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(w,args);
 static AppState State(MainWindow w)=>(AppState)typeof(MainWindow).GetField("data",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(w)!;
 static void Settle(Window w){for(int i=0;i<4;i++){Dispatcher.UIThread.RunJobs();w.UpdateLayout();}}
 static void Close(MainWindow w){typeof(MainWindow).GetField("exiting",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(w,true);w.Close();}
 public static void Run(Action<bool,string> check)
 {
  const string token="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
  var uri=new Uri("https://panel.fixture.invalid/v2/sub/"+token+".windows.json");var clock=DateTimeOffset.UtcNow;
  string Body(int revision=2,string period="11111111111111111111111111111111",int confirmed=10)=>JsonSerializer.Serialize(new{version=2,server_id=token,account_id="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",period_id=period,revision,account_status="active",limit_kind="finite",limit_bytes=100,expiry_kind="unknown",expires_at=(string?)null,confirmed_bytes=confirmed,pending_bytes=(long?)null,coverage="partial",measurement="accounted_lower_bound",sampled_at=(string?)null,generated_at=clock.AddSeconds(revision==1?1:0)});
  var item=MacProtocols.Single("vless://00000000-0000-4000-8000-000000000001@server.fixture.invalid:443?type=ws&security=tls&path=%2Fdata#Fixture");item.ItemId="stable-item";
  foreach(string scenario in new[]{"good","new-period","older","identity","invalid","tls","redirect","missing","502","503"}){
   var seed=SubscriptionMerge.Apply(new AppState{Language="en"},uri,[item],"Fixture",null);var sub=seed.Subscriptions.Single();
   string original=Body();PanelAccountStore2.Accept(seed,uri,sub.Id,PanelAccount2.Read(original));sub.StatusBody=original;seed.SelectedId=seed.Profiles.Single().Id;seed.Pinned.Add(seed.SelectedId);
   var directory=Directory.CreateTempSubdirectory();try{
    var store=new PrivateStore(directory.FullName,new Vault());store.Load<AppState>();store.Save(seed);byte[] before=File.ReadAllBytes(Path.Combine(directory.FullName,"profiles.enc"));
    string updated=item.Raw.Replace("#Fixture","#Updated");var calls=new List<Uri>();
    Task<SubscriptionClient.Payload> Download(Uri target,int _,CancellationToken cancellation){
     calls.Add(target);if(target==uri)return Task.FromResult(new SubscriptionClient.Payload(JsonSerializer.Serialize(new{version=1,items=new[]{new{id=item.ItemId,link=updated}}}),clock,"total=99999;expire=1999999999"));
     string body=scenario switch{
      "tls"=>throw new SafeError("FETCH_TLS_FAILED"),"redirect"=>throw new SafeError("FETCH_REDIRECT_FAILED"),"missing"=>throw new SafeError("STATUS_NOT_FOUND"),"502"=>throw new SafeError("FETCH_BAD_GATEWAY"),"503"=>throw new SafeError("FETCH_STATUS_UNAVAILABLE"),
      "invalid"=>"{}","identity"=>Body(3).Replace("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","cccccccccccccccccccccccccccccccc"),
      "older"=>Body(1),"new-period"=>Body(1,"22222222222222222222222222222222",0),_=>Body(3)};
     return Task.FromResult(new SubscriptionClient.Payload(body,clock,""));
    }
    var window=new MainWindow(seed,true,subscriptionDownload:Download);typeof(MainWindow).GetField("store",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(window,store);window.Show();Settle(window);
    var job=(Task)Call(window,"UpdateSubscription",sub.Id)!;for(int i=0;i<200&&!job.IsCompleted;i++){Settle(window);Thread.Sleep(2);}job.GetAwaiter().GetResult();
    var saved=store.Load<AppState>();bool success=scenario is "good" or "new-period" or "missing" or "502" or "503";
    bool changed=!before.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(directory.FullName,"profiles.enc")));
    check(calls.SequenceEqual(new[]{uri,MacPanelStatus.StatusUri(uri)!}),"status2-exact-private-request-"+scenario);
    check(changed==success&&saved.Profiles.Single().Raw==(success?updated:item.Raw)&&saved.Pinned.Contains(seed.SelectedId)&&saved.SelectedId==seed.SelectedId,"status2-atomic-refresh-preserves-identity-"+scenario);
    if(scenario is "missing" or "502" or "503"){
     check(saved.Subscriptions.Single().StatusBody==original&&!saved.StatusReceipts.ContainsKey(sub.Id),"status2-http-error-preserves-stale-authoritative-cache-"+scenario);
     string display=(string)Call(window,"PanelUsageText",State(window).Subscriptions.Single())!;check(display.Contains(L.Text("MAC_STATUS_STALE"))&&!display.StartsWith(L.Text("MAC_ACCOUNT_ACTIVE"),StringComparison.Ordinal),"status2-http-error-never-advertises-current-active-"+scenario);
    }
    Close(window);
   }finally{directory.Delete(true);}
  }
  {
   var seed=SubscriptionMerge.Apply(new AppState{Language="en"},uri,[item],"Fixture",null);var sub=seed.Subscriptions.Single();var v2=PanelAccount2.Read(Body());PanelAccountStore2.Accept(seed,uri,sub.Id,v2);sub.StatusBody=Body();string id=seed.Profiles.Single().Id;seed.Pinned.Add(id);seed.SelectedId=id;
   var w=new MainWindow(seed,true);w.Show();Settle(w);var alias=new Uri("https://panel.fixture.invalid/v2/sub/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.json");
   var payload=new SubscriptionClient.Payload(Body(3),clock,"");var plan=Call(w,"PrepareSubscription",alias,ImportReview.Read(JsonSerializer.Serialize(new{version=1,items=new[]{new{id=item.ItemId,link=item.Raw}}})),"Fixture",null,"",payload,null)!;
   var late=Call(w,"PrepareSubscription",alias,ImportReview.Read(JsonSerializer.Serialize(new{version=1,items=new[]{new{id=item.ItemId,link=item.Raw}}})),"Fixture",null,"",payload,null)!;
   ((Task<bool>)Call(w,"ApplySubscription",plan,CancellationToken.None)!).GetAwaiter().GetResult();
   check(State(w).Subscriptions.Count==1&&State(w).Subscriptions.Single().Id==sub.Id&&State(w).Profiles.Single().Id==id&&State(w).Pinned.Contains(id)&&State(w).SelectedId==id,"status2-UI-token-alias-keeps-source-item-pins-and-choice");
   bool rejected=false;try{((Task<bool>)Call(w,"ApplySubscription",late,CancellationToken.None)!).GetAwaiter().GetResult();}catch(SafeError e){rejected=e.Code=="MAC_IMPORT_REVIEW_REQUIRED";}check(rejected,"status2-late-plan-cannot-overwrite-newer-state");Close(w);
  }
  {
   var profiles=Enumerable.Range(0,3).Select(i=>{var p=MacProtocols.Single(item.Raw.Replace("#Fixture","#"+i));p.CollectionId="card-"+i;return p;}).ToList();
   var w=new MainWindow(new AppState{Language="en",Profiles=profiles,Expanded=new(){{"card-0",true},{"card-1",true}}},true);w.Show();Settle(w);
   check(State(w).Expanded.Count==1,"UI-restores-at-most-one-expanded-card");Call(w,"ToggleCollection","card-2");check(State(w).Expanded.Count==1&&State(w).Expanded["card-2"],"UI-toggle-closes-other-cards");Call(w,"ToggleCollection","card-2");Call(w,"BuildCards");check(State(w).Expanded.Count==0,"UI-refresh-keeps-all-closed");Call(w,"ShowSearch");Call(w,"GoHome");check(State(w).Expanded.Count==0,"UI-search-does-not-expand-cards");
   Call(w,"ShowSettings");Settle(w);var reduced=w.GetVisualDescendants().OfType<CheckBox>().Single(c=>c.Name=="ReducedMotionOption");reduced.IsChecked=true;Settle(w);check(State(w).ReducedMotion&&OverflowMarquee.GetReducedMotion(w),"reduced-motion-setting-applies-to-window");Call(w,"GoHome");Settle(w);check(w.GetVisualDescendants().OfType<OverflowMarquee>().All(OverflowMarquee.GetReducedMotion),"reduced-motion-setting-inherits-into-all-home-texts");
   var directory=Directory.CreateTempSubdirectory();try{
    var store=new PrivateStore(directory.FullName,new Vault());store.Load<AppState>();store.Save(State(w));typeof(MainWindow).GetField("store",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(w,store);
    string stateBefore=JsonSerializer.Serialize(State(w));byte[] bytesBefore=File.ReadAllBytes(Path.Combine(directory.FullName,"profiles.enc"));
    using(var held=new FileStream(Path.Combine(directory.FullName,".profiles-write-lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))try{Call(w,"ToggleCollection","card-1");}catch(TargetInvocationException){}
    check(stateBefore==JsonSerializer.Serialize(State(w))&&bytesBefore.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(directory.FullName,"profiles.enc"))),"expansion-save-failure-preserves-live-and-encrypted-state");
   }finally{directory.Delete(true);}
   Close(w);
  }
  {
   var fields=Importer.Fields(ManualProfiles.Native("ssh","Sharing fixture","server.fixture.invalid",22,"fixture","test"));fields[34]="0";var locked=MacProtocols.Single("rovunet://"+Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join('|',fields))));
   var w=new MainWindow(new AppState{Language="en",Profiles=[locked,item]},true);w.Show();Settle(w);
   var menu=(ContextMenu)Call(w,"PathMenu",locked)!;check(menu.Items.OfType<MenuItem>().Where(x=>x.Tag is "EXPORT_PROFILE" or "SHARE_QR").All(x=>!x.IsEnabled&&x.Header!.ToString()!.Contains(L.Text("MAC_SHARING_LOCKED"))),"restricted-export-and-QR-disabled-with-visible-reason");
   Call(w,"ShareQr",new List<Profile>{item});Settle(w);var dialog=w.OwnedWindows.Single();Settle(dialog);dialog.GetVisualDescendants().OfType<Button>().Single(b=>b.Content as string==L.Text("CONFIRM")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int i=0;i<20;i++)Settle(w);
   var bitmap=(WriteableBitmap)w.GetVisualDescendants().OfType<Image>().Single(i=>i.Source is WriteableBitmap).Source!;
   int width=bitmap.PixelSize.Width,height=bitmap.PixelSize.Height;var pixels=new byte[width*height*4];using(var lockedPixels=bitmap.Lock())for(int y=0;y<height;y++)Marshal.Copy(lockedPixels.Address+y*lockedPixels.RowBytes,pixels,y*width*4,width*4);
   var decoded=new ZXing.BarcodeReaderGeneric().Decode(new ZXing.RGBLuminanceSource(pixels,width,height,ZXing.RGBLuminanceSource.BitmapFormat.BGRA32));check(decoded?.Text==item.Raw,"shareable-QR-renders-and-decodes-original-config");using var png=new MemoryStream();bitmap.Save(png,PngBitmapEncoderOptions.Default);check(png.Length>500&&png.ToArray().AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}),"QR-bitmap-saves-valid-PNG");Close(w);
  }
 }
 sealed class Vault:ISecretVault{public byte[] GetOrCreateKey()=>new byte[32];}
}
