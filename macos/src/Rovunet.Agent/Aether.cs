using System.Diagnostics;
using System.Net;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Agent;

internal static class Aether
{
    internal static ProcessStartInfo Command(string dir,string country,bool h3)
    {
        var info=new ProcessStartInfo(EnginePaths.Require("aether")){
            WorkingDirectory=dir,UseShellExecute=false,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,
            ArgumentList={"--masque",h3?"--h3":"--h2","--turbo","-4","--tls-verify",
                "--bind","127.0.0.1:0","--log-level","info",
                "--config",Path.Combine(dir,"aether.toml"),"--masque-config",Path.Combine(dir,"masque.toml")}
        };
        if(!WarpEvidence.ValidChoice(country))throw new SafeError("INVALID_MESSAGE");
        if(country.Length>0){
            info.ArgumentList.Add("--exit-loc");
            info.ArgumentList.Add(country);
        }
        info.Environment.Clear();
        info.Environment["PATH"]="/usr/bin:/bin";
        info.Environment["AETHER_TLS_VERIFY"]="1";
        info.Environment["HOME"]=dir;
        return info;
    }

    internal static Process Start(string dir,string country,bool h3) =>
        EngineProcess.Start(Command(dir,country,h3),isolated:true)??throw new SafeError("CORE_START_FAILED");

    internal static async Task<int> WithRetry(Func<bool,Task<int>> attempt,CancellationToken ct)
    {
        try{return await attempt(false);}
        catch(SafeError e) when(e.Code=="MAC_WARP_TLS_FAILED"){
            ct.ThrowIfCancellationRequested();
            // The alternate transport has the same gateway pins and HTTPS checks.
            try{return await attempt(true);}
            catch(SafeError fallback) when(fallback.Code=="PROBE_FAILED"){
                ct.ThrowIfCancellationRequested();
                throw new SafeError("MAC_WARP_TLS_FAILED");
            }
        }
    }

    internal static async Task<int> Listen(Process child,TimeSpan remaining,CancellationToken ct)
    {
        var port=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task Read(StreamReader reader){
            try{
                while(await reader.ReadLineAsync() is {} line){
                    if(port.Task.IsCompleted)continue;
                    if(line.Contains("tls pin:",StringComparison.Ordinal)&&line.Contains("none of the keys",StringComparison.Ordinal))
                        port.TrySetException(new SafeError("MAC_WARP_TLS_FAILED"));
                    var n=WarpEvidence.Listener(line);
                    if(n!=0)port.TrySetResult(n);
                }
            }catch(IOException){}catch(ObjectDisposedException){}
        }
        var drained=Task.WhenAll(Read(child.StandardOutput),Read(child.StandardError));
        Task ready;
        try{ready=await Task.WhenAny(port.Task,drained).WaitAsync(remaining,ct);}
        catch(TimeoutException){throw new SafeError("PROBE_FAILED");}
        if(port.Task.IsFaulted)return await port.Task;
        if(ready!=port.Task||child.HasExited)throw new SafeError("CORE_START_FAILED");
        return await port.Task;
    }

    internal static async Task Verify(int localPort,string country,CancellationToken ct)
    {
        // Require an authenticated Cloudflare trace through the final proxy.
        using var client=new HttpClient(new SocketsHttpHandler{
            UseProxy=true,Proxy=new WebProxy($"http://127.0.0.1:{localPort}"),
            AllowAutoRedirect=false
        }){Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=16384};
        using var response=await client.GetAsync("https://www.cloudflare.com/cdn-cgi/trace",ct);
        if(!WarpEvidence.IsWarp(response.StatusCode,await response.Content.ReadAsStringAsync(ct),country))
            throw new SafeError("PROBE_FAILED");
    }
}
