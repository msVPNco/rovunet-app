using System.ComponentModel;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Rovunet.Setup;

internal sealed class NetworkServiceUpgrade : IDisposable
{
    const string Name = "RovunetNetwork";
    const uint Stopped = 1, StartPending = 2, StopPending = 3, Running = 4;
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
    static extern bool ControlService(IntPtr service, uint control, out ServiceStatus status);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool StartServiceW(IntPtr service, uint argumentCount, IntPtr arguments);
    [DllImport("advapi32.dll")]
    static extern bool CloseServiceHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    struct ServiceProcessStatus
    {
        public ServiceStatus Status;
        public uint Pid, Flags;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool QueryServiceStatusEx(IntPtr service, int level, out ServiceProcessStatus status, int size, out int needed);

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
        if (manager == IntPtr.Zero) throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());
        IntPtr service = OpenServiceW(manager, Name, 0x34); // Query status, start, stop.
        if (service == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            CloseServiceHandle(manager);
            if (error == NoSuchService) return null;
            throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());
        }

        var lease = new NetworkServiceUpgrade(manager, service);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var current = lease.Query();
            while (current.Status.State == StartPending)
            {
                await Task.Delay(150, timeout.Token);
                current = lease.Query();
            }
            if (current.Status.State == Stopped) { lease.Dispose(); return null; }

            using var previousProcess = OpenProcess(current.Pid);
            if (current.Status.State != StopPending)
            {
                if (current.Status.State != Running)
                    throw new InstallProblem("networkServiceStop");
                if (!ControlService(service, 1, out _))
                {
                    int error = Marshal.GetLastWin32Error();
                    current = lease.Query();
                    if (current.Status.State is not (Stopped or StopPending))
                        throw new InstallProblem("networkServiceStop", error);
                }
            }

            while (current.Status.State != Stopped)
            {
                await Task.Delay(150, timeout.Token);
                current = lease.Query();
            }
            if (current.Status.Win32Exit != 0)
                throw new InstallProblem("networkServiceStop", (int)current.Status.Win32Exit);
            if (previousProcess != null) await previousProcess.WaitForExitAsync(timeout.Token);
            return lease;
        }
        catch (OperationCanceledException) { lease.Dispose(); throw new InstallProblem("networkServiceStop", 1460); }
        catch { lease.Dispose(); throw; }
    }

    ServiceProcessStatus Query() => QueryServiceStatusEx(service, 0, out var status, Marshal.SizeOf<ServiceProcessStatus>(), out _)
        ? status : throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());

    static Process? OpenProcess(uint pid)
    {
        if (pid == 0) return null;
        Process process;
        try { process = Process.GetProcessById((int)pid); }
        catch (ArgumentException) { return null; }
        try { _ = process.SafeHandle; return process; }
        catch (InvalidOperationException) { process.Dispose(); return null; }
        catch (Win32Exception error) { process.Dispose(); throw new InstallProblem("networkServiceStop", error.NativeErrorCode); }
    }

    public void RequireRunning()
    {
        if (Query().Status.State != Running) throw new InstallProblem("failed");
    }

    public void ResumeAfterRollback()
    {
        if (Query().Status.State == Stopped && !StartServiceW(service, 0, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose()
    {
        CloseServiceHandle(service);
        CloseServiceHandle(manager);
    }
}
