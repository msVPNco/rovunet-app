using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Rovunet.Core;

namespace Rovunet.NetworkBroker;

// Free route peers are obtained from the OS, not a profile URL or the GUI.
// Only established TCP endpoints of the pinned, same-Agent helper tree qualify.
// Dynamic rediscovery is not permitted to widen a live session's exceptions.
internal static class FreePeer11
{
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref uint bytes,bool ordered,uint family,int kind,uint reserved);
    static void Check(Process p,string expected,string pin,string owner)
    {
        if(p.HasExited||!string.Equals(p.MainModule?.FileName,expected,StringComparison.OrdinalIgnoreCase)||TrustedInstallation29.Sid(p)!=owner)
            throw new SafeError("BROKER_LISTENER_REJECTED");
        for(var dir=new DirectoryInfo(Path.GetDirectoryName(expected)!);dir!=null;dir=dir.Parent){
            TrustedInstallation29.ProtectedAcl(dir);
            if(dir.FullName.Equals(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),StringComparison.OrdinalIgnoreCase))break;
        }
        TrustedInstallation29.ProtectedAcl(new FileInfo(expected));
        using var file=File.OpenRead(expected);
        if(pin.Length!=64||!Convert.ToHexString(SHA256.HashData(file)).Equals(pin,StringComparison.OrdinalIgnoreCase))throw new SafeError("ENGINE_HASH_MISMATCH");
    }
    static IPAddress[] Peers(HashSet<int> pids)
    {
        var addresses=new HashSet<IPAddress>();
        foreach(uint family in new uint[]{2,23}){
            uint size=0;uint status=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,5,0);
            if(status!=122||size is <4 or >4194304)throw new SafeError("TUN_PEER_REQUIRED");
            for(int attempt=0;;attempt++){
            if(size is <4 or >4194304||attempt==5)throw new SafeError("TUN_PEER_REQUIRED");
            var buffer=Marshal.AllocHGlobal((int)size);
            try{
                status=GetExtendedTcpTable(buffer,ref size,false,family,5,0);
                if(status==122)continue;
                if(status!=0)throw new SafeError("TUN_PEER_REQUIRED");
                int count=Marshal.ReadInt32(buffer),stride=family==2?24:56;
                if(count<0||4L+count*stride>size)throw new SafeError("TUN_PEER_REQUIRED");
                for(int i=0;i<count;i++){
                    var row=buffer+4+i*stride;int state=Marshal.ReadInt32(row,family==2?0:48),pid=Marshal.ReadInt32(row,family==2?20:52);
                    if(state!=5||!pids.Contains(pid))continue;
                    byte[] address=new byte[family==2?4:16];Marshal.Copy(row+(family==2?12:24),address,0,address.Length);
                    var ip=new IPAddress(address);
                    if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
                    if(IPAddress.IsLoopback(ip)||ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any)||ip.IsIPv6LinkLocal||ip.IsIPv6Multicast)continue;
                    addresses.Add(ip);
                }
                break;
            }finally{Marshal.FreeHGlobal(buffer);}
            }
        }
        if(addresses.Count is <1 or >16)throw new SafeError("TUN_PEER_REQUIRED");
        // Apply the same existing broker validation to the OS snapshot.
        return TunPlan29.Validate(new(){Action="start",Session=Guid.NewGuid(),SocksPort=10808,ExperimentalAcknowledged=true,Peers=addresses.Select(a=>a.ToString()).ToArray()});
    }
    public static (IPAddress[],string[]) Require(int pid,int listenerPid,string root,string owner)
    {
        string aetherPath=Path.Combine(root,"engines","aether","aether.exe");
        string psiphonPath=Path.Combine(root,"engines","aether","pt","psiphon-tunnel-core.exe");
        using var aether=Process.GetProcessById(pid);
        using var listener=Process.GetProcessById(listenerPid);
        if(LocalListener29.Parent(aether)!=LocalListener29.Parent(listener))throw new SafeError("BROKER_LISTENER_REJECTED");
        Check(aether,aetherPath,FreeEnginePins08.Aether,owner);
        var pids=new HashSet<int>{pid};var paths=new List<string>{aetherPath};
        foreach(var child in Process.GetProcessesByName("psiphon-tunnel-core")){
            using(child){
                int parent;try{parent=LocalListener29.Parent(child);}catch{continue;}
                if(parent!=pid)continue;
                Check(child,psiphonPath,FreeEnginePins08.Psiphon,owner);
                pids.Add(child.Id);
                if(!paths.Contains(psiphonPath))paths.Add(psiphonPath);
            }
        }
        return (Peers(pids),paths.ToArray());
    }
}
