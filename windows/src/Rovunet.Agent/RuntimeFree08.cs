using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Agent;

public sealed partial class Runtime
{
    FileStream? freeStateLease08;
    async Task<int> StartFree08(Profile profile,CancellationToken ct,bool requireTunPeers)
    {
        string kind=FreeRoutes08.Kind(profile.Raw),region=FreeRoutes08.Region(profile.Raw);
        var root=Path.Combine(AppContext.BaseDirectory,"engines","aether");
        var exe=Path.Combine(root,"aether.exe");
        var psiphon=Path.Combine(root,"pt","psiphon-tunnel-core.exe");
        static void Verify(string path,string pin){
            if(pin.Length!=64||!File.Exists(path))throw new SafeError("ENGINE_NOT_READY");
            using var file=File.OpenRead(path);
            if(!Convert.ToHexString(SHA256.HashData(file)).Equals(pin,StringComparison.OrdinalIgnoreCase))throw new SafeError("ENGINE_HASH_MISMATCH");
        }
        Verify(exe,FreeEnginePins08.Aether);
        if(kind!="free-warp")Verify(psiphon,FreeEnginePins08.Psiphon);
        string state=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rovunet","FreeProviders",kind,region.Length==0?"auto":region);
        Directory.CreateDirectory(state);
        try{freeStateLease08=new FileStream(Path.Combine(state,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){throw new SafeError("ALREADY_CONNECTED");}
        var warp=new TcpListener(IPAddress.Loopback,0);var exit=new TcpListener(IPAddress.Loopback,0);
        int warpPort,exitPort;
        try{warp.Start();exit.Start();warpPort=((IPEndPoint)warp.LocalEndpoint).Port;exitPort=((IPEndPoint)exit.LocalEndpoint).Port;}
        finally{warp.Stop();exit.Stop();}
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=state,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        // Ignore inherited upstream routing/config switches. Only the selected profile controls these.
        foreach(string key in info.Environment.Keys.Where(k=>k.StartsWith("AETHER_",StringComparison.OrdinalIgnoreCase)||k.EndsWith("_PROXY",StringComparison.OrdinalIgnoreCase)).ToArray())info.Environment.Remove(key);
        if(FreeRoutes08.TunPsiphonConfig(profile.Raw,requireTunPeers) is {} config)ephemeral=new EphemeralConfig(config);
        foreach(var arg in FreeRoutes08.Arguments(profile.Raw,warpPort,exitPort,state,psiphon,ephemeral?.Path))info.ArgumentList.Add(arg);
        transport=Process.Start(info)??throw new SafeError("CORE_START_FAILED");
        try{job!.Assign(transport);}catch{try{transport.Kill(true);}catch{}throw;}
        transport.StandardInput.Close();
        _=Drain(transport.StandardOutput);_=Drain(transport.StandardError);
        transport.EnableRaisingEvents=true;transport.Exited+=OnCoreExit;
        int port=kind=="free-warp"?warpPort:exitPort;
        bool warpHealth=FreeRoutes08.UsesWarp(kind);
        IReadOnlyList<string> targets=warpHealth?FreeRoutes08.WarpHealthTargets:["https://www.cloudflare.com/cdn-cgi/trace"];
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(110));
        try{
        await WaitListener(port,transport,deadline.Token);
        // A TCP listener alone is insufficient. Verify HTTPS through this SOCKS listener
        // before installing the application's system proxy lease. No direct fallback.
        using var handler=new SocketsHttpHandler{UseProxy=true,Proxy=new WebProxy("socks5://127.0.0.1:"+port),AllowAutoRedirect=false,ConnectTimeout=TimeSpan.FromSeconds(8)};
        using var web=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(12)};
        for(int attempt=0;;attempt++){
            deadline.Token.ThrowIfCancellationRequested();
            if(transport.HasExited)throw new SafeError("CORE_START_FAILED");
            try{
                using var response=await web.GetAsync(targets[attempt%targets.Count],HttpCompletionOption.ResponseHeadersRead,deadline.Token);
                if(warpHealth?response.StatusCode==HttpStatusCode.NoContent:response.IsSuccessStatusCode)return port;
            }
            catch(HttpRequestException){}
            catch(OperationCanceledException)when(!deadline.IsCancellationRequested){}
            await Task.Delay(750,deadline.Token);
        }
        }catch(OperationCanceledException)when(!ct.IsCancellationRequested&&deadline.IsCancellationRequested){
            throw new SafeError("FREE_ROUTE_TIMEOUT");
        }
    }
}
