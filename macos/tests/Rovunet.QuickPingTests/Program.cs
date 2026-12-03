using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;
if(args is ["--inventory"]){
    var review=ImportReview.Read(await Console.In.ReadToEndAsync(),reviewTlsRequests:true);
    var rows=review.Profiles.Select(p=>new{protocol=p.Protocol,kind=QuickPing.Target(p) is {} target?target.Tcp?"tcp":"icmp":"unavailable"}).ToArray();
    Console.WriteLine(JsonSerializer.Serialize(new{profiles=rows.Length,targets=rows.Count(r=>r.kind!="unavailable"),kinds=rows.GroupBy(r=>r.kind).ToDictionary(g=>g.Key,g=>g.Count()),rows,rawSaved=false,connectionsStarted=false}));return 0;
}
int checks=0;void Check(bool pass,string name){if(!pass)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
foreach(var kind in new[]{"valid","wrong-id","reject"}){
 var proxy=new TcpListener(IPAddress.Loopback,0);proxy.Start();int localPort=((IPEndPoint)proxy.LocalEndpoint).Port;string request="";
 var server=Task.Run(async()=>{using var peer=await proxy.AcceptTcpClientAsync();var io=peer.GetStream();var bytes=new List<byte>();var one=new byte[1];while(bytes.Count<8192){await io.ReadExactlyAsync(one);bytes.Add(one[0]);if(bytes.Count>=4&&bytes[^4]==13&&bytes[^3]==10&&bytes[^2]==13&&bytes[^1]==10)break;}request=System.Text.Encoding.ASCII.GetString(bytes.ToArray());await io.WriteAsync(System.Text.Encoding.ASCII.GetBytes(kind=="reject"?"HTTP/1.1 403 Forbidden\r\n\r\n":"HTTP/1.1 200 OK\r\n\r\n"));if(kind=="reject")return;var head=new byte[2];await io.ReadExactlyAsync(head);var query=new byte[head[0]*256+head[1]];await io.ReadExactlyAsync(query);query[2]|=128;if(kind=="wrong-id")query[0]++;await io.WriteAsync(head);await io.WriteAsync(query);});
 using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(2));bool pass=await ProxyProtocolReply.Verify(localPort,deadline.Token);await server;proxy.Stop();
 Check(pass==(kind=="valid"),"generic-UDP-core-reply-"+kind);Check(request.StartsWith("CONNECT 1.1.1.1:53 HTTP/1.1")&&!request.Contains("GET "),"generic-UDP-proof-only-uses-local-CONNECT-and-small-reply-"+kind);
}
var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;
Profile TcpProfile()=>MacProtocols.Single($"vless://00000000-0000-4000-8000-000000000001@127.0.0.1:{port}?type=ws&security=tls&path=%2Fmust-not-be-requested#Fixture");
try {
 var p=TcpProfile();var peer=listener.AcceptTcpClientAsync();var watch=Stopwatch.StartNew();var result=await QuickPing.Run(p,CancellationToken.None);
 Check(result is {Stage:"tcp",Verified:false,Passes:1,Attempts:1}&&watch.Elapsed<TimeSpan.FromSeconds(4),"quick-TCP-reply-without-HTTPS-proof");
 using var remote=await peer.WaitAsync(TimeSpan.FromSeconds(2));var bytes=new byte[256];int count=await remote.GetStream().ReadAsync(bytes).AsTask().WaitAsync(TimeSpan.FromSeconds(2));
 Check(count==0,"no-TLS-ClientHello-HTTP-request-or-credentials-sent");
 using var cancellation=new CancellationTokenSource();cancellation.Cancel();try{await QuickPing.Run(p,cancellation.Token);Check(false,"cancel");}catch(OperationCanceledException){Check(true,"owner-cancellation-propagates-without-network-probe");}
 var hy2=MacProtocols.Single($"hy2://fixture@127.0.0.1:{port}?sni=server.example.invalid#UDP");
 Check(UdpHandshake.Settings(hy2)["type"]!.ToString()=="hysteria2","HY2-handshake-plan-preserves-protocol");
 Check(QuickPing.Target(hy2) is {Tcp:false,Host:"127.0.0.1"},"HY2-target-is-UDP-never-fake-TCP-port-test");
 string key32=Convert.ToBase64String(Enumerable.Repeat((byte)7,32).ToArray());
 var awg=MacProtocols.Single("[Interface]\nPrivateKey="+key32+"\nAddress=10.0.0.2/32\nJc=3\nJmin=10\nJmax=50\nH1=123\n[Peer]\nPublicKey="+key32+"\nEndpoint=127.0.0.1:51820\nAllowedIPs=0.0.0.0/0, ::/0");
 Check(UdpHandshake.Settings(awg)["amnezia-wg-option"] is not null,"AWG-handshake-preserves-obfuscation-parameters");
 var wg=MacProtocols.Single("[Interface]\nPrivateKey="+key32+"\nAddress=10.0.0.2/32,fd00::2/128\nDNS=1.1.1.1\n[Peer]\nPublicKey="+key32+"\nPresharedKey="+key32+"\nEndpoint=127.0.0.1:51820\nAllowedIPs=0.0.0.0/0,::/0\nPersistentKeepalive=25");
 var beforeRaw=wg.Raw;var plan=UdpHandshake.Settings(wg);
 Check(plan["private-key"]!.ToString()==key32&&plan["public-key"]!.ToString()==key32&&plan["pre-shared-key"]!.ToString()==key32,"WG-key-material-is-preserved-without-reencoding-or-dropping-PSK");
 Check(plan["ip"]!.ToString()=="10.0.0.2/32"&&plan["ipv6"]!.ToString()=="fd00::2/128"&&plan["persistent-keepalive"]!.GetValue<int>()==25&&plan["allowed-ips"]!.AsArray().Count==2,"WG-addresses-routes-and-keepalive-survive-handshake-plan");
 Check(wg.Raw==beforeRaw&&plan["remote-dns-resolve"]!.GetValue<bool>(),"handshake-plan-keeps-source-and-configured-DNS-policy");
 var obfs=MacProtocols.Single("hy2://fixture@127.0.0.1:8443?sni=server.example.invalid&obfs=salamander&obfs-password=fixture-mask#Fixture");
 var hyplan=UdpHandshake.Settings(obfs);
 Check(hyplan["obfs"]!.ToString()=="salamander"&&hyplan["obfs-password"]!.ToString()=="fixture-mask"&&hyplan["skip-cert-verify"]!.GetValue<bool>()==false,"HY2-obfuscation-and-TLS-verification-remain-enabled");

 Check(QuickPing.Target(awg) is {Tcp:false,Host:"127.0.0.1"},"AmneziaWG-adapter-is-UDP-even-with-helper-settings-shape");
 var pending=listener.AcceptTcpClientAsync();watch.Restart();var echo=await QuickPing.Run(hy2,CancellationToken.None);
 Check(!echo.Verified&&QuickPing.IsQuickStage(echo.Stage)&&echo.Stage!="icmp"&&watch.Elapsed<TimeSpan.FromSeconds(4),"UDP-never-substitutes-host-ICMP-for-a-protocol-handshake");
 Check(!pending.IsCompleted,"UDP-profile-does-not-open-a-TCP-probe");
 Console.WriteLine(JsonSerializer.Serialize(new{udpStage=echo.Stage,protocolConfirmed=echo.Passes>0,requiresElevation=false}));
 listener.Stop();
 var unavailable=await QuickPing.Run(new Profile{Raw="not-a-profile",Protocol="Unknown"},CancellationToken.None);
 Check(unavailable.Stage=="ping-unavailable"&&unavailable.Attempts==0&&!unavailable.Verified,"unsupported-endpoint-is-unavailable-not-a-failed-config");
 var closed=await QuickPing.Run(p,CancellationToken.None);Check(closed.Passes==0&&closed.Attempts==1&&closed.Stage=="tcp"&&!closed.Verified,"refused-port-is-no-ping-reply-not-TLS-failure");
 var keep=new Measurement(true,900,DateTimeOffset.UtcNow,"https",1,1);var state=new AppState{Profiles=[p],Measurements=new(){{p.Id,keep}},QuickMeasurements=new(){{p.Id,result}},LastTestKinds=new(){{AutomaticPathPolicy.Collection(p),"ping"}}};
 var copy=state.Copy();Check(copy.Measurements[p.Id]==keep&&!copy.QuickMeasurements[p.Id].Verified&&copy.LastTestKinds[AutomaticPathPolicy.Collection(p)]=="ping","independent-proof-and-quick-results-survive-state-copy");
 var dir=Directory.CreateTempSubdirectory();try{var store=new PrivateStore(dir.FullName,new Vault());store.Load<AppState>();store.Save(state);var restored=new PrivateStore(dir.FullName,new Vault()).Load<AppState>();Check(restored.Measurements[p.Id].Verified&&!restored.QuickMeasurements[p.Id].Verified,"encrypted-restart-does-not-promote-ping-to-data-proof");}finally{dir.Delete(true);}
 Console.WriteLine($"Quick ping: {checks} checks passed");return 0;
}finally{listener.Stop();}
sealed class Vault:ISecretVault{public byte[] GetOrCreateKey()=>new byte[32];}
