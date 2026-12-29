using System.IO.Pipes;
using System.Net;
using System.Security.Cryptography;
using Rovunet.Core;

namespace Rovunet.Platform;

// Ordinary-user controller for the installed privileged network service. The
// service owns the adapter, routes, DNS and filters; this type only sends the
// bounded request schema and reads the bounded reply.
public sealed class NetworkTunSession : IDisposable
{
    readonly NamedPipeClientStream pipe;
    readonly Guid session;
    internal Guid Id => session;
    bool stopped;
    public TunReply29 Last {get;private set;}
    public bool IsActive=>!stopped&&Last.State is "experimental-tcp-dns" or "experimental-tcp-udp-dns";
    internal NetworkTunSession(NamedPipeClientStream pipe,Guid session,TunReply29 reply){this.pipe=pipe;this.session=session;Last=reply;}
    public async Task<TunReply29> Status(CancellationToken ct)
    {
        if(stopped)return new(){Session=session,State="inactive"};
        Last=await NetworkTunClient.Exchange(pipe,new(){Action="status",Session=session},ct);
        return Last;
    }
    public async Task Stop(CancellationToken ct)
    {
        if(stopped)return;
        stopped=true;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            Last=await NetworkTunClient.Exchange(pipe,new(){Action="stop",Session=session},deadline.Token);
        }
        catch(Exception error) when(!ct.IsCancellationRequested &&
            (error is IOException or OperationCanceledException or InvalidOperationException))
        {
            pipe.Dispose();
            Last=await NetworkTunClient.Recover(session,ct);
        }
        finally
        {
            pipe.Dispose();
        }
        if(Last.Error.Length>0)throw new SafeError(Last.Error);
        if(Last.State!="inactive" || Last.ProtectionInstalled)throw new SafeError("BROKER_RECOVERY_REQUIRED");
    }
    public void Dispose()=>pipe.Dispose();
}

public static class NetworkTunClient
{
    public const string PipeName="rovunet-network-service-v2";
    public const int MaxPeers=16;

    public static async Task<bool> Available(CancellationToken ct)
    {
        try
        {
            using var pipe=await Connect(TimeSpan.FromSeconds(2),ct);
            var reply=await Exchange(pipe,TunPlan29.Probe(),ct);
            return reply.Error is not("BROKER_SERVICE_UNAVAILABLE" or "BROKER_ADMIN_REQUIRED");
        }
        catch{return false;}
    }

    // Peers are the resolved IP addresses of the selected server. The service
    // permits only those exact addresses through its own baseline filters.
    public static async Task<NetworkTunSession> Start(int socksPort,IReadOnlyList<IPAddress> peers,bool killSwitch,bool udp,CancellationToken ct,IReadOnlyList<string>? splitApps=null,bool bypassLan=true,bool dnsProtection=true,int extraEnginePid=0,int freeEnginePid=0,int mtu=0,bool ipv4DnsOnly=false)
    {
        if(socksPort is <1 or >65535)throw new SafeError("TUN_INVALID_REQUEST");
        if(freeEnginePid==0?peers.Count is <1 or >MaxPeers:peers.Count!=0)throw new SafeError("TUN_PEER_REQUIRED");
        string[] apps=(splitApps??[]).Select(a=>a.Trim()).Where(a=>a.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        string[] values=peers.Where(p=>p.AddressFamily is System.Net.Sockets.AddressFamily.InterNetwork or System.Net.Sockets.AddressFamily.InterNetworkV6)
            .Select(p=>p.IsIPv4MappedToIPv6?p.MapToIPv4().ToString():p.ToString()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(freeEnginePid==0?values.Length is <1 or >MaxPeers:values.Length!=0)throw new SafeError("TUN_PEER_REQUIRED");
        var session=Guid.NewGuid();
        var pipe=await Connect(TimeSpan.FromSeconds(5),ct);
        try
        {
            var request=new TunRequest29{Version=mtu!=0?5:freeEnginePid!=0?3:udp?2:1,Mtu=mtu,FreeEnginePid=freeEnginePid,Action="start",Session=session,SocksPort=socksPort,Peers=values,KillSwitch=killSwitch,EnableUdp=udp,SplitApps=apps,BypassLan=bypassLan,DnsProtection=dnsProtection,Ipv4DnsOnly=ipv4DnsOnly,ExperimentalAcknowledged=true,
                ExtraEnginePid=killSwitch?extraEnginePid:0};
            TunPlan29.Validate(request);
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(60));
            var reply=await Exchange(pipe,request,deadline.Token);
            if(reply.Error.Length>0)throw new SafeError(reply.Error);
            if(!reply.TunReady)throw new SafeError("TUN_START_FAILED");
            return new NetworkTunSession(pipe,session,reply);
        }
        catch{SafeDispose(pipe);throw;}
    }

    public static async Task RecoverPrevious(CancellationToken ct)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var pipe=await Connect(TimeSpan.FromSeconds(5),deadline.Token);
        var status=await Exchange(pipe,TunPlan29.Probe(),deadline.Token);
        if(status.Error.Length==0 && (status.State=="inactive" && !status.ProtectionInstalled ||
            status.State=="boot-policy-armed" && status.ProtectionInstalled))return;
        if(status.State!="recovery-required" || status.Session==Guid.Empty)
            throw new SafeError(status.Error.Length>0?status.Error:"BROKER_RECOVERY_REQUIRED");

        var result=await Exchange(pipe,new(){Action="recover",Session=status.Session},deadline.Token);
        if(result.Error.Length>0)throw new SafeError(result.Error);
        if(result.State!="inactive" || result.ProtectionInstalled)throw new SafeError("BROKER_RECOVERY_REQUIRED");
    }

    public static async Task<TunReply29> Recover(Guid session,CancellationToken ct)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var pipe=await Connect(TimeSpan.FromSeconds(5),deadline.Token);
        return await Exchange(pipe,new(){Action="recover",Session=session},deadline.Token);
    }

    static async Task<NamedPipeClientStream> Connect(TimeSpan timeout,CancellationToken ct)
    {
        var pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous);
        try
        {
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(timeout);
            await pipe.ConnectAsync(deadline.Token);
            return pipe;
        }
        catch(SafeError){SafeDispose(pipe);throw;}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){SafeDispose(pipe);throw new SafeError("TUN_SERVICE_UNAVAILABLE");}
        catch{SafeDispose(pipe);throw new SafeError("TUN_SERVICE_UNAVAILABLE");}
    }
    internal static async Task<TunReply29> Exchange(Stream pipe,TunRequest29 request,CancellationToken ct)
    {
        await Wire.Write(pipe,request,ct);
        return await Wire.Read<TunReply29>(pipe,ct,4096);
    }
    static void SafeDispose(IDisposable value){try{value.Dispose();}catch{}}
    public static void Zero(Span<byte> buffer)=>CryptographicOperations.ZeroMemory(buffer);
}
