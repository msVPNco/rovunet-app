using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using Rovunet.Core;

namespace Rovunet.NetworkBroker;

// Explicit, reversible service installation. The caller is elevated and the
// root has already passed the Program Files/ACL check, so every path handed to
// sc.exe comes from the verified installation directory.
internal static class ServiceInstall30
{
    const string ServiceName="RovunetNetwork";
    static readonly string[] Payload=["Rovunet.exe","Rovunet.Agent.exe","Rovunet.NetworkBroker.exe","engines/xray.exe","engines/wintun.dll","engines/aether/aether.exe","engines/aether/pt/psiphon-tunnel-core.exe"];
    public static int Install()
    {
        TrustedInstallation29.RequireAdmin();string root=TrustedInstallation29.Root();
        string image="\""+Path.Combine(root,"Rovunet.NetworkBroker.exe")+"\" --service";
        var existing=QueryService();
        if(existing!=ServiceState.Absent &&
           !string.Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\"+ServiceName,"ImagePath",null) as string,image,StringComparison.OrdinalIgnoreCase))
            throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");
        foreach(string relative in Payload){string file=Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar));if(!File.Exists(file))throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");TrustedInstallation29.ProtectedAcl(new FileInfo(file));}
        string machine=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography","MachineGuid","") as string??"";
        if(machine.Length==0)throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");
        var hashes=Payload.ToDictionary(relative=>relative,relative=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar))))).ToLowerInvariant(),StringComparer.OrdinalIgnoreCase);
        WriteProtected(Path.Combine(root,"NETWORK-MANIFEST.json"),JsonSerializer.SerializeToUtf8Bytes(hashes));
        WriteProtected(Path.Combine(root,"NETWORK-INSTALL.json"),JsonSerializer.SerializeToUtf8Bytes(new{purpose="rovunet-network-service",installId=Guid.NewGuid().ToString(),machine,root}));
        WriteProtected(Path.Combine(root,"NETWORK-SERVICE-POLICY.json"),JsonSerializer.SerializeToUtf8Bytes(new{Version=1,OwnerSid=WindowsIdentity.GetCurrent().User!.Value}));
        TrustedInstallation29.Manifest(root);
        if(QueryService()==ServiceState.Absent)Sc("create",ServiceName,"binPath=",image,"start=","auto","depend=","BFE","obj=","LocalSystem","DisplayName=","Rovunet network service");
        Sc("sidtype",ServiceName,"unrestricted");
        Sc("privs",ServiceName,"SeChangeNotifyPrivilege/SeLoadDriverPrivilege/SeImpersonatePrivilege");
        Sc("failure",ServiceName,"reset=","86400","actions=","restart/1000/restart/5000");
        var state=WaitForTransition();
        if(state==ServiceState.Stopped)Sc("start",ServiceName);
        if(WaitForTransition()!=ServiceState.Running)throw new SafeError("BROKER_SERVICE_UNAVAILABLE");
        return 0;
    }
    public static int Remove()
    {
        var registered=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\"+ServiceName,"ImagePath",null) as string;
        string expectedImage="\""+Path.Combine(AppContext.BaseDirectory,"Rovunet.NetworkBroker.exe")+"\" --service";
        if(registered!=null&&!string.Equals(registered,expectedImage,StringComparison.OrdinalIgnoreCase))return 0;
        var state=QueryService();
        // Per-user uninstallers run unelevated. With no service installed there
        // is nothing privileged to release, so removal must still succeed.
        if(state==ServiceState.Absent&&registered==null&&
           !File.Exists(Path.Combine(AppContext.BaseDirectory,"NETWORK-INSTALL.json")))return 0;
        TrustedInstallation29.RequireAdmin();
        string root=TrustedInstallation29.Root();
        if(state!=ServiceState.Absent&&registered==null)throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");
        using var previous=CaptureProcess();
        state=WaitForTransition();
        if(state==ServiceState.Running)Sc("stop",ServiceName);
        state=WaitForTransition();
        if(state is not (ServiceState.Absent or ServiceState.Stopped) ||
           (previous!=null&&!previous.WaitForExit(15000)))throw new SafeError("BROKER_SERVICE_STOP_PENDING");
        // A live session must be released before its controller disappears;
        // otherwise WFP filters and routes would outlive the service.
        try
        {
            var journal=new ProtectedJournal29().Read();
            if(journal!=null){using var runtime=new NetworkRuntime29(root,journal.Owner);runtime.Recover(journal.Session);}
        }
        catch(SafeError){throw new SafeError("BROKER_RECOVERY_REQUIRED");}
        if(state!=ServiceState.Absent)Sc("delete",ServiceName);
        foreach(string name in new[]{"NETWORK-MANIFEST.json","NETWORK-INSTALL.json","NETWORK-SERVICE-POLICY.json"}){string file=Path.Combine(root,name);if(File.Exists(file))File.Delete(file);}
        return 0;
    }
    static void WriteProtected(string path,byte[] content)
    {
        if(content.Length>262144)throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");
        string temp=Path.Combine(Path.GetDirectoryName(path)!,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){file.Write(content);file.Flush(true);}
            var security=new FileSecurity();security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));security.SetAccessRuleProtection(true,false);
            foreach(var sid in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid,null),FileSystemRights.FullControl,AccessControlType.Allow));
            new FileInfo(temp).SetAccessControl(security);File.Move(temp,path,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    enum ServiceState{Absent,Stopped,Running,Pending}
    [StructLayout(LayoutKind.Sequential)]
    struct ServiceInfo { public uint Type, State, Accepted, Exit, SpecificExit, Checkpoint, Hint, Pid, Flags; }
    [DllImport("advapi32.dll",SetLastError=true,ExactSpelling=true)]
    static extern IntPtr OpenSCManagerW(IntPtr machine,IntPtr database,uint access);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern IntPtr OpenServiceW(IntPtr manager,string name,uint access);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool QueryServiceStatusEx(IntPtr service,int level,out ServiceInfo info,int size,out int needed);
    [DllImport("advapi32.dll")]static extern bool CloseServiceHandle(IntPtr handle);
    static ServiceInfo ReadStatus()
    {
        var manager=OpenSCManagerW(IntPtr.Zero,IntPtr.Zero,1);
        if(manager==IntPtr.Zero)throw new SafeError("BROKER_SERVICE_UNAVAILABLE");
        try{
            var service=OpenServiceW(manager,ServiceName,4);
            if(service==IntPtr.Zero){
                if(Marshal.GetLastWin32Error()==1060)return default;
                throw new SafeError("BROKER_SERVICE_UNAVAILABLE");
            }
            try{
                if(!QueryServiceStatusEx(service,0,out var info,Marshal.SizeOf<ServiceInfo>(),out _))throw new SafeError("BROKER_SERVICE_UNAVAILABLE");
                return info;
            }finally{CloseServiceHandle(service);}
        }finally{CloseServiceHandle(manager);}
    }
    static Process? CaptureProcess()
    {
        uint id=ReadStatus().Pid;
        if(id==0)return null;
        try{var process=Process.GetProcessById(checked((int)id)); _=process.SafeHandle;return process;}
        catch(ArgumentException){return null;}
        catch(InvalidOperationException){return null;}
        catch(Win32Exception){throw new SafeError("BROKER_SERVICE_UNAVAILABLE");}
    }
    static ServiceState QueryService()=>ReadStatus().State switch{
        0=>ServiceState.Absent,1=>ServiceState.Stopped,4=>ServiceState.Running,
        2 or 3=>ServiceState.Pending,_=>throw new SafeError("BROKER_SERVICE_UNAVAILABLE")
    };
    static ServiceState WaitForTransition()
    {
        var clock=Stopwatch.StartNew();
        ServiceState state;
        while((state=QueryService())==ServiceState.Pending&&clock.Elapsed<TimeSpan.FromSeconds(35))Thread.Sleep(150);
        return state;
    }
    static void Sc(params string[] arguments)
    {
        var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"sc.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string argument in arguments)info.ArgumentList.Add(argument);
        using var process=Process.Start(info)??throw new SafeError("BROKER_SERVICE_FAILED");
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        if(!process.WaitForExit(30000)){try{process.Kill();}catch{}throw new SafeError("BROKER_SERVICE_FAILED");}
        Task.WaitAll(stdout,stderr);
        if(process.ExitCode==0)return;
        if(arguments[0]=="stop"&&process.ExitCode is 1062 or 1060)return;
        if(arguments[0]=="delete"&&process.ExitCode is 1072 or 1060)return;
        if(arguments[0]=="start"&&process.ExitCode==1056)return;
        throw new SafeError("BROKER_SERVICE_FAILED");
    }
}
