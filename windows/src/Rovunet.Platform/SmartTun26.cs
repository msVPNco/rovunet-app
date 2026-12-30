using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using Rovunet.Core;

namespace Rovunet.Platform;

public sealed class SmartTun26
{
    const string PreferenceFile="tun-mtu26.dpapi";
    public sealed record Preference(int Mtu,DateTimeOffset Checked);
    public sealed record Trial(int Requested,int Broker,int IPv4,int IPv6,bool Verified,int Status,long Milliseconds,string Error);
    public List<Trial> Trials {get;}=[];
    public int Remembered {get;private set;}
    public int Chosen {get;private set;}
    public bool Saved {get;private set;}
    public AgentReply? Before {get;private set;}
    public AgentReply? After {get;private set;}
    string key="",network="";
    Guid owner;
    static readonly object CacheLock=new();
    static Dictionary<string,Preference> Read()=>PrivateStore.Load<Dictionary<string,Preference>>(PreferenceFile)??new();

    static async Task<AgentReply> CheckSocks(int port,string target,bool fallbacks,CancellationToken stop)
    {
        // Explicit SOCKS5 proxy, remote DNS, no redirect, TLS validation unchanged.
        var r=new AgentReply{ProbeStage="pre-tun-socks",Error="HTTPS_TEST_FAILED"};
        string[] targets;
        try{targets=HttpsProbePolicy.Targets(target,fallbacks);}
        catch(SafeError e){r.Error=e.Code;return r;}
        using var handler=new SocketsHttpHandler{UseProxy=true,Proxy=new WebProxy("socks5://127.0.0.1:"+port),
            AllowAutoRedirect=false,PooledConnectionLifetime=TimeSpan.Zero};
        using var client=new HttpClient(handler);
        var total=Stopwatch.StartNew();
        int count=Math.Min(2,targets.Length);
        for(int i=0;i<count;i++){
            stop.ThrowIfCancellationRequested();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(count==1?10:6));
            var sw=Stopwatch.StartNew();r.ProbeTargetsTried++;r.ProbeHttpStatus=0;
            try{
                using var response=await client.GetAsync(targets[i],HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);
                r.ProbeHttpStatus=(int)response.StatusCode;r.Verified=response.IsSuccessStatusCode;
                r.Error=r.Verified?"":"HTTPS_STATUS_FAILED";
            }catch(HttpRequestException){r.Error="HTTPS_TEST_FAILED";}
            catch(OperationCanceledException)when(!stop.IsCancellationRequested){r.Error="PROBE_TIMEOUT";}
            r.ElapsedMs=sw.ElapsedMilliseconds;
            if(r.Verified){r.ProbeFallbackUsed=i>0;break;}
        }
        r.ProbeRoundElapsedMs=total.ElapsedMilliseconds;
        return r;
    }

    bool ipv4DnsOnly;
    // A SOCKS CONNECT success alone is not a working IPv6 connection. Check
    // real TLS via this profile, before Windows routes change. No OS resolver,
    // cookies, redirects or direct fallback. A failed check cannot veto Start.
    static async Task<bool> PreferIpv4(int port,CancellationToken stop)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        using var http=new HttpClient(new SocketsHttpHandler{
            UseProxy=true,Proxy=new WebProxy("socks5://127.0.0.1:"+port),
            AllowAutoRedirect=false,UseCookies=false});
        async Task<bool> Reach(string address)
        {
            try{
                using var msg=new HttpRequestMessage(HttpMethod.Head,"https://"+address+"/dns-query");
                using var response=await http.SendAsync(msg,HttpCompletionOption.ResponseHeadersRead,limit.Token).ConfigureAwait(false);
                // Even HTTP 405 requires a validated TLS connection.
                return true;
            }catch(Exception e)when(e is HttpRequestException or OperationCanceledException or IOException){return false;}
        }
        var results=await Task.WhenAll(Reach("1.1.1.1"),Reach("[2606:4700:4700::1111]"),
            Reach("8.8.8.8"),Reach("[2001:4860:4860::8888]")).ConfigureAwait(false);
        stop.ThrowIfCancellationRequested();
        return TunPlan29.PreferIpv4(results[0],results[1],results[2],results[3]);
    }

    static (int V4,int V6) Actual(){
        var nic=NetworkInterface.GetAllNetworkInterfaces().SingleOrDefault(n=>n.OperationalStatus==OperationalStatus.Up&&
            Guid.TryParse(n.Id,out var id)&&id==TunPlan29.AdapterGuid);
        if(nic==null)return (0,0);
        var p=nic.GetIPProperties();
        return (p.GetIPv4Properties()?.Mtu??0,p.GetIPv6Properties()?.Mtu??0);
    }
    public async Task<NetworkTunSession> Start(Profile profile,AgentReply upstream,IPAddress[] peers,UserData settings,CancellationToken stop)
    {
        if(owner!=Guid.Empty||Trials.Count!=0)throw new InvalidOperationException();
        bool full=settings.SplitTunnelApps.Count==0;
        bool warp=FreeRoutes08.UsesWarp(FreeRoutes08.Kind(profile.Raw));
        bool adaptive=full&&!settings.TunKillSwitch&&settings.DnsLeakProtection&&upstream.FreeEnginePid==0&&peers.Length>0;
        var target=settings.LatencyUrl;var fallback=settings.ProbeFallbacks;bool udp=settings.TunUdp;
        if(full){
            var before=CheckSocks(upstream.SocksPort,target,fallback,stop);
            var family=settings.DnsLeakProtection?PreferIpv4(upstream.SocksPort,stop):Task.FromResult(false);
            await Task.WhenAll(before,family).ConfigureAwait(false);
            Before=await before;ipv4DnsOnly=await family;
        }
        bool donation=!string.IsNullOrEmpty(profile.FreeDonation);
        // Keep manual paths independent of historic ping. For a managed Free
        // path with default checks, don't capture Windows if both fresh checks fail.
        if(donation && !settings.TunKillSwitch && Before is {Verified:false,ProbeTargetsTried:2}
            && target=="https://www.gstatic.com/generate_204")throw new SafeError("FREE_SOCKS_FAILED");
        if(adaptive){
            try{
                network=NetworkEnvironment30.Read();
                key=MtuPolicy26.Key(network,peers.Select(x=>x.ToString()),udp,profile.Protocol);
                lock(CacheLock){
                    if(key.Length>0&&Read().TryGetValue(key,out var value)&&value!=null&&value.Checked<=DateTimeOffset.UtcNow&&
                        value.Checked>DateTimeOffset.UtcNow.AddDays(-7)&&TunPlan29.MtuCandidates.Contains(value.Mtu))Remembered=value.Mtu;
                }
            }catch{Remembered=0;}
        }
        int[] choices=adaptive?MtuPolicy26.Candidates(Remembered):[0];
        if(Before?.Verified!=true)choices=[choices[0]];
        for(int i=0;i<choices.Length;i++){
            stop.ThrowIfCancellationRequested();
            int mtu=choices[i];
            var session=await NetworkTunClient.Start(upstream.SocksPort,peers,settings.TunKillSwitch,udp,stop,
                settings.SplitTunnelApps,settings.BypassLan,settings.DnsLeakProtection,upstream.ExtraEnginePid,upstream.FreeEnginePid,mtu,ipv4DnsOnly).ConfigureAwait(false);
            bool retain=false;
            try{
                if(!session.IsActive)throw new SafeError("TUN_START_FAILED");
                if(full){
                    var verified=await (warp?TunTrafficProbe.CheckWarp(stop):TunTrafficProbe.Check(target,fallback,stop)).ConfigureAwait(false);
                    using var statusLimit=CancellationTokenSource.CreateLinkedTokenSource(stop);
                    statusLimit.CancelAfter(TimeSpan.FromSeconds(6));
                    var status=await session.Status(statusLimit.Token).ConfigureAwait(false);
                    var actual=Actual();
                    Trials.Add(new(mtu,status.Mtu,actual.V4,actual.V6,verified.Verified,verified.ProbeHttpStatus,verified.ProbeRoundElapsedMs,verified.Error));
                    stop.ThrowIfCancellationRequested();
                    if(!status.TunReady||status.Session!=session.Id||status.UdpForwarding!=udp)throw new SafeError("TUN_START_FAILED");
                    if(adaptive&&(status.Mtu!=mtu||actual.V4!=mtu||actual.V6!=mtu))throw new SafeError("TUN_MTU_MISMATCH");
                    After=verified;
                    // Do not tear down the kill switch, touch split routes, or change
                    // the peer, protocol or trust policy when choosing an MTU.
                    if(!verified.Verified&&i+1<choices.Length)continue;
                    if(!verified.Verified&&(warp||donation&&adaptive&&fallback&&target=="https://www.gstatic.com/generate_204"))
                        throw new SafeError("FREE_TUN_FAILED");
                    if(verified.Verified&&adaptive&&Before?.Verified==true)Chosen=mtu;
                }
                owner=session.Last.Session;retain=true;
                return session;
            }finally{
                if(!retain){
                    using(session)await session.Stop(CancellationToken.None).ConfigureAwait(false);
                }
            }
        }
        throw new SafeError("TUN_START_FAILED");
    }

    // Overwrite a single current-user protected diagnostic. Never persist URLs,
    // profile IDs, hostnames, addresses, tokens or exception messages.
    public void Record(string phase)
    {
        try{
            PrivateStore.Save("last-tun-check.dpapi",new{
                utc=DateTimeOffset.UtcNow,phase,Remembered,Chosen,Saved,ipv4DnsOnly,
                socks=Before==null?null:new{Before.Verified,Before.ProbeHttpStatus,Before.ProbeTargetsTried,Before.ProbeRoundElapsedMs,Before.ProbeFallbackUsed,Before.Error},
                trials=Trials.ToArray()
            });
        }catch{/* Diagnostics cannot veto a connection or a disconnect. */}
    }

    // Only the matching, cleanly stopped session may update this local hint.
    public void RememberAfterStop(NetworkTunSession session)
    {
        if(owner==Guid.Empty||session.Id!=owner||session.Last.State!="inactive"||session.Last.ProtectionInstalled||
            Chosen==0||key.Length==0||After?.Verified!=true)return;
        try{
            if(network!=NetworkEnvironment30.Read())return;
            lock(CacheLock){
                var entries=Read();entries[key]=new(Chosen,DateTimeOffset.UtcNow);
                PrivateStore.Save(PreferenceFile,entries.Where(x=>x.Value!=null).OrderByDescending(x=>x.Value.Checked).Take(32).ToDictionary());
                Saved=true;
            }
        }catch{/* An optional preference must never block network cleanup. */}
    }
}
