using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Rovunet.Setup;

internal sealed class NetworkServiceUpgrade : IDisposable
{
    const string Name = "RovunetNetwork";
    const uint Stopped = 1, Running = 4;
    const int NoSuchService = 1060;
    readonly IntPtr manager;
    readonly IntPtr service;

    [StructLayout(LayoutKind.Sequential)]
    struct ServiceStatus
    {
        public uint Type, State, Accepted, Win32Exit, SpecificExit, Checkpoint, WaitHint;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern IntPtr OpenSCManagerW(IntPtr machine, IntPtr database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr OpenServiceW(IntPtr manager, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool QueryServiceStatus(IntPtr service, out ServiceStatus status);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool ControlService(IntPtr service, uint control, out ServiceStatus status);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool StartServiceW(IntPtr service, uint argumentCount, IntPtr arguments);
    [DllImport("advapi32.dll")]
    static extern bool CloseServiceHandle(IntPtr handle);

    NetworkServiceUpgrade(IntPtr manager, IntPtr service)
    {
        this.manager = manager;
        this.service = service;
    }

    public static async Task<NetworkServiceUpgrade?> StopOwned(string destination)
    {
        if (!InstallService.Elevated || !InstallService.MachinePath(destination)) return null;
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name);
        if (key == null) return null;
        string expected = "\"" + Path.Combine(destination, "Rovunet.NetworkBroker.exe") + "\" --service";
        if (key.GetValue("ImagePath") is not string image ||
            !image.Equals(expected, StringComparison.OrdinalIgnoreCase)) return null;

        IntPtr manager = OpenSCManagerW(IntPtr.Zero, IntPtr.Zero, 1);
        if (manager == IntPtr.Zero) throw new InstallProblem("appRunning");
        IntPtr service = OpenServiceW(manager, Name, 0x34); // Query status, start, stop.
        if (service == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            CloseServiceHandle(manager);
            if (error == NoSuchService) return null;
            throw new InstallProblem("appRunning");
        }

        var lease = new NetworkServiceUpgrade(manager, service);
        try
        {
            var status = lease.Query();
            if (status.State == Stopped) { lease.Dispose(); return null; }
            if (status.State != Running || !ControlService(service, 1, out _))
                throw new InstallProblem("appRunning");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            do
            {
                await Task.Delay(150, timeout.Token);
                status = lease.Query();
            } while (status.State != Stopped);
            if (status.Win32Exit != 0) throw new InstallProblem("appRunning");
            return lease;
        }
        catch (OperationCanceledException) { lease.Dispose(); throw new InstallProblem("appRunning"); }
        catch { lease.Dispose(); throw; }
    }

    ServiceStatus Query() => QueryServiceStatus(service, out var status)
        ? status : throw new InstallProblem("appRunning");

    public void RequireRunning()
    {
        if (Query().State != Running) throw new InstallProblem("failed");
    }

    public void ResumeAfterRollback()
    {
        if (Query().State == Stopped && !StartServiceW(service, 0, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose()
    {
        CloseServiceHandle(service);
        CloseServiceHandle(manager);
    }
}
