using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    // Test-only switches; normal startup always uses the new scheduler.
    bool benchmarkLegacy18,benchmarkActual18;
    internal async Task<bool> RunBatchProof18(string report)
    {
        var samples=new List<object>();var checks=new Dictionary<string,bool>();
        using var lifetime=new CancellationTokenSource();
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        int targetPort=((IPEndPoint)listener.LocalEndpoint).Port;
        using var cert=X509CertificateLoader.LoadPkcs12FromFile(Environment.GetEnvironmentVariable("ROVUNET_TEST_PFX")??throw new InvalidOperationException(),"fixture-only",X509KeyStorageFlags.UserKeySet);
        // The disposable CI runner explicitly installs the matching test root before
        // invoking this fixture. Production TLS validation remains entirely unchanged.
        int requests=0;
        async Task Serve(TcpClient socket){
            using(socket)
            using(var tls=new SslStream(socket.GetStream())){
                try{
                    await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},lifetime.Token);
                    var header=new byte[8192];int count=0;
                    while(count<header.Length){
                        int n=await tls.ReadAsync(header.AsMemory(count,1),lifetime.Token);if(n==0)return;count+=n;
                        if(count>=4&&header[count-4]==13&&header[count-3]==10&&header[count-2]==13&&header[count-1]==10)break;
                    }
                    Interlocked.Increment(ref requests);
                    // Real handshake, controlled small response delay, no external traffic.
                    await Task.Delay(150,lifetime.Token);
                    await tls.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n"),lifetime.Token);
                }catch{}
            }
        }
        var accept=Task.Run(async()=>{try{while(!lifetime.IsCancellationRequested){var socket=await listener.AcceptTcpClientAsync(lifetime.Token);_=Serve(socket);}}catch(OperationCanceledException){}catch(SocketException)when(lifetime.IsCancellationRequested){}});
        Process? server=null;ProcessJob? owner=null;
        var before=new WinInetProxy().Read();
        try{
            networkFixtureMode=true;benchmarkActual18=true;storeSaveFixture28=()=>{};
            const string valid="00000000-0000-4000-8000-000000000001",invalid="00000000-0000-4000-8000-000000000002";
            using var reserve=new TcpListener(IPAddress.Loopback,0);reserve.Start();int port=((IPEndPoint)reserve.LocalEndpoint).Port;reserve.Stop();
            // The testing server can only forward to our local TLS target.
            string config=JsonSerializer.Serialize(new{log=new{loglevel="none"},inbounds=new[]{new{listen="127.0.0.1",port,protocol="vless",settings=new{clients=new[]{new{id=valid}},decryption="none"},streamSettings=new{network="raw",security="none"}}},outbounds=new[]{new{protocol="freedom",settings=new{redirect="127.0.0.1:"+targetPort}}}});
            string exe=Path.Combine(AppContext.BaseDirectory,"engines","xray.exe");
            using(var file=File.OpenRead(exe))
                if(!Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(file)).Equals(SharedProbe18.EngineHash,StringComparison.OrdinalIgnoreCase))throw new SafeError("ENGINE_HASH_MISMATCH");
            owner=new ProcessJob();
            server=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,Arguments="run -c stdin:",RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(exe)!})??throw new SafeError("CORE_START_FAILED");
            try{owner.Assign(server);}catch{server.Kill(true);throw;}
            async Task Drain(StreamReader r){try{var b=new char[2048];while(await r.ReadAsync(b)>0){}}catch{}}
            _=Drain(server.StandardOutput);_=Drain(server.StandardError);
            await server.StandardInput.WriteAsync(config);server.StandardInput.Close();
            using(var ready=new CancellationTokenSource(TimeSpan.FromSeconds(10))){
                while(true){ready.Token.ThrowIfCancellationRequested();if(server.HasExited)throw new SafeError("CORE_START_FAILED");using var c=new TcpClient();try{await c.ConnectAsync(IPAddress.Loopback,port,ready.Token);break;}catch(SocketException){await Task.Delay(60,ready.Token);}}
            }
            // Mixed good credentials, bad credentials, and unreachable socket.
            // TCP ping is expected to accept the wrong-credential rows; HTTPS must reject them.
            using var dead=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);dead.Bind(new IPEndPoint(IPAddress.Loopback,0));int deadPort=((IPEndPoint)dead.LocalEndPoint!).Port;
            var members=Enumerable.Range(0,80).Select(i=>Importer.Single($"vless://{(i%8==6?invalid:valid)}@127.0.0.1:{(i%8==7?deadPort:port)}?encryption=none&security=none&type=tcp#Path-{i}")).ToList();
            var expected=members.Take(80).Where((p,i)=>i%8<6).Select(p=>p.Id).ToHashSet();
            foreach(var p in members){p.CollectionId="proof18";p.CollectionName="Batch proof";}
            data.LatencyUrl="https://localhost:"+targetPort+"/";data.ProbeFallbacks=false;
            data.OpenCollectionId="proof18";data.SelectedId=members[0].Id;
            double legacyMs=0,newMs=0;
            foreach(bool quick in new[]{true,false}){
                foreach(bool legacy in new[]{true,false}){
                    benchmarkLegacy18=legacy;data.Profiles=members.ToList();data.PingMeasurements.Clear();data.Measurements.Clear();collectionRuns.Clear();Build();await Idle18();
                    int beforeRequests=Volatile.Read(ref requests);
                    var watch=Stopwatch.StartNew();
                    StartCollectionTest(members,1,quick);
                    await collectionTask!.WaitAsync(TimeSpan.FromMinutes(6));watch.Stop();
                    var result=collectionRuns["proof18"];
                    var pass=result.Results.Where(x=>quick?x.Value.Error.Length==0:x.Value.Verified).Select(x=>x.Key).ToHashSet();
                    bool accurate=quick?pass.SetEquals(members.Where((p,i)=>i%8!=7).Select(p=>p.Id)):pass.SetEquals(expected);
                    string name=(quick?"tcp":"https")+(legacy?"_preview17":"_preview18");
                    checks[name+"_complete_and_exact"]=result.Completed==80&&accurate&&!result.Cancelled&&result.Error.Length==0;
                    if(!quick){if(legacy)legacyMs=watch.Elapsed.TotalMilliseconds;else newMs=watch.Elapsed.TotalMilliseconds;}
                    if(!quick&&!legacy)checks["shared_core_actually_used"]=result.SharedCores>0&&result.LegacyProbes<20;
                    if(quick)checks[name+"_no_https"]=beforeRequests==Volatile.Read(ref requests);
                    samples.Add(new{name,ms=watch.Elapsed.TotalMilliseconds,firstVerifiedMs=result.FirstPassMs,passed=result.Passed,completed=result.Completed,result.SharedCores,result.LegacyProbes,result.SequentialRetries,httpsRequests=Volatile.Read(ref requests)-beforeRequests,expected=quick?70:60,accurate});
                }
            }
            checks["https_faster_than_previous"]=newMs>0&&legacyMs>newMs;
            checks["no_proxy_mutation"]=new WinInetProxy().Read()==before;
            checks["no_connection_agent_left"]=client==null&&testing==null;
            // Accurate mode requires all three real TLS samples to pass.
            benchmarkLegacy18=false;data.Profiles=members.Take(6).ToList();collectionRuns.Clear();Build();await Idle18();
            StartCollectionTest(data.Profiles,3,false);await collectionTask!.WaitAsync(TimeSpan.FromMinutes(2));
            checks["accurate_three_tls_samples"]=collectionRuns["proof18"].Passed==6&&data.Profiles.All(p=>data.Measurements.TryGetValue(p.Id,out var m)&&m.Attempts==3&&m.Passes==3);
            // The same smart selector used by the one-click free collection
            // must pick a genuinely verified path, even with bad candidates first.
            routeHints18.Clear();
            using(var smartDeadline=new CancellationTokenSource(TimeSpan.FromSeconds(30))){
                var smartWatch=Stopwatch.StartNew();
                var winner=await FindSmart18(members.Where((p,i)=>i%8>=6).Concat(members.Where((p,i)=>i%8<6)),data.LatencyUrl,smartDeadline.Token);
                checks["smart_selects_authenticated_path"]=winner!=null&&expected.Contains(winner.Id);
                samples.Add(new{name="smart-preview18",ms=smartWatch.Elapsed.TotalMilliseconds,passed=winner!=null?1:0,expected=1,accurate=winner!=null&&expected.Contains(winner.Id)});
            }
            // Cancellation while several real sockets are blocked in a handshake.
            using(var stall=new TcpListener(IPAddress.Loopback,0)){
                stall.Start(32);int stallPort=((IPEndPoint)stall.LocalEndpoint).Port;
                data.Profiles=Enumerable.Range(0,8).Select(i=>Importer.Single($"vless://{valid}@127.0.0.1:{stallPort}?encryption=none&security=none&type=tcp#Stall-{i}")).ToList();
                foreach(var p in data.Profiles){p.CollectionId="proof18";p.CollectionName="Batch proof";}
                data.SelectedId=data.Profiles[0].Id;collectionRuns.Clear();Build();await Idle18();
                StartCollectionTest(data.Profiles,1,false);
                var until=Stopwatch.StartNew();
                while(collectionRuns["proof18"].SharedCores==0&&until.Elapsed<TimeSpan.FromSeconds(15))await Task.Delay(25);
                bool started=collectionRuns["proof18"].SharedCores>0;
                var cancelWatch=Stopwatch.StartNew();CancelCollectionTest();await collectionTask!.WaitAsync(TimeSpan.FromSeconds(5));cancelWatch.Stop();
                checks["cancel_shared_real_socket"]=started&&collectionRuns["proof18"].Cancelled&&collectionRuns["proof18"].Passed==0;
                samples.Add(new{name="cancel-preview18",ms=cancelWatch.Elapsed.TotalMilliseconds});
            }
            // Direct TLS with a mismatched host must never turn green through the new engine.
            benchmarkLegacy18=false;data.Profiles=members.Take(8).ToList();data.SelectedId=data.Profiles[0].Id;data.LatencyUrl="https://127.0.0.1:"+targetPort+"/";collectionRuns.Clear();Build();await Idle18();
            StartCollectionTest(data.Profiles,1,false);await collectionTask!.WaitAsync(TimeSpan.FromMinutes(2));
            checks["tls_name_mismatch_not_verified"]=collectionRuns["proof18"].Passed==0;
        }catch(Exception e){checks["exception"]=false;File.WriteAllText(report+".error",e.GetType().Name);}
        finally{
            if(currentCollection is{Running:true}){CancelCollectionTest();try{await collectionTask!.WaitAsync(TimeSpan.FromSeconds(20));}catch{checks["cleanup"]=false;}}
            benchmarkLegacy18=benchmarkActual18=false;networkFixtureMode=false;storeSaveFixture28=null;
            owner?.Dispose();if(server!=null){try{if(!server.HasExited)await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}catch{checks["server_cleanup"]=false;}server.Dispose();}
            lifetime.Cancel();listener.Stop();try{await accept;}catch{}
        }
        bool passed=checks.Count>=11&&checks.Values.All(x=>x);
        File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,samples,scope="actual Xray / TCP / VLESS credentials / TLS / HTTP, same frozen preview17 algorithm and candidate on one runner, local fixtures, no public VPN endpoints",runner=Environment.OSVersion.VersionString},new JsonSerializerOptions{WriteIndented=true}));
        return passed;
    }
}
