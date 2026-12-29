using System.Diagnostics;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

// One private Xray per bounded group. No system proxy, TUN, direct outbound,
// persistent credential file, or connection to the UI's active session.
internal sealed class SharedProbe18 : IAsyncDisposable
{
    internal const int Limit=16;
    internal const string EngineHash="d5b558191cccb1e92a5772b68b8cab67717b26f634b0f15153215f65ae982a7e";
    readonly Dictionary<string,(int Port,string User,string Password)> listeners = [];
    Process? core;
    ProcessJob? job;
    // The shared core runs exactly the canonical single-profile runtime builder.
    // Native subscription envelopes (rovunet:// slice, including the xray wrapper)
    // unwrap through the same importer, so xray-native routes can share one core
    // instead of starting an isolated Agent per path. Helper engines, DNS tunnels,
    // chains, Free providers, Naive and Slip remain on the isolated-Agent lane.
    internal static bool Supports(Profile p)=>SharedProbePolicy18.Supports(p);
    internal static async Task<SharedProbe18> Start(Profile[] profiles,CancellationToken stop)
    {
        var owned=new SharedProbe18();
        var reservations=new List<TcpListener>();
        try{
            if(profiles.Length is <1 or >Limit || profiles.Select(p=>p.Id).Distinct().Count()!=profiles.Length || !profiles.All(Supports))throw new SafeError("INVALID_MESSAGE");
            var inbound=new JsonArray();var outbound=new JsonArray();var rules=new JsonArray();
            // The first outbound is the default in Xray. Fail closed even if a rule is missed.
            outbound.Add(new JsonObject{["tag"]="deny",["protocol"]="blackhole",["settings"]=new JsonObject()});
            for(int i=0;i<profiles.Length;i++){
                var p=profiles[i];var reservation=new TcpListener(IPAddress.Loopback,0);
                reservation.Start();reservations.Add(reservation);
                int port=((IPEndPoint)reservation.LocalEndpoint).Port;
                string tag="in-"+i,route="out-"+i;
                var user=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                owned.listeners.Add(p.Id,(port,user,password));
                inbound.Add(new JsonObject{["tag"]=tag,["listen"]="127.0.0.1",["port"]=port,["protocol"]="http",
                    ["settings"]=new JsonObject{["accounts"]=new JsonArray(new JsonObject{["user"]=user,["pass"]=password})}});
                // Use the canonical single-profile runtime builder and retain its exact outbound.
                // This enforces the same import/admission/TLS policy as the legacy Agent.
                var single=JsonNode.Parse(CoreLinks.Runtime(p,port,1))!;
                var proxy=single["outbounds"]![0]!.DeepClone();proxy["tag"]=route;
                outbound.Add(proxy);
                rules.Add(new JsonObject{["type"]="field",["inboundTag"]=new JsonArray(JsonValue.Create(tag)),["outboundTag"]=route});
            }
            var json=new JsonObject{["log"]=new JsonObject{["loglevel"]="none"},["inbounds"]=inbound,["outbounds"]=outbound,
                ["routing"]=new JsonObject{["domainStrategy"]="AsIs",["rules"]=rules}}.ToJsonString();
            string exe=Path.Combine(AppContext.BaseDirectory,"engines","xray.exe");
            using(var file=File.OpenRead(exe))
                if(!Convert.ToHexString(await SHA256.HashDataAsync(file,stop)).Equals(EngineHash,StringComparison.OrdinalIgnoreCase))throw new SafeError("ENGINE_HASH_MISMATCH");
            owned.job=new ProcessJob();
            owned.core=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,Arguments="run -c stdin:",RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(exe)!})??throw new SafeError("CORE_START_FAILED");
            try{owned.job.Assign(owned.core);}catch{try{owned.core.Kill(true);}catch{}throw;}
            _=Drain(owned.core.StandardOutput);_=Drain(owned.core.StandardError);
            foreach(var r in reservations)r.Stop();reservations.Clear();
            using var start=CancellationTokenSource.CreateLinkedTokenSource(stop);start.CancelAfter(TimeSpan.FromSeconds(10));
            await owned.core.StandardInput.WriteAsync(json.AsMemory(),start.Token);owned.core.StandardInput.Close();
            await Task.WhenAll(owned.listeners.Values.Select(entry=>owned.WaitListener(entry.Port,start.Token)));
            owned.RequireListenerOwners();
            return owned;
        }catch{await owned.DisposeAsync();throw;}
        finally{foreach(var r in reservations)r.Stop();}
    }
    static async Task Drain(StreamReader reader)
    {try{var b=new char[2048];while(await reader.ReadAsync(b)>0){}}catch{}}
    async Task WaitListener(int port,CancellationToken stop)
    {
        while(true){
            stop.ThrowIfCancellationRequested();if(core==null||core.HasExited)throw new SafeError("CORE_START_FAILED");
            using var c=new TcpClient();
            try{await c.ConnectAsync(IPAddress.Loopback,port,stop);if(core.HasExited)throw new SafeError("CORE_START_FAILED");return;}
            catch(SocketException){await Task.Delay(50,stop);}
        }
    }
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref uint bytes,bool ordered,uint family,int kind,uint reserved);
    // Verify that each reserved loopback port belongs to our pinned child,
    // not another local process that could bind during the reservation handoff.
    void RequireListenerOwners()
    {
        if(core==null||core.HasExited)throw new SafeError("CORE_START_FAILED");
        for(int attempt=0;attempt<3;attempt++){
            uint size=0;
            if(GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0)!=122||size is <4 or >4194304)break;
            IntPtr memory=Marshal.AllocHGlobal((int)size);
            try{
                uint status=GetExtendedTcpTable(memory,ref size,false,2,3,0);
                if(status==122)continue;
                if(status!=0)break;
                int count=Marshal.ReadInt32(memory);
                if(count<0||4L+count*24L>size)break;
                var ports=listeners.Values.Select(x=>x.Port).ToHashSet();
                for(int i=0;i<count;i++){
                    var row=memory+4+i*24;
                    uint address=(uint)Marshal.ReadInt32(row,4),rawPort=(uint)Marshal.ReadInt32(row,8);
                    int port=BinaryPrimitives.ReverseEndianness((ushort)rawPort);
                    if(address==0x0100007f&&ports.Contains(port)){
                        if(Marshal.ReadInt32(row,20)!=core.Id)throw new SafeError("LOCAL_PROXY_PORT_BUSY");
                        ports.Remove(port);
                    }
                }
                if(ports.Count==0)return;
                break;
            }finally{Marshal.FreeHGlobal(memory);}
        }
        throw new SafeError("CORE_START_FAILED");
    }
    internal async Task<AgentReply> Probe(Profile p,string url,bool fallbacks,CancellationToken stop)
    {
        var entry=listeners[p.Id];var targets=HttpsProbePolicy.Targets(url,fallbacks);
        using var round=CancellationTokenSource.CreateLinkedTokenSource(stop);
        int budget=(int)RouteSelection28.TestBudget(p).TotalMilliseconds;
        round.CancelAfter(budget);
        var clock=Stopwatch.StartNew();AgentReply reply=new();
        for(int i=0;i<targets.Length;i++){
            stop.ThrowIfCancellationRequested();
            int remaining=budget-(int)clock.ElapsedMilliseconds;
            if(remaining<=0||round.IsCancellationRequested)return new(){Error="PROBE_TIMEOUT",ProbeStage="round-timeout",ProbeRoundElapsedMs=clock.ElapsedMilliseconds};
            int per=Math.Min(i==0?15000:8000,targets.Length==1?remaining:HttpsProbePolicy.AttemptBudget(remaining,targets.Length-i));
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(round.Token);deadline.CancelAfter(per);
            var timer=Stopwatch.StartNew();
            try{
                if(core==null||core.HasExited)throw new SafeError("CORE_START_FAILED");
                var proxy=new WebProxy("http://127.0.0.1:"+entry.Port){BypassProxyOnLocal=false,Credentials=new NetworkCredential(entry.User,entry.Password)};
                using var handler=new SocketsHttpHandler{Proxy=proxy,UseProxy=true,AllowAutoRedirect=false,ConnectTimeout=TimeSpan.FromMilliseconds(per)};
                using var client=new HttpClient(handler);
                using var request=new HttpRequestMessage(HttpMethod.Get,targets[i]);
                using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,deadline.Token);
                bool ok=core!=null&&!core.HasExited && (int)response.StatusCode is >=200 and <300 && !deadline.IsCancellationRequested;
                reply=new(){State="connected",Verified=ok,ProbeStage="https",ProbeHttpStatus=(int)response.StatusCode,Error=ok?"":"HTTPS_STATUS_FAILED",ElapsedMs=timer.ElapsedMilliseconds};
            }catch(SafeError e){reply=new(){Error=e.Code,ProbeStage="https"};}
            catch(Exception e){
                string error=e is OperationCanceledException?stop.IsCancellationRequested?"CANCELLED":"PROBE_TIMEOUT":e is HttpRequestException http?http.HttpRequestError switch {HttpRequestError.SecureConnectionError=>"PROBE_TLS_FAILED",HttpRequestError.ProxyTunnelError=>"PROBE_PROXY_FAILED",HttpRequestError.NameResolutionError=>"PROBE_DNS_FAILED",_=>"HTTPS_TEST_FAILED"}:"HTTPS_TEST_FAILED";
                reply=new(){Error=error,ProbeStage="https"};
            }
            reply.ProbeRoundElapsedMs=clock.ElapsedMilliseconds;reply.ProbeTargetsTried=i+1;reply.ProbeAttemptBudgetMs=per;
            if(stop.IsCancellationRequested||round.IsCancellationRequested){reply.Verified=false;reply.Error=stop.IsCancellationRequested?"CANCELLED":"PROBE_TIMEOUT";return reply;}
            if(reply.Verified){reply.ProbeFallbackUsed=i>0;return reply;}
        }
        return reply;
    }
    public ValueTask DisposeAsync() => new(Task.Run(StopOwnedCore));
    // Job disposal and process-tree enumeration may block on a busy machine.
    async Task StopOwnedCore()
    {
        job?.Dispose();job=null;
        if(core!=null){
            try{if(!core.HasExited){try{core.Kill(true);}catch{}using var wait=new CancellationTokenSource(TimeSpan.FromSeconds(3));await core.WaitForExitAsync(wait.Token);}}
            finally{core.Dispose();core=null;}
        }
        listeners.Clear();
    }
}
