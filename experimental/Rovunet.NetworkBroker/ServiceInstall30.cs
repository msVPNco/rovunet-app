using System.Diagnostics;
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
    static readonly string[] Payload=["Rovunet.exe","Rovunet.Agent.exe","Rovunet.NetworkBroker.exe","engines/xray.exe","engines/wintun.dll"];
    public static int Install()
    {
        TrustedInstallation29.RequireAdmin();string root=TrustedInstallation29.Root();
        foreach(string relative in Payload){string file=Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar));if(!File.Exists(file))throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");TrustedInstallation29.ProtectedAcl(new FileInfo(file));}
        string machine=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography","MachineGuid","") as string??"";
        if(machine.Length==0)throw new SafeError("BROKER_UNTRUSTED_INSTALLATION");
        var hashes=Payload.ToDictionary(relative=>relative,relative=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar))))).ToLowerInvariant(),StringComparer.OrdinalIgnoreCase);
        WriteProtected(Path.Combine(root,"NETWORK-MANIFEST.json"),JsonSerializer.SerializeToUtf8Bytes(hashes));
        WriteProtected(Path.Combine(root,"NETWORK-INSTALL.json"),JsonSerializer.SerializeToUtf8Bytes(new{purpose="rovunet-network-service",installId=Guid.NewGuid().ToString(),machine,root}));
        WriteProtected(Path.Combine(root,"NETWORK-SERVICE-POLICY.json"),JsonSerializer.SerializeToUtf8Bytes(new{Version=1,OwnerSid=WindowsIdentity.GetCurrent().User!.Value}));
        TrustedInstallation29.Manifest(root);
        string image="\""+Path.Combine(root,"Rovunet.NetworkBroker.exe")+"\" --service";
        if(QueryService()==ServiceState.Absent)Sc("create",ServiceName,"binPath=",image,"start=","auto","depend=","BFE","obj=","LocalSystem","DisplayName=","Rovunet network service");
        Sc("sidtype",ServiceName,"unrestricted");
        Sc("privs",ServiceName,"SeChangeNotifyPrivilege/SeLoadDriverPrivilege/SeImpersonatePrivilege");
        Sc("failure",ServiceName,"reset=","86400","actions=","restart/1000/restart/5000");
        if(QueryService()!=ServiceState.Running)Sc("start",ServiceName);
        if(QueryService()!=ServiceState.Running)throw new SafeError("BROKER_SERVICE_UNAVAILABLE");
        return 0;
    }
    public static int Remove()
    {
        var state=QueryService();
        using var registered=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+ServiceName);
        string expectedImage="\""+Path.Combine(AppContext.BaseDirectory,"Rovunet.NetworkBroker.exe")+"\" --service";
        if(registered!=null&&!string.Equals(registered.GetValue("ImagePath") as string,expectedImage,StringComparison.OrdinalIgnoreCase))return 0;
        // Per-user uninstallers run unelevated. With no service installed there
        // is nothing privileged to release, so removal must still succeed.
        if(state==ServiceState.Absent&&registered==null&&
           !File.Exists(Path.Combine(AppContext.BaseDirectory,"NETWORK-INSTALL.json")))return 0;
        TrustedInstallation29.RequireAdmin();
        string root=TrustedInstallation29.Root();
        if(state==ServiceState.Running)Sc("stop",ServiceName);
        var clock=Stopwatch.StartNew();
        while((state=QueryService())==ServiceState.Pending&&clock.Elapsed<TimeSpan.FromSeconds(15))Thread.Sleep(250);
        if(state is ServiceState.Running or ServiceState.Pending)throw new SafeError("BROKER_SERVICE_STOP_PENDING");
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
    static ServiceState QueryService()
    {
        try{using var process=Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"sc.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"query",ServiceName}});if(process==null)return ServiceState.Absent;string output=process.StandardOutput.ReadToEnd();process.WaitForExit(10000);if(process.ExitCode!=0)return ServiceState.Absent;return output.Contains("RUNNING",StringComparison.Ordinal)?ServiceState.Running:output.Contains("_PENDING",StringComparison.Ordinal)?ServiceState.Pending:ServiceState.Stopped;}catch{return ServiceState.Absent;}
    }
    static void Sc(params string[] arguments)
    {
        var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"sc.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string argument in arguments)info.ArgumentList.Add(argument);
        using var process=Process.Start(info)??throw new SafeError("BROKER_SERVICE_FAILED");
        process.StandardOutput.ReadToEnd();process.StandardError.ReadToEnd();
        if(!process.WaitForExit(30000)){try{process.Kill();}catch{}throw new SafeError("BROKER_SERVICE_FAILED");}
        if(process.ExitCode!=0&&arguments[0] is not("stop" or "delete"))throw new SafeError("BROKER_SERVICE_FAILED");
    }
}
