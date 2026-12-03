using System.Text.Json;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using Rovunet.Core;
using Rovunet.Platform;
if(args is ["--stdin",var candidateHelper,var packetTest,var configDriver]){
    // Owner-selected profile only, in memory. Never write raw links, credentials,
    // generated engine configuration or engine diagnostics into the report.
    string raw=await new StreamReader(Console.OpenStandardInput()).ReadLineAsync()??"";
    if(raw.Length>Importer.MaxBytes)throw new SafeError("IMPORT_TOO_LARGE");
    var profile=MacProtocols.Single(raw.Trim());
    if(!profile.Protocol.Contains("WS",StringComparison.OrdinalIgnoreCase)||!profile.CanConnect)throw new SafeError("INVALID_IMPORT");
    var report=new List<object>();
    int Port(){using var p=new TcpListener(IPAddress.Loopback,0);p.Start();return ((IPEndPoint)p.LocalEndpoint).Port;}
    string basePath="/Applications/Rovunet.app/Contents/MacOS/engines";
    bool native=TransportPlan.UsesHelper(profile.Raw);
    foreach(bool bootstrap in new[]{false,true}){
        int h=Port(),s=Port(),helperPort=native?Port():0;
        Process? helper=null,core=null;
        try{
            if(native){
                string config=TransportPlan.Config(profile,helperPort,"");
                if(bootstrap)config=await MacTunBootstrap.PrepareNativeTransport(config,CancellationToken.None);
                helper=Process.Start(new ProcessStartInfo(bootstrap?candidateHelper:Path.Combine(basePath,"rovunet-transports")){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
                _=helper.StandardError.BaseStream.CopyToAsync(Stream.Null);
                await helper.StandardInput.WriteLineAsync(config);await helper.StandardInput.FlushAsync();
                using var ready=new CancellationTokenSource(TimeSpan.FromSeconds(8));
                string line=await helper.StandardOutput.ReadLineAsync(ready.Token)??"";
                if(!line.Contains("\"ready\"",StringComparison.Ordinal))throw new SafeError("TRANSPORT_START_FAILED");
                _=helper.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            }
            string xray=MacProtocols.Runtime(profile,h,s,helperPort);
            if(bootstrap)xray=await MacTunBootstrap.Prepare(xray,CancellationToken.None);
            core=Process.Start(new ProcessStartInfo(Path.Combine(basePath,"xray")){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"run","-c","stdin:"}})!;
            _=core.StandardOutput.BaseStream.CopyToAsync(Stream.Null);_=core.StandardError.BaseStream.CopyToAsync(Stream.Null);
            await core.StandardInput.WriteAsync(xray);core.StandardInput.Close();
            using var started=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while(true){using var sock=new TcpClient();try{await sock.ConnectAsync(IPAddress.Loopback,h,started.Token);break;}catch(SocketException){await Task.Delay(30,started.Token);}}
            foreach(var (kind,port) in new[]{("http",h),("socks5",s)}){
                var timer=Stopwatch.StartNew();
                try{using var client=new HttpClient(new SocketsHttpHandler{UseProxy=true,Proxy=new WebProxy($"{kind}://127.0.0.1:{port}"),AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(8)};
                    using var response=await client.GetAsync("https://example.com/",HttpCompletionOption.ResponseHeadersRead);
                    var body=await response.Content.ReadAsByteArrayAsync();bool valid=response.StatusCode==HttpStatusCode.OK&&System.Text.Encoding.UTF8.GetString(body).Contains("Example Domain",StringComparison.Ordinal);
                    report.Add(new{stage=bootstrap?"candidate-bootstrap":"installed-baseline",kind,valid,code=(int)response.StatusCode,bytes=body.Length,bodySha256=Convert.ToHexStringLower(SHA256.HashData(body)),elapsedMs=timer.ElapsedMilliseconds});
                }catch(Exception e){report.Add(new{stage=bootstrap?"candidate-bootstrap":"installed-baseline",kind,valid=false,error=e.GetType().Name,elapsedMs=timer.ElapsedMilliseconds});}
            }
        }finally{foreach(var p in new[]{core,helper})if(p!=null){if(!p.HasExited)p.Kill(true);await p.WaitForExitAsync();p.Dispose();}}
    }
    var start=new ProcessStartInfo(packetTest){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"-test.v","-test.timeout=45s","-test.run","^TestOperationalDarwinPacketPath$"}};
    start.Environment["ROVUNET_OPERATIONAL_SINGLE_PROFILE"]="1";start.Environment["ROVUNET_PACKET_CONFIG_DRIVER"]=configDriver;start.Environment["ROVUNET_PACKET_TEST_XRAY"]=Path.Combine(Path.GetDirectoryName(candidateHelper)!,"xray");
    using var packet=Process.Start(start)!;_=packet.StandardError.BaseStream.CopyToAsync(Stream.Null);
    await packet.StandardInput.WriteAsync(JsonSerializer.Serialize(new{link=profile.Raw}));packet.StandardInput.Close();
    string log=await packet.StandardOutput.ReadToEndAsync();await packet.WaitForExitAsync();
    Console.WriteLine(JsonSerializer.Serialize(new{scope="local proxy and isolated packet only; no host TUN, proxy or DNS settings changed",native,local=report,isolatedPacket=new{exit=packet.ExitCode,log}},new JsonSerializerOptions{WriteIndented=true}));
    return packet.ExitCode;
}
if(args is not ["--inventory"]){Console.WriteLine("SKIP: owner-selected WS requires --stdin; saved-store inventory requires explicit --inventory.");return 0;}
try {
    using var vault=new KeychainVault(()=>false);
    var state=new PrivateStore(PrivateStore.Root,vault).Load<AppState>();
    var profiles=state.Profiles.Where(p=>p.Protocol.Contains("WS",StringComparison.OrdinalIgnoreCase)).ToArray();
    Console.WriteLine(JsonSerializer.Serialize(new{readOnly=true,profiles=profiles.Length,paths=profiles.Select(p=>new{usesNative=TransportPlan.UsesHelper(p.Raw),canConnect=p.CanConnect})}));
} catch(SafeError e) { Console.WriteLine(JsonSerializer.Serialize(new{error=e.Code,readOnly=true}));return 2; }
return 0;
