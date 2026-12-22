using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Rovunet.Platform;
using Rovunet.Core;
int checks=0;void Check(bool valid,string name){checks++;if(!valid)throw new Exception(name);Console.WriteLine("PASS "+name);}
var server=new TcpListener(IPAddress.Loopback,0);server.Start();
int webPort=((IPEndPoint)server.LocalEndpoint).Port;
var fields=Enumerable.Repeat("",88).ToArray();fields[1]="vless";fields[3]=fields[66]="bootstrap.fixture.invalid";fields[62]="00000000-0000-4000-8000-000000000001";fields[63]="none";fields[64]="ws";fields[65]="/same-path";fields[67]=webPort.ToString();fields[73]="1";fields[78]="original-sni.fixture.invalid";
int Port(){using var reserve=new TcpListener(IPAddress.Loopback,0);reserve.Start();return ((IPEndPoint)reserve.LocalEndpoint).Port;}
string Config(int port)=>JsonSerializer.Serialize(new{fields,port,hostKey="",upstreamPort=0,tlsCa=""});
string? hostHeader=null,path=null;
using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(18));
async Task Serve(){
 using var socket=await server.AcceptTcpClientAsync(timeout.Token);var stream=socket.GetStream();var h=new List<byte>();var one=new byte[1];
 while(h.Count<8192){if(await stream.ReadAsync(one,timeout.Token)==0)throw new Exception("missing WS request");h.Add(one[0]);if(h.Count>=4&&h.TakeLast(4).SequenceEqual(new byte[]{13,10,13,10}))break;}
 var header=Encoding.ASCII.GetString(h.ToArray());hostHeader=header.Split("\r\n").Single(x=>x.StartsWith("Host:",StringComparison.OrdinalIgnoreCase))[5..].Trim();path=header.Split(' ')[1];
 string key=header.Split("\r\n").Single(x=>x.StartsWith("Sec-WebSocket-Key:",StringComparison.OrdinalIgnoreCase)).Split(':',2)[1].Trim();
 string accept=Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
 await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+accept+"\r\n\r\n"),timeout.Token);
 using var ws=WebSocket.CreateFromStream(stream,true,null,Timeout.InfiniteTimeSpan);
 var buffer=new byte[8192];var msg=await ws.ReceiveAsync(buffer,timeout.Token);
 Check(msg.Count>=23&&buffer[0]==0,"native VLESS header received");
 await ws.SendAsync(new byte[]{0,0},WebSocketMessageType.Binary,true,timeout.Token);
 await ws.ReceiveAsync(buffer,timeout.Token);
 await ws.SendAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 7\r\nConnection: close\r\n\r\nws-body"),WebSocketMessageType.Binary,true,timeout.Token);
}
async Task<bool> Request(string generated){
 var json=JsonNode.Parse(generated)!;int port=json["port"]!.GetValue<int>();var start=new ProcessStartInfo(args[0]){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
 using var child=Process.Start(start)!;_=child.StandardError.BaseStream.CopyToAsync(Stream.Null);
 try{
  await child.StandardInput.WriteLineAsync(generated);await child.StandardInput.FlushAsync();string ready=await child.StandardOutput.ReadLineAsync(timeout.Token)??"";
  Check(ready.Contains("\"ready\""),"native helper ready");
  using var client=new HttpClient(new SocketsHttpHandler{Proxy=new WebProxy("socks5://127.0.0.1:"+port),UseProxy=true}){Timeout=TimeSpan.FromSeconds(4)};
  try{return await client.GetStringAsync("http://target.fixture.invalid/")=="ws-body";}catch(HttpRequestException){return false;}catch(TaskCanceledException){return false;}
 }finally{child.StandardInput.Close();if(!child.WaitForExit(2000)){child.Kill();await child.WaitForExitAsync();}}
}
Check(!await Request(Config(Port())),"before-fix-unresolvable-outer-host-fails");
int selectedPort=Port();string generated=Config(selectedPort);var task=Serve();
string prepared=await MacTunBootstrap.PrepareNativeTransport(generated,timeout.Token,(_,_)=>Task.FromResult<IPAddress[]>([IPAddress.IPv6Loopback,IPAddress.Parse("127.0.0.2"),IPAddress.Loopback]));
Check(await Request(prepared),"after-fix-native-ws-transfers-full-response");
await task;
Check(hostHeader==fields[3]&&path==fields[65],"WS Host and path preserved");
var after=JsonNode.Parse(prepared)!["fields"]!.AsArray().Select(x=>x!.ToString()).ToArray();
Check(after.SequenceEqual(fields),"all 88 credentials and options unchanged");
Check(JsonNode.Parse(prepared)!["endpointIPs"]!.AsArray().Count==3,"all resolved IP candidates and both families retained");
fields[63]="tls";generated=Config(Port());prepared=await MacTunBootstrap.PrepareNativeTransport(generated,timeout.Token,(_,_)=>Task.FromResult<IPAddress[]>([IPAddress.Loopback]));
Check(JsonNode.Parse(prepared)!["fields"]![63]!.ToString()=="tls"&&JsonNode.Parse(prepared)!["fields"]![78]!.ToString()==fields[78],"TLS stays enabled with original SNI");
Check(JsonNode.Parse(generated)!["fields"]![66]!.ToString()==fields[66],"input-profile-unchanged");
try{await MacTunBootstrap.PrepareNativeTransport(generated,timeout.Token,(_,_)=>Task.FromResult(Array.Empty<IPAddress>()));Check(false,"empty resolver");}catch(SafeError e){Check(e.Code=="MAC_TUN_BOOTSTRAP_FAILED","empty resolver result fails closed");}
server.Stop();Console.WriteLine($"WS bootstrap: {checks} checks passed");
