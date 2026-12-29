using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace Rovunet.Setup;

internal static class OpenVpnPrerequisite
{
    internal enum State { Unbundled, Needed, Ready, Conflict }

    const string ResourceName = "RovunetOpenVpnMsi";
    const string ServiceName = "OpenVPNServiceInteractive";
    const string MsiHash = "77B20C83628280422CA04D8979FF61E5871592283231B258EEC63AFD1E8F3BC3";
    const string EngineHash = "45C1E0DC48EF98FB6B13B5907F32BC8CECFB58F774218F3232D4AB272E66468C";
    const string ServiceHash = "653B5BB9DB72B110EE5BF3B34D39FF99B6D95112A4E6EE403B37238A90355F3E";
    static string Bin => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpenVPN", "bin");
    static string Engine => Path.Combine(Bin, "openvpn.exe");
    static string InteractiveService => Path.Combine(Bin, "openvpnserv.exe");

    internal static State Status()
    {
        if (Assembly.GetExecutingAssembly().GetManifestResourceInfo(ResourceName) == null)
            return State.Unbundled;
        try
        {
            using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName);
            if (service != null && !string.Equals(
                    (service.GetValue("ImagePath") as string)?.Trim().Trim('"'),
                    InteractiveService, StringComparison.OrdinalIgnoreCase))
                return State.Conflict;

            bool enginePresent = File.Exists(Engine);
            bool servicePresent = File.Exists(InteractiveService);
            if ((enginePresent && !Matches(Engine, EngineHash)) ||
                (servicePresent && !Matches(InteractiveService, ServiceHash)))
                return State.Conflict;

            using var installation = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\OpenVPN");
            if (installation?.GetValue("exe_path") is string installedPath &&
                !string.Equals(installedPath.Trim('"'), Engine, StringComparison.OrdinalIgnoreCase))
                return State.Conflict;

            return enginePresent && servicePresent && DriverPresent() && ServiceRunning(false)
                ? State.Ready : State.Needed;
        }
        catch (IOException) { return State.Conflict; }
        catch (UnauthorizedAccessException) { return State.Conflict; }
        catch (NetworkInformationException) { return State.Needed; }
    }

    static bool DriverPresent() => NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
        adapter.Description.Equals("OpenVPN Data Channel Offload", StringComparison.Ordinal) &&
        adapter.OperationalStatus != OperationalStatus.NotPresent);

    static bool Matches(string path, string expected)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)) == expected;
    }

    internal static async Task Ensure()
    {
        var existing = Status();
        if (existing == State.Ready) return;
        if (existing == State.Conflict) throw new InstallProblem("openVpnConflict");
        if (existing == State.Unbundled || !InstallService.Elevated) throw new InstallProblem("openVpnFailed");

        // Recover a stopped service when the requested package is already installed.
        if (File.Exists(Engine) && File.Exists(InteractiveService) && DriverPresent())
        {
            _ = ServiceRunning(true);
            if (await WaitUntilReady()) return;
        }

        string directory = InstallService.CreateStagingDirectory("Rovunet-openvpn-");
        string package = Path.Combine(directory, "OpenVPN-2.7.10-I001-amd64.msi");
        try
        {
            using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
                ?? throw new InstallProblem("openVpnFailed");
            using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await resource.CopyToAsync(output);

            // Match the exact Authenticode-verified input and keep it immutable
            // while Windows Installer consumes it from the administrator-only directory.
            using var verified = new FileStream(package, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexString(await SHA256.HashDataAsync(verified)) != MsiHash)
                throw new InstallProblem("openVpnFailed");

            using var install = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true,
                ArgumentList = { "/i", package, "/quiet", "/norestart",
                    "ADDLOCAL=OpenVPN,OpenVPN.Service,Drivers,Drivers.OvpnDco" }
            }) ?? throw new InstallProblem("openVpnFailed");
            await install.WaitForExitAsync();
            if (install.ExitCode is 3010 or 1641) throw new InstallProblem("openVpnRestart");
            if (install.ExitCode != 0) throw new InstallProblem("openVpnFailed", install.ExitCode);

            _ = ServiceRunning(true);
            if (!await WaitUntilReady()) throw new InstallProblem("openVpnFailed");
        }
        finally
        {
            try { File.Delete(package); Directory.Delete(directory); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    static async Task<bool> WaitUntilReady()
    {
        var clock = Stopwatch.StartNew();
        do
        {
            if (Status() == State.Ready) return true;
            await Task.Delay(250);
        } while (clock.Elapsed < TimeSpan.FromSeconds(10));
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ServiceStatus
    {
        public uint Type, State, Accepted, Exit, ServiceExit, Checkpoint, WaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr OpenService(IntPtr manager, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool QueryServiceStatus(IntPtr service, out ServiceStatus status);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool StartService(IntPtr service, uint argumentCount, IntPtr arguments);
    [DllImport("advapi32.dll")]
    static extern bool CloseServiceHandle(IntPtr handle);

    static bool ServiceRunning(bool startIfStopped)
    {
        var manager = OpenSCManager(null, null, 1);
        if (manager == IntPtr.Zero) return false;
        IntPtr service = IntPtr.Zero;
        try
        {
            service = OpenService(manager, ServiceName, startIfStopped ? 0x14u : 4u);
            if (service == IntPtr.Zero || !QueryServiceStatus(service, out var status)) return false;
            if (status.State == 4) return true;
            if (startIfStopped && status.State == 1) _ = StartService(service, 0, IntPtr.Zero);
            return false;
        }
        finally
        {
            if (service != IntPtr.Zero) CloseServiceHandle(service);
            CloseServiceHandle(manager);
        }
    }
}

