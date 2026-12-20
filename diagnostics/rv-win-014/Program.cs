using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Desktop;
using Rovunet.Platform;

var checks=new Dictionary<string,bool>();var samples=new List<object>();string stage="setup",error="";
var report=args[0];
void Save(bool passed)=>File.WriteAllText(report,JsonSerializer.Serialize(new{passed,checks,samples,stage,error,scope="exact installed Preview.18 binary; original Preview.17 Agent-per-profile execution versus its real shared Xray engine; credential-controlled localhost SOCKS5 and trusted TLS 204 fixture"},new JsonSerializerOptions{WriteIndented=true}));
using var lifetime=new CancellationTokenSource();
using var tlsListener=new TcpListener(IPAddress.Loopback,0);tlsListener.Start(128);int tlsPort=((IPEndPoint)tlsListener.LocalEndpoint).Port;
using var sockListener=new TcpListener(IPAddress.Loopback,0);sockListener.Start(128);int sockPort=((IPEndPoint)sockListener.LocalEndpoint).Port;
using var cert=X509CertificateLoader.LoadPkcs12FromFile(Environment.GetEnvironmentVariable("ROVUNET_TEST_PFX")??throw new InvalidOperationException(),"fixture-only",X509KeyStorageFlags.UserKeySet);
string url="https://localhost:"+tlsPort+"/";
async Task Tls(TcpClient c){using(c)using(var s=new SslStream(c.GetStream())){try{
 await s.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=cert,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},lifetime.Token);
 var b=new byte[8192];int n=0;while(n<b.Length){int a=await s.ReadAsync(b.AsMemory(n,1),lifetime.Token);if(a==0)return;n+=a;if(n>=4&&b[n-4]==13&&b[n-3]==10&&b[n-2]==13&&b[n-1]==10)break;}
 await Task.Delay(150,lifetime.Token);await s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n"),lifetime.Token);
}catch{}}}
async Task<byte[]> Read(Stream s,int n){var b=new byte[n];await s.ReadExactlyAsync(b,lifetime.Token);return b;}
async Task Write(Stream s,params byte[] b)=>await s.WriteAsync(b,lifetime.Token);
async Task Socks(TcpClient c){using(c) {try{
  var s=c.GetStream();var head=await Read(s,2);if(head[0]!=5)return;var methods=await Read(s,head[1]);if(!methods.Contains((byte)2)){await Write(s,5,255);return;}await Write(s,5,2);
  var auth=await Read(s,2);if(auth[0]!=1)return;string u=Encoding.ASCII.GetString(await Read(s,auth[1]));int plen=(await Read(s,1))[0];string pw=Encoding.ASCII.GetString(await Read(s,plen));bool good=u=="fixture"&&pw=="good";await Write(s,1,(byte)(good?0:1));if(!good)return;
  var request=await Read(s,4);if(request[0]!=5||request[1]!=1)return;int n=request[3] switch{1=>4,4=>16,3=>(await Read(s,1))[0],_=>0};if(n==0)return;_=await Read(s,n);var port=await Read(s,2);if((port[0]<<8|port[1])!=tlsPort){await Write(s,5,2,0,1,0,0,0,0,0,0);return;}
  // This is a closed local fixture: the requested destination cannot reach anything except our TLS socket.
  using var upstream=new TcpClient();await upstream.ConnectAsync(IPAddress.Loopback,tlsPort,lifetime.Token);await Write(s,5,0,0,1,127,0,0,1,0,0);var other=upstream.GetStream();
  await Task.WhenAny(s.CopyToAsync(other,lifetime.Token),other.CopyToAsync(s,lifetime.Token));
}catch{}}}
async Task Accept(TcpListener listener,Func<TcpClient,Task> serve){try{while(!lifetime.IsCancellationRequested){var c=await listener.AcceptTcpClientAsync(lifetime.Token);_=serve(c);}}catch(OperationCanceledException){}catch(SocketException)when(lifetime.IsCancellationRequested){}}
var a=Task.Run(()=>Accept(tlsListener,Tls));var b=Task.Run(()=>Accept(sockListener,Socks));
var before=new WinInetProxy().Read();
try{
 stage="direct TLS fixture";using(var http=new HttpClient(new SocketsHttpHandler{UseProxy=false,AllowAutoRedirect=false})){http.Timeout=TimeSpan.FromSeconds(10);using var response=await http.GetAsync(url);checks["trusted_fixture_204"]=(int)response.StatusCode==204;}
 if(!checks["trusted_fixture_204"])throw new Exception("TLS fixture unavailable");
 var type=typeof(MainWindow).Assembly.GetType("Rovunet.Desktop.SharedProbe18",true)!;
 var start=type.GetMethod("Start",BindingFlags.NonPublic|BindingFlags.Static)!;
 var probe=type.GetMethod("Probe",BindingFlags.NonPublic|BindingFlags.Instance)!;
 List<Profile> Profiles(int count)=>Enumerable.Range(0,count).Select(i=>Importer.Single($"socks5://fixture:{(i%4==3?"bad":"good")}@127.0.0.1:{sockPort}#Fixture-{i}")).ToList();
 async Task<AgentReply> Legacy(Profile p,CancellationToken stop){
  using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop);deadline.CancelAfter(RouteSelection28.TestBudget(p));
  await using var agent=new AgentClient(probeOnly:true);using var abort=deadline.Token.Register(agent.Abort);
  var watch=Stopwatch.StartNew();
  try{await agent.Start(deadline.Token);var ready=await agent.Send(new(){Action="connect",Profile=p,SystemProxy=false});if(ready.State!="connected")return ready;return await agent.Send(new(){Action="probe",ProbeUrl=url,ProbeFallbacks=false,ProbeTimeoutMs=Math.Max(1000,18000-(int)watch.ElapsedMilliseconds)});}
  catch(SafeError e){return new(){Error=e.Code};}catch(OperationCanceledException){return new(){Error="TEST_TIMEOUT"};}
 }
 async Task<(int Ok,int Exact,double Ms,int CoreCount,string[] Errors)> Test(List<Profile> profiles,bool old){
  using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(5));var result=new Dictionary<string,AgentReply>();var clock=Stopwatch.StartNew();int cores=0;
  foreach(var group in profiles.Chunk(old?3:16)){
    if(old){var replies=await Task.WhenAll(group.Select(p=>Legacy(p,stop.Token)));for(int i=0;i<group.Length;i++)result[group[i].Id]=replies[i];}
    else{
      var startup=(Task)start.Invoke(null,new object[]{group,stop.Token})!;await startup;
      var obj=startup.GetType().GetProperty("Result")!.GetValue(startup)!;await using var core=(IAsyncDisposable)obj;cores++;
      var replies=await Task.WhenAll(group.Select(p=>(Task<AgentReply>)probe.Invoke(obj,new object[]{p,url,false,stop.Token})!));
      for(int i=0;i<group.Length;i++)result[group[i].Id]=replies[i];
    }
  }
  int exact=profiles.Where((p,i)=>result.TryGetValue(p.Id,out var r)&&r.Verified==(i%4!=3)).Count();return(result.Values.Count(r=>r.Verified),exact,clock.Elapsed.TotalMilliseconds,cores,result.Values.Where(r=>!r.Verified).Select(r=>r.Error).Distinct().ToArray());
 }
 var same=Profiles(16);
 stage="shared 16";var fast=await Test(same,false);samples.Add(new{name="preview18_shared16",fast.Ok,fast.Exact,fast.Ms,fast.CoreCount,fast.Errors,expected=12,count=16});checks["shared16_exact"]=fast.Exact==16&&fast.Ok==12&&fast.CoreCount==1;Save(false);
 stage="legacy 16";var legacy=await Test(same,true);samples.Add(new{name="preview17_legacy16",legacy.Ok,legacy.Exact,legacy.Ms,legacy.CoreCount,legacy.Errors,expected=12,count=16});checks["legacy16_exact"]=legacy.Exact==16&&legacy.Ok==12;checks["shared_faster"]=fast.Ms<legacy.Ms;Save(false);
 stage="shared 80";var big=await Test(Profiles(80),false);samples.Add(new{name="preview18_shared80",big.Ok,big.Exact,big.Ms,big.CoreCount,big.Errors,expected=60,count=80});checks["shared80_exact"]=big.Exact==80&&big.Ok==60&&big.CoreCount==5;
 checks["proxy_unchanged"]=before==new WinInetProxy().Read();stage="complete";
}catch(Exception e){error=e is TargetInvocationException t&&t.InnerException!=null?t.InnerException.GetType().Name:e.GetType().Name;checks["exception"]=false;}
finally{lifetime.Cancel();tlsListener.Stop();sockListener.Stop();try{await Task.WhenAll(a,b);}catch{}}
bool passed=stage=="complete"&&checks.Count>=6&&checks.Values.All(x=>x);Save(passed);Console.WriteLine(File.ReadAllText(report));return passed?0:1;
