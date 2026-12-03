using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

static class Panel32CompanionUiChecks
{
    static object? Call(MainWindow w,string method,params object?[] args)=>typeof(MainWindow).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(w,args);
    static AppState State(MainWindow w)=>(AppState)typeof(MainWindow).GetField("data",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(w)!;
    static void Pump(MainWindow w){Dispatcher.UIThread.RunJobs();w.UpdateLayout();}
    static void Close(MainWindow w){typeof(MainWindow).GetField("exiting",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(w,true);w.Close();}
    public static void Run(Action<bool,string> check)
    {
        var now=DateTimeOffset.UtcNow;
        string Cert(){using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var req=new CertificateRequest("CN=t.fixture.invalid",key,HashAlgorithmName.SHA256);using var cert=req.CreateSelfSigned(now.AddDays(-1),now.AddDays(2));return cert.ExportCertificatePem();}
        string firstPem=Cert(),replacementPem=Cert();
        const string token="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",account="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",period="11111111111111111111111111111111";
        var source=new Uri("https://panel.fixture.invalid/sub/"+token+".windows.json");
        string Status()=>JsonSerializer.Serialize(new{version=1,server_id=token,account_id=account,period_id=period,revision=2,account_status="active",expires_at=(string?)null,limit_bytes=(long?)null,used_bytes=(long?)null,metering_status="not_metered",sampled_at=(string?)null,generated_at=DateTimeOffset.UtcNow});
        var original=MacProtocols.Single(ManualProfiles.Dns("slipstream","Companion UI","t.fixture.invalid","1.1.1.1:53","udp","","","22","",""));original.ItemId="slipstream-socks";
        string Companion(string pem){var cert=MacSlipTrust.Certificate(pem,DateTimeOffset.UtcNow);return JsonSerializer.Serialize(new{version=1,server_id=token,account_id=account,period_id=period,items=new[]{new{profile_id=original.ItemId,transport="slipstream",domain="t.fixture.invalid",certificate_pem=cert.Pem,certificate_sha256=cert.DerSha256,not_after=cert.NotAfter.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)}}});}
        foreach(string scenario in new[]{"accept","cancel","cancel-token","404","503","bad-binding","tls","missing-status","save-failure","late-profile"}){
            var seed=SubscriptionMerge.Apply(new AppState{Language="en"},source,[original],"Fixture",null);var profile=seed.Profiles.Single();
            string before=JsonSerializer.Serialize(seed);int downloads=0,discovery=0;
            Task<SubscriptionClient.Payload> Fetch(Uri uri,int port,CancellationToken cancellation){
                downloads++;
                if(uri.AbsolutePath.EndsWith(".status.json"))return scenario=="missing-status"?Task.FromException<SubscriptionClient.Payload>(new SafeError("STATUS_NOT_FOUND")):Task.FromResult(new SubscriptionClient.Payload(Status(),DateTimeOffset.UtcNow,""));
                check(uri.AbsolutePath=="/sub/"+token+".trust.json","panel32-ui-windows-source-uses-shared-trust-alias-"+scenario);
                if(scenario is "404" or "503" or "tls")throw new SafeError(scenario=="404"?"STATUS_NOT_FOUND":scenario=="503"?"FETCH_STATUS_UNAVAILABLE":"FETCH_TLS_FAILED");
                return Task.FromResult(new SubscriptionClient.Payload(scenario=="bad-binding"?Companion(firstPem).Replace(account,token):Companion(firstPem),DateTimeOffset.UtcNow,""));
            }
            var directory=Directory.CreateTempSubdirectory();try{
                var vault=new Vault();var store=new PrivateStore(directory.FullName,vault);store.Load<AppState>();store.Save(seed);
                var window=new MainWindow(seed,true,subscriptionDownload:Fetch,certificateDiscovery:(p,c)=>{discovery++;throw new Exception("unexpected discovery");});
                typeof(MainWindow).GetField("store",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(window,store);window.Show();Pump(window);
                before=JsonSerializer.Serialize(State(window));
                using var cancellation=new CancellationTokenSource();
                var job=(Task)Call(window,"EnsureSlipIdentity",profile,cancellation.Token,false)!;Pump(window);
                bool dialog=scenario is "accept" or "cancel" or "cancel-token" or "save-failure" or "late-profile";
                check((window.OwnedWindows.Count>0)==dialog,"panel32-ui-confirm-only-after-valid-status-and-companion-"+scenario);
                if(dialog){
                    var concurrent=(Task)Call(window,"EnsureSlipIdentity",profile,CancellationToken.None,false)!;
                    check(concurrent.IsFaulted&&concurrent.Exception!.GetBaseException() is SafeError{Code:"MAC_OPERATION_BUSY"}&&downloads==2,"panel32-ui-single-concurrent-enrollment-"+scenario);
                    if(scenario=="cancel-token")cancellation.Cancel();
                    else{
                        if(scenario=="save-failure")vault.Fail=true;
                        if(scenario=="late-profile")State(window).Profiles.Single().Raw=MacDnsEditing.Apply(profile,new Dictionary<int,string>{{3,"changed.fixture.invalid"}},"1.1.1.1:53","udp","").Raw;
                        var sheet=window.OwnedWindows.Single();
                        var buttons=sheet.GetVisualDescendants().OfType<Button>().ToArray();
                        var button=buttons.Single(b=>b.Content as string==L.Text(scenario=="cancel"?"CANCEL":"CONFIRM"));
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                }
                for(int i=0;i<50&&!job.IsCompleted;i++){Pump(window);Thread.Sleep(2);}
                check(job.IsCompleted,"panel32-ui-preflight-completes-or-cancels-"+scenario);
                bool success=scenario=="accept";
                check(success?job.IsCompletedSuccessfully:job.IsFaulted||job.IsCanceled,"panel32-ui-result-"+scenario);
                check(discovery==0,"panel32-ui-no-hidden-TOFU-fallback-"+scenario);
                if(success){
                    check(State(window).PanelSlipPins.Count==1&&State(window).SlipCertificates.Count==0,"panel32-ui-approval-commits-one-bound-pin");
                    int oldDownloads=downloads;var again=(Task)Call(window,"EnsureSlipIdentity",profile,CancellationToken.None,false)!;
                    check(again.IsCompletedSuccessfully&&downloads==oldDownloads&&window.OwnedWindows.Count==0,"panel32-ui-reuse-no-repeat-prompt-or-fetch");
                    vault.Fail=false;var restored=new PrivateStore(directory.FullName,vault).Load<AppState>();
                    check(MacSlipTrust.Stored(restored,restored.Profiles.Single(),DateTimeOffset.UtcNow)==MacSlipTrust.Certificate(firstPem,DateTimeOffset.UtcNow).Pem,"panel32-ui-encrypted-restart-reuses-bound-pin");
                }else{
                    check(State(window).PanelSlipPins.Count==0,"panel32-ui-error-or-cancel-no-pin-commit-"+scenario);
                    if(scenario!="late-profile")check(JsonSerializer.Serialize(State(window))==before,"panel32-ui-failure-atomic-state-"+scenario);
                    vault.Fail=false;check(new PrivateStore(directory.FullName,vault).Load<AppState>().PanelSlipPins.Count==0,"panel32-ui-save-rollback-preserves-encrypted-state-"+scenario);
                }
                Close(window);
            }finally{directory.Delete(true);}
        }
        // A source-scoped manually approved pin wins on normal connection;
        // deliberate review is the only path which offers a changed companion.
        var manual=SubscriptionMerge.Apply(new AppState{Language="en"},source,[original],"Fixture",null);var manualProfile=manual.Profiles.Single();manual.Subscriptions.Single().StatusBody=Status();
        var binding=MacSlipTrust.Bind(manual,manualProfile,Status());MacSlipTrust.Enroll(manual,manualProfile,binding,MacSlipTrust.Certificate(firstPem,now),now,true);
        int calls=0;var recovery=new MainWindow(manual,true,subscriptionDownload:(u,p,c)=>{calls++;return Task.FromResult(new SubscriptionClient.Payload(u.AbsolutePath.EndsWith(".status.json")?Status():Companion(replacementPem),DateTimeOffset.UtcNow,""));});recovery.Show();Pump(recovery);
        var reuse=(Task)Call(recovery,"EnsureSlipIdentity",manualProfile,CancellationToken.None,false)!;
        check(reuse.IsCompletedSuccessfully&&calls==0,"panel32-ui-manual-bound-certificate-priority");
        var review=(Task)Call(recovery,"EnsureSlipIdentity",manualProfile,CancellationToken.None,true)!;Pump(recovery);
        check(recovery.OwnedWindows.Count==1&&!review.IsCompleted,"panel32-ui-explicit-changed-identity-review-needs-confirmation");
        recovery.OwnedWindows.Single().GetVisualDescendants().OfType<Button>().Single(b=>b.Content as string==L.Text("CONFIRM")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(int i=0;i<20&&!review.IsCompleted;i++)Pump(recovery);
        check(review.IsCompletedSuccessfully&&MacSlipTrust.Stored(State(recovery),manualProfile,DateTimeOffset.UtcNow)==MacSlipTrust.Certificate(replacementPem,now).Pem,"panel32-ui-explicit-confirmed-recovery-installs-replacement");Close(recovery);
        bool tlsRejected=Task.Run(async()=>{
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var request=new CertificateRequest("CN=wrong.fixture.invalid",key,HashAlgorithmName.SHA256);
            using var cert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddDays(1));
            using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);listener.Start();
            int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var server=Task.Run(async()=>{try{using var client=await listener.AcceptTcpClientAsync(cancel.Token);using var ssl=new System.Net.Security.SslStream(client.GetStream());await ssl.AuthenticateAsServerAsync(new System.Net.Security.SslServerAuthenticationOptions{ServerCertificate=cert},cancel.Token);}catch{}});
            bool rejected=false;try{_=await SubscriptionClient.Fetch(new Uri("https://127.0.0.1:"+port+"/sub/"+token+".trust.json"),cancellation:cancel.Token);}catch(SafeError e){rejected=e.Code=="FETCH_TLS_FAILED";}
            cancel.Cancel();await server;return rejected;
        }).GetAwaiter().GetResult();
        check(tlsRejected,"panel32-production-companion-client-rejects-untrusted-CA-and-wrong-hostname-without-trust-store-change");
    }
    sealed class Vault:ISecretVault {public bool Fail;public byte[] GetOrCreateKey()=>Fail?throw new SafeError("PRIVATE_STORE_FAILED"):new byte[32];}
}
