using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.NetworkBroker;
internal sealed class NetworkRuntime29(string root,string owner):IDisposable
{
    readonly ProtectedJournal29 store=new();
    NetworkJournal29? journal;
    ProcessJob? job;Process? core,upstream;
    PersistentWfp29? tunnelPolicy;
    volatile bool stopping,upstreamLost;
    void UpstreamExited(object? sender,EventArgs args){if(!ReferenceEquals(sender,upstream))return;upstreamLost=true;if(!stopping&&journal?.Phase=="connected")UnexpectedExit?.Invoke();}
    void CoreExited(object? sender,EventArgs args){if(ReferenceEquals(sender,core)&&!stopping&&journal?.Phase=="connected")UnexpectedExit?.Invoke();}
    void ReleaseUpstream(){if(upstream==null)return;upstream.Exited-=UpstreamExited;upstream.Dispose();upstream=null;}
    public event Action? UnexpectedExit;
    public TunReply29 Status()
    {
        journal??=store.Read();if(journal==null){using var wfp=new PersistentWfp29();if(wfp.OwnedKeys().Length>0)return new(){State="recovery-required",ProtectionInstalled=true,Error="BROKER_ORPHANED_PROTECTION"};if(new BootPolicy(root).Read() is {} boot){bool installed=wfp.BootRuntimePresent(boot.Installation);return new(){State="boot-policy-armed",TunReady=false,ProtectionInstalled=installed,Error=installed?"":"BROKER_BOOT_RECOVERY_REQUIRED",TrafficVerified=false};}return new();}
        if(journal.Owner!=owner)throw new SafeError("BROKER_SESSION_OWNERSHIP_CONFLICT");
        bool protection=false,allPermits=false;if(journal.KillSwitch){using var wfp=new PersistentWfp29();protection=wfp.AllPresent(journal.ProtectionKeys);allPermits=wfp.AllPresent(journal.FilterKeys);}
        var tunnelRoutes=journal.ConfirmedRoutes.Where(r=>r.Luid==journal.InterfaceLuid).ToArray();
        var physicalRoutes = journal.ConfirmedRoutes.Where(route => route.Luid != journal.InterfaceLuid).ToArray();
        var onlineInterfaces = new HashSet<ulong>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus == OperationalStatus.Up && Guid.TryParse(adapter.Id, out var id)
                && NativeRoutes29.ConvertInterfaceGuidToLuid(ref id, out var luid) == 0)
                onlineInterfaces.Add(luid);
        }
        bool physicalReady = physicalRoutes.Length > 0 && physicalRoutes.All(route =>
            onlineInterfaces.Contains(route.Luid) && NativeRoutes29.Present(route));
        bool ready=physicalReady && journal.Phase=="connected"&&core is {HasExited:false}&&upstream is {HasExited:false}&&!upstreamLost&&tunnelRoutes.Length==4&&tunnelRoutes.All(NativeRoutes29.Present)&&(!journal.KillSwitch||protection&&allPermits);
        return new(){Session=journal.Session,State=ready?(journal.EnableUdp?"experimental-tcp-udp-dns":"experimental-tcp-dns"):"recovery-required",TunReady=ready,ProtectionInstalled=protection,TrafficVerified=false,UdpForwarding=ready&&journal.EnableUdp,Mtu=TunPlan29.EffectiveMtu(journal.Mtu)};
    }
    public async Task<TunReply29> Start(TunRequest29 request,CancellationToken stop)
    {
        TrustedInstallation29.RequireInstalled(root);MaintenanceGate.RequireOpen(root);var peers=TunPlan29.Validate(request);if(journal!=null||store.Read()!=null)throw new SafeError("BROKER_RECOVERY_REQUIRED");
        // On-link LAN ranges are permitted through the kill switch only when the
        // owner asked to keep the local network reachable.
        var lanRanges=request.KillSwitch&&request.BypassLan?LanRanges():[];
        if(new BootPolicy(root).Read()!=null&&!request.KillSwitch)throw new SafeError("BROKER_BOOT_REQUIRES_PROTECTION");
        using(var existing=new PersistentWfp29())if(existing.OwnedKeys().Length>0)throw new SafeError("BROKER_ORPHANED_PROTECTION");
        int upstreamId=LocalListener29.Require(request.SocksPort,root,owner);
        if(request.EnableUdp){await SocksUdp30.Require(request.SocksPort,stop);if(LocalListener29.Require(request.SocksPort,root,owner)!=upstreamId)throw new SafeError("BROKER_LISTENER_REJECTED");}
        // .NET also lists a removed Wintun instance as Down. Reuse requires a
        // durable, protected, machine/installation-bound creation receipt.
        // A matching name or deterministic GUID alone never grants ownership.
        if(NetworkInterface.GetAllNetworkInterfaces().Any(i=>i.Name==TunPlan29.Adapter&&!(i.OperationalStatus is OperationalStatus.Down or OperationalStatus.NotPresent&&Guid.TryParse(i.Id,out var idle)&&store.OwnsAdapter(idle,root))))throw new SafeError("BROKER_ADAPTER_OWNERSHIP_CONFLICT");
        string[]? freeApplications=null;
        if(request.FreeEnginePid!=0){
            // Bounded retry only before route/protection mutation; never widen a
            // live peer list or retry an authentication/pin failure.
            var peerWait=Stopwatch.StartNew();
            while(true){
                stop.ThrowIfCancellationRequested();
                try{(peers,freeApplications)=FreePeer11.Require(request.FreeEnginePid,upstreamId,root,owner);break;}
                catch(SafeError e)when(e.Code=="TUN_PEER_REQUIRED"&&peerWait.Elapsed<TimeSpan.FromSeconds(6)){await Task.Delay(250,stop);}
            }
        }
        var routes=peers.Select(NativeRoutes29.Peer).ToArray();foreach(var route in routes)if(NativeRoutes29.Present(route)||NativeRoutes29.Conflicts(route))throw new SafeError("BROKER_ROUTE_OWNERSHIP_CONFLICT");
        string[] applications=freeApplications??[request.ExtraEnginePid==0?Path.Combine(root,"engines","xray.exe"):
            LocalListener29.RequireExtraEngine(request.ExtraEnginePid,upstreamId,root,owner)];
        stopping=false;upstreamLost=false;
        store.RememberSession(root,request.Session); // Burn once, durably, before any privileged change.
        journal=new(){Session=request.Session,Owner=owner,KillSwitch=request.KillSwitch,EnableUdp=request.EnableUdp,Mtu=request.Mtu,DnsProtection=request.DnsProtection,FilterKeys=request.KillSwitch?PersistentWfp29.Labels(applications.Length,peers,true,lanRanges).Select(label=>PersistentWfp29.Key(request.Session,label)).ToArray():[],ProtectionKeys=request.KillSwitch?PersistentWfp29.Labels(applications.Length,peers,false,lanRanges).Select(label=>PersistentWfp29.Key(request.Session,label)).ToArray():[]};
        store.Write(journal); // Write intent before WFP, routes, DNS or driver.
        try{
            upstream=Process.GetProcessById(upstreamId);upstream.Exited+=UpstreamExited;upstream.EnableRaisingEvents=true;
            if(upstream.HasExited||upstreamLost||LocalListener29.Require(request.SocksPort,root,owner)!=upstreamId)throw new SafeError("BROKER_LISTENER_REJECTED");
            if(request.KillSwitch){using var wfp=new PersistentWfp29();wfp.Install(request.Session,applications,peers,0,lanRanges);journal.Phase="protected-starting";store.Write(journal);new BootPolicy(root).RuntimeCommitted(request.Session);}
            foreach(var route in routes)Apply(route);
            job=new ProcessJob();core=Process.Start(new ProcessStartInfo(Path.Combine(root,"engines","xray.exe")){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.Combine(root,"engines"),RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"run","-c","stdin:"}})??throw new SafeError("CORE_START_FAILED");job.Assign(core);_=Drain(core.StandardOutput);_=Drain(core.StandardError);
            core.EnableRaisingEvents=true;core.Exited+=CoreExited;journal.EnginePid=core.Id;journal.EngineStartedUtcTicks=core.StartTime.ToUniversalTime().Ticks;store.Write(journal);
            await core.StandardInput.WriteAsync(TunPlan29.Config(request.SocksPort,request.EnableUdp,request.SplitApps,request.DnsProtection,mtu:request.Mtu,ipv4DnsOnly:request.Ipv4DnsOnly).AsMemory(),stop);core.StandardInput.Close();
            NetworkInterface? adapter=null;var until=DateTime.UtcNow.AddSeconds(20);
            while(DateTime.UtcNow<until){stop.ThrowIfCancellationRequested();if(core.HasExited)throw new SafeError("BROKER_TUN_START_FAILED");adapter=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(i=>i.Name==TunPlan29.Adapter&&i.OperationalStatus==OperationalStatus.Up&&AddressReady(i,request.DnsProtection));if(adapter!=null)break;await Task.Delay(100,stop);}
            if(adapter==null||!Guid.TryParse(adapter.Id,out var guid)||guid!=TunPlan29.AdapterGuid||NativeRoutes29.ConvertInterfaceGuidToLuid(ref guid,out var luid)!=0)throw new SafeError("BROKER_TUN_START_FAILED");
            journal.InterfaceGuid=guid;journal.InterfaceLuid=luid;store.Write(journal);store.RememberAdapter(guid,root);
            // Only baseline blocks and narrowly scoped upstream permits persist.
            // A reused LUID must never inherit a stale TUN permit after crash or
            // reboot; the live interface permits belong to this dynamic handle.
            if(request.KillSwitch){tunnelPolicy=new PersistentWfp29(dynamicSession:true);tunnelPolicy.Install(request.Session,applications,peers,luid,lanRanges);}
            uint index=(uint)adapter.GetIPProperties().GetIPv4Properties().Index;foreach(var route in NativeRoutes29.Tunnel(luid,index))Apply(route);
            if(request.DnsProtection)NativeDns29.FlushCache();
            journal.Phase="connected";store.Write(journal);
            if(upstreamLost||upstream.HasExited||core.HasExited){UnexpectedExit?.Invoke();throw new SafeError("BROKER_NETWORK_PATH_LOST");}
            return Status();
        }catch{
            ReleaseUpstream();
            if(request.KillSwitch){journal.Phase="recovery-required";try{store.Write(journal);}finally{tunnelPolicy?.Dispose();tunnelPolicy=null;job?.Dispose();job=null;}}
            else Recover(request.Session);
            throw;
        }
    }
    static bool AddressReady(NetworkInterface adapter,bool dnsProtection)
    {
        var properties=adapter.GetIPProperties();
        var addresses=properties.UnicastAddresses;
        return HasPreferred(TunPlan29.Gateway4) && HasPreferred(TunPlan29.Gateway6)
            && (!dnsProtection || (properties.DnsAddresses.Contains(IPAddress.Parse(TunPlan29.Resolver4))
                && properties.DnsAddresses.Contains(IPAddress.Parse(TunPlan29.Resolver6))));

        bool HasPreferred(string ip) => addresses.Any(address =>
            address.Address.Equals(IPAddress.Parse(ip)) &&
            address.DuplicateAddressDetectionState == DuplicateAddressDetectionState.Preferred);
    }
    void Apply(OwnedRoute29 route){journal!.PendingRoute=route;store.Write(journal);NativeRoutes29.Add(route);journal.ConfirmedRoutes.Add(route);journal.PendingRoute=null;store.Write(journal);}
    public TunReply29 Recover(Guid session)
    {
        journal??=store.Read();if(journal==null)return Status();if(journal.Session!=session||journal.Owner!=owner)throw new SafeError("BROKER_SESSION_OWNERSHIP_CONFLICT");
        // A crash between native create and durable confirmation is ambiguous on
        // a physical interface. Retain protection/journal rather than deleting a
        // route that might now belong to another administrator/application.
        if(journal.PendingRoute is {} pending&&NativeRoutes29.Present(pending)&&pending.Luid!=journal.InterfaceLuid)throw new SafeError("BROKER_ROUTE_RECONCILIATION_REQUIRED");
        stopping=true;ReleaseUpstream();tunnelPolicy?.Dispose();tunnelPolicy=null;job?.Dispose();job=null;
        if(core!=null){if(!core.WaitForExit(5000))throw new SafeError("BROKER_ENGINE_STOP_PENDING");core.Dispose();core=null;}else if(journal.EnginePid>0){
            try{using var previous=Process.GetProcessById(journal.EnginePid);if(previous.StartTime.ToUniversalTime().Ticks==journal.EngineStartedUtcTicks&&string.Equals(previous.MainModule?.FileName,Path.Combine(root,"engines","xray.exe"),StringComparison.OrdinalIgnoreCase)){previous.Kill();if(!previous.WaitForExit(5000))throw new SafeError("BROKER_ENGINE_STOP_PENDING");}}catch(ArgumentException){}
        }
        foreach(var route in journal.ConfirmedRoutes.AsEnumerable().Reverse())NativeRoutes29.Remove(route);
        if(journal.InterfaceGuid!=Guid.Empty){
            var id=journal.InterfaceGuid;
            if(NativeRoutes29.ConvertInterfaceGuidToLuid(ref id,out var current)==0){
                if(current!=journal.InterfaceLuid)throw new SafeError("BROKER_ADAPTER_OWNERSHIP_CONFLICT");
                if(journal.DnsProtection)NativeDns29.Set(id,true);
            }else if(journal.DnsProtection)NativeDns29.FlushCache();
        }
        if(journal.KillSwitch){new BootPolicy(root).Disarm(session);using var wfp=new PersistentWfp29();wfp.Remove(journal.FilterKeys);}store.Delete();journal=null;return Status();
    }
    public void LostController(){journal??=store.Read();if(journal!=null&&!journal.KillSwitch)Recover(journal.Session);}
    public void Dispose(){stopping=true;ReleaseUpstream();tunnelPolicy?.Dispose();job?.Dispose();core?.Dispose();} // Opted-in baseline remains until authorized recovery.
    static async Task Drain(StreamReader reader){try{while(await reader.ReadLineAsync()!=null){}}catch{}} // Never forward raw engine logs/addresses.
    // On-link prefixes of the physical interfaces. Link-local and private
    // ranges are included because that is what "local network" means to a
    // printer or NAS; a default route is never permitted.
    static (IPAddress Network,int Length)[] LanRanges()
    {
        var ranges=new List<(IPAddress Network,int Length)>();
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback||nic.Name==TunPlan29.Adapter)continue;
            foreach(var unicast in nic.GetIPProperties().UnicastAddresses){
                if(unicast.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork){
                    var mask=unicast.IPv4Mask;if(mask==null||mask.Equals(IPAddress.Any))continue;
                    int length=0;foreach(byte b in mask.GetAddressBytes())length+=System.Numerics.BitOperations.PopCount(b);
                    if(length is <1 or >32)continue;
                    byte[] address=unicast.Address.GetAddressBytes(),maskBytes=mask.GetAddressBytes(),network=new byte[4];
                    for(int i=0;i<4;i++)network[i]=(byte)(address[i]&maskBytes[i]);
                    ranges.Add((new IPAddress(network),length));
                }
                else if(unicast.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetworkV6&&!unicast.Address.IsIPv6Multicast){
                    int length=unicast.PrefixLength;if(length is <1 or >128)continue;
                    byte[] address=unicast.Address.GetAddressBytes(),network=new byte[16];
                    for(int i=0;i<16;i++){int bits=Math.Clamp(length-i*8,0,8);network[i]=(byte)(address[i]&(bits==0?0:0xff<<(8-bits)));}
                    ranges.Add((new IPAddress(network),length));
                }
            }
        }
        return ranges.Distinct().Take(32).ToArray();
    }
}
