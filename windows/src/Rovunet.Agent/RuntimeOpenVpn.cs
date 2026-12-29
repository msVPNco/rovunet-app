using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Agent;

public sealed partial class Runtime
{
    // OpenVPN 2.7 uses the signed Interactive Service and ovpn-dco/TAP, not Wintun.
    System.IO.Pipes.NamedPipeClientStream? vpnPipe;
    // The service DACL grants SYNCHRONIZE and TERMINATE, not the access mask
    // requested by System.Diagnostics.Process.HasExited on a filtered token.
    sealed class ServiceEngine : IDisposable {
        [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
        static extern Microsoft.Win32.SafeHandles.SafeWaitHandle OpenProcess(uint rights,bool inherit,int id);
        [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
        static extern bool TerminateProcess(Microsoft.Win32.SafeHandles.SafeWaitHandle handle,int code);
        readonly EventWaitHandle exit=new(false,EventResetMode.ManualReset);
        RegisteredWaitHandle? watcher;
        public ServiceEngine(int id,string expected){
            var handle=OpenProcess(0x00100001,false,id);
            if(handle.IsInvalid){handle.Dispose();exit.Dispose();throw new SafeError("OVPN_HANDSHAKE_FAILED");}
            exit.SafeWaitHandle=handle;
            try{
                using var process=Process.GetProcessById(id);
                if(!expected.Equals(process.MainModule?.FileName,StringComparison.OrdinalIgnoreCase)||HasExited)
                    throw new SafeError("ENGINE_HASH_MISMATCH");
            }catch{exit.Dispose();throw;}
        }
        public bool HasExited=>exit.WaitOne(0);
        public bool WaitForExit(int ms)=>exit.WaitOne(ms);
        public void Kill(){if(!HasExited&&!TerminateProcess(exit.SafeWaitHandle,1))throw new SafeError("RECOVERY_REQUIRED");}
        public void Watch(Action notify)=>watcher=ThreadPool.RegisterWaitForSingleObject(exit,(_,_)=>notify(),null,Timeout.Infinite,true);
        public void Unwatch(){watcher?.Unregister(null);watcher=null;}
        public void Dispose(){Unwatch();exit.Dispose();}
    }
    internal volatile string? OwnedOpenVpnAdapter;
    const string EngineHash="45C1E0DC48EF98FB6B13B5907F32BC8CECFB58F774218F3232D4AB272E66468C";
    const string ServiceHash="653B5BB9DB72B110EE5BF3B34D39FF99B6D95112A4E6EE403B37238A90355F3E";
    [System.Runtime.InteropServices.DllImport("advapi32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr OpenSCManager(string? machine,string? database,int access);
    [System.Runtime.InteropServices.DllImport("advapi32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr OpenService(IntPtr manager,string name,int access);
    [System.Runtime.InteropServices.DllImport("advapi32.dll")]
    static extern bool QueryServiceStatusEx(IntPtr service,int level,[System.Runtime.InteropServices.Out] int[] status,int size,out int needed);
    [System.Runtime.InteropServices.DllImport("advapi32.dll")]
    static extern bool CloseServiceHandle(IntPtr handle);
    static int ServicePid(){
        var scm=OpenSCManager(null,null,1);
        var service=scm==0?0:OpenService(scm,"OpenVPNServiceInteractive",4);
        try{
            int[] status=new int[9];
            if(service==0||!QueryServiceStatusEx(service,0,status,36,out _)||status[1]!=4||status[7]<=0)
                throw new SafeError("OVPN_ENGINE_MISSING");
            return status[7];
        }finally{if(service!=0)CloseServiceHandle(service);if(scm!=0)CloseServiceHandle(scm);}
    }
    static void CheckEngine(string path,string hash){
        if(!File.Exists(path))throw new SafeError("OVPN_ENGINE_MISSING");
        using var stream=File.OpenRead(path);
        if(Convert.ToHexString(SHA256.HashData(stream))!=hash)throw new SafeError("ENGINE_HASH_MISMATCH");
    }
    // Only inline panel client material. Never forward includes, scripts or external paths.
    static void CheckDocument(string doc){
        string block="";
        foreach(var raw in doc.Split('\n')){
            var line=raw.Trim();
            if(raw.Length>250||raw.Contains('\0')||raw.TrimEnd('\r').Contains('\r'))throw new SafeError("INVALID_IMPORT");
            if(block!=""){
                if(line==block){block="";continue;}
                if(line.Contains('<')||line.Contains('>'))throw new SafeError("INVALID_IMPORT");
                continue;
            }
            if(line is "<ca>" or "<cert>" or "<key>" or "<tls-crypt>" or "<tls-auth>"){block="</"+line[1..];continue;}
            if(line==""||line.StartsWith('#')||line.StartsWith(';'))continue;
            if(!System.Text.RegularExpressions.Regex.IsMatch(line,@"^(client|tls-client|dev tun|proto (tcp-client|udp|tcp)|nobind|persist-key|persist-tun|remote [A-Za-z0-9.:-]+ [0-9]{1,5}( (tcp-client|udp))?|remote-cert-tls server|verify-x509-name [A-Za-z0-9._-]+ name|tls-version-min 1\.[23]|(data-ciphers|cipher|auth) [A-Za-z0-9:_-]+|allow-compression no|key-direction [01]|resolv-retry infinite|verb [0-4]|block-outside-dns)$"))
                throw new SafeError("INVALID_IMPORT");
        }
        if(block!=""||!doc.Split('\n').Any(x=>x.Trim()=="remote-cert-tls server"))throw new SafeError("INVALID_IMPORT");
    }
    // Windows can report the DCO link up before duplicate address detection
    // and DNS configuration finish. Only consider the selected interface.
    static async Task WaitForOpenVpnNetwork(Guid device, OpenVpnManagement session, ServiceEngine engine,
        CancellationToken cancellation)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(12))
        {
            cancellation.ThrowIfCancellationRequested();
            if (engine.HasExited || session.State != "CONNECTED")
                throw new SafeError("OVPN_HANDSHAKE_FAILED");

            var properties = TunTrafficProbe.FindTunnel(device);
            if (properties != null && properties.UnicastAddresses.Any(address =>
                    TunTrafficProbe.PreferredTunnelAddress(address) &&
                    (session.TunnelAddress == null || address.Address.Equals(session.TunnelAddress))) &&
                properties.DnsAddresses.Any(address => !IPAddress.IsLoopback(address) &&
                    !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any)))
                return;

            await Task.Delay(200, cancellation);
        }
        throw new SafeError("OVPN_NETWORK_NOT_READY");
    }

    async Task<AgentReply> ConnectOpenVpn(Profile profile, CancellationToken ct)
    {
        CheckDocument(profile.OvpnConfig);
        var bin=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"OpenVPN","bin");
        var exe=Path.Combine(bin,"openvpn.exe");
        CheckEngine(exe,EngineHash);
        CheckEngine(Path.Combine(bin,"openvpnserv.exe"),ServiceHash);
        int pid=ServicePid();
        var reservation = new TcpListener(IPAddress.Loopback, 0);
        reservation.Start();
        int port = ((IPEndPoint)reservation.LocalEndpoint).Port;
        reservation.Stop();
        string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var clock = Stopwatch.StartNew();
        try
        {
            // Restrict the exception to the one disconnected DCO device selected for this session.
            var eligible=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(a=>a.Description=="OpenVPN Data Channel Offload" && a.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Down).ToArray();
            if(eligible.Length!=1||!Guid.TryParse(eligible[0].Id,out var device))throw new SafeError("OVPN_ENGINE_MISSING");
            OwnedOpenVpnAdapter=eligible[0].Id;
            ephemeral=new EphemeralConfig(profile.OvpnConfig.Trim()+"\nwindows-driver ovpn-dco\ndev-node "+device.ToString("B").ToUpperInvariant()+"\nauth-nocache\nconnect-timeout 25\nconnect-retry-max 1\nblock-outside-dns\nmanagement-signal\nremap-usr1 SIGTERM\n");
            var options=$"--config \"{Path.GetFileName(ephemeral.Path)}\" --management 127.0.0.1 {port} stdin --management-query-passwords --management-hold";
            // Do disk work before connecting: the service has a short startup-data deadline.
            using var startup=CancellationTokenSource.CreateLinkedTokenSource(ct);
            startup.CancelAfter(TimeSpan.FromSeconds(20));
            vpnPipe=new(".",@"openvpn\service",System.IO.Pipes.PipeDirection.InOut,System.IO.Pipes.PipeOptions.Asynchronous,System.Security.Principal.TokenImpersonationLevel.Impersonation);
            await vpnPipe.ConnectAsync(5000,startup.Token);
            PipePeer28.RequireServer(vpnPipe.SafePipeHandle,pid);
            vpnPipe.ReadMode=System.IO.Pipes.PipeTransmissionMode.Message;
            var message=System.Text.Encoding.Unicode.GetBytes($"{Path.GetDirectoryName(ephemeral.Path)}\0{options}\0{password}\n\0");
            try{await vpnPipe.WriteAsync(message,startup.Token);}finally{CryptographicOperations.ZeroMemory(message);}
            var answer=new byte[4096];
            int length=await vpnPipe.ReadAsync(answer,startup.Token);
            var fields=System.Text.Encoding.Unicode.GetString(answer,0,length).Split('\n');
            if(fields.Length<3||fields[0]!="0x00000000"||!fields[1].StartsWith("0x")||!int.TryParse(fields[1].AsSpan(2),System.Globalization.NumberStyles.HexNumber,null,out int child))
                throw new SafeError("OVPN_HANDSHAKE_FAILED");
            openvpn=new ServiceEngine(child,exe);
            // The Interactive Service grants query/terminate, not job assignment.
            // A lost management socket signals termination via remap-usr1.
            management = await OpenVpnManagement.Attach(port, password, ct);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(39));
            await management.WaitFor("CONNECTED", () => openvpn is { HasExited: false }, TimeSpan.FromSeconds(39), deadline.Token);
            await WaitForOpenVpnNetwork(device, management, openvpn, ct);
            // The engine has parsed the document; the copy on disk is no longer needed.
            ephemeral.Dispose(); ephemeral = null;
            openvpn.Watch(()=>OnCoreExit(null,EventArgs.Empty));
            if (openvpn.HasExited) throw new SafeError("CORE_EXITED");
            return new() { State = "connected", TunActive = true, TunnelEstablished = true, ElapsedMs = clock.ElapsedMilliseconds };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { Stop(); throw; }
        catch (OperationCanceledException) { Stop(); throw new SafeError("OVPN_TIMEOUT"); }
        catch (SafeError) { Stop(); throw; }
        catch { Stop(); throw new SafeError("OVPN_HANDSHAKE_FAILED"); }

    }
}
