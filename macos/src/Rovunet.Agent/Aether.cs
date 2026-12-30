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
            return await attempt(true);
        }
    }

    // Read only the transport selected by the verified executable. Probe
    // candidates and the local SOCKS listener are not gateway addresses.
    internal static IPAddress? Gateway(string line)
    {
        if(line.Length>512)return null;
        var m=System.Text.RegularExpressions.Regex.Match(line,
            @"^\[[^\]]+ INFO +aether::modes::masque\] \[\+\] \[masque\] MASQUE transport: HTTP/(?:2(?: \(TCP\))?|3(?: \(QUIC\))?) to ((?:[0-9]{1,3}\.){3}[0-9]{1,3}):([0-9]{1,5})(?: |$)");
        if(!m.Success||!ushort.TryParse(m.Groups[2].Value,out var port)||port==0||
            !IPAddress.TryParse(m.Groups[1].Value,out var address)||address.ToString()!=m.Groups[1].Value)return null;
        var b=address.GetAddressBytes();
        if(b[0] is 0 or 10 or 127 or >=224 || b[0]==169&&b[1]==254 || b[0]==192&&b[1]==168 ||
            b[0]==172&&b[1] is >=16 and <=31 || b[0]==100&&b[1] is >=64 and <=127)return null;
        return address;
    }

    internal static async Task<int> Listen(Process child,TimeSpan remaining,CancellationToken ct,Action<IPAddress> onGateway,bool finalTransport)
    {
        var port=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        int rejected=0,locationRejected=0;
        string Failure(string fallback)=>Volatile.Read(ref locationRejected)!=0?"MAC_WARP_LOCATION":
            Volatile.Read(ref rejected)!=0?"MAC_WARP_TLS_FAILED":fallback;
        async Task Read(StreamReader reader){
            try{
                while(await reader.ReadLineAsync() is {} line){
                    if(port.Task.IsCompleted)continue;
                    if(line.Length<=512 && System.Text.RegularExpressions.Regex.IsMatch(line,@"exit location [A-Z]{2} rejected \(")){
                        // A verified tunnel reached exit policy. A preceding rejected
                        // candidate cannot explain failure to meet the country filter.
                        if(Interlocked.Increment(ref locationRejected)>=2)
                            port.TrySetException(new SafeError("MAC_WARP_LOCATION"));
                        continue;
                    }
                    if(line.Contains("tls pin:",StringComparison.Ordinal)&&line.Contains("none of the keys",StringComparison.Ordinal)){
                        // Aether probes several peers. A failed pin rejects that peer, not
                        // every candidate. Allow its native verified fallback on H3.
                        Interlocked.Exchange(ref rejected,1);
                        if(!finalTransport && Volatile.Read(ref locationRejected)==0)port.TrySetException(new SafeError("MAC_WARP_TLS_FAILED"));
                    }
                    if(Gateway(line) is {} gateway)onGateway(gateway);
                    var n=WarpEvidence.Listener(line);
                    if(n!=0)port.TrySetResult(n);
                }
            }catch(IOException){}catch(ObjectDisposedException){}
        }
        var drained=Task.WhenAll(Read(child.StandardOutput),Read(child.StandardError));
        Task ready;
        try{ready=await Task.WhenAny(port.Task,drained).WaitAsync(remaining,ct);}
        catch(TimeoutException){throw new SafeError(Failure("MAC_WARP_GATEWAY"));}
        if(port.Task.IsFaulted)return await port.Task;
        if(ready!=port.Task||child.HasExited)throw new SafeError(Failure("CORE_START_FAILED"));
        return await port.Task;
    }

    internal static async Task Verify(int localPort,string country,CancellationToken ct,string? device=null)
    {
        string failed=device==null?"MAC_WARP_PRECHECK":"MAC_WARP_TUN_CHECK";
        // Retry transient transport failures once, never a rejected trace,
        // TLS error or country mismatch. Never retry TUN via a direct socket.
        for(int attempt=0;;attempt++){
            ct.ThrowIfCancellationRequested();
            try{
                using var client=new HttpClient(MacTunHttp.Handler(localPort,device!=null,device,TimeSpan.FromSeconds(8))){
                    Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=16384};
                using var response=await client.GetAsync("https://www.cloudflare.com/cdn-cgi/trace",ct);
                var trace=await response.Content.ReadAsStringAsync(ct);
                if(!WarpEvidence.IsWarp(response.StatusCode,trace,country))
                    throw new SafeError(country!=""&&WarpEvidence.IsWarp(response.StatusCode,trace)?"MAC_WARP_LOCATION":failed);
                return;
            }catch(HttpRequestException e){
                if(e.HttpRequestError==HttpRequestError.NameResolutionError||e.InnerException is System.Net.Sockets.SocketException {SocketErrorCode:System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.TryAgain})throw new SafeError("MAC_WARP_DNS");
                if(attempt!=0||e.HttpRequestError is not (HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded))
                    throw new SafeError(failed);
            }catch(OperationCanceledException) when(!ct.IsCancellationRequested){
                if(attempt!=0)throw new SafeError(failed);
            }
            await Task.Delay(350,ct);
        }
    }
}
