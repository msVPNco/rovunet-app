using System.ComponentModel;
using System.IO;
using Microsoft.Win32.SafeHandles;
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

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeWaitHandle OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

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
            !image.Equals(expected, StringComparison.OrdinalIgnoreCase)) throw new InstallProblem("networkServiceStop",87);

        IntPtr manager = OpenSCManagerW(IntPtr.Zero, IntPtr.Zero, 1);
        if (manager == IntPtr.Zero) throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());
        IntPtr service = OpenServiceW(manager, Name, 0x34); // Query status, start, stop.
        if (service == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            CloseServiceHandle(manager);
            if (error == NoSuchService) return null;
            throw new InstallProblem("networkServiceStop", error);
        }

        var lease = new NetworkServiceUpgrade(manager, service);
        try
        {
            // Start, stop and final process teardown are separate SCM phases.
            // Query again after each wait, including a delayed continuation,
            // before treating the operation as timed out.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var current = lease.Query();
            while (current.Status.State == StartPending)
            {
                if (clock.ElapsedMilliseconds >= 45000) throw new InstallProblem("networkServiceStop",1460);
                await Task.Delay(150).ConfigureAwait(false);
                current = lease.Query();
            }
            if (current.Status.State == Stopped) { lease.wasStopped=true; return lease; }

            uint previousPid=current.Pid;
            using var previousProcess = OpenPreviousProcess(previousPid);
            if (current.Status.State != StopPending)
            {
                if (current.Status.State != Running)
                    throw new InstallProblem("networkServiceStop");
                bool accepted = ControlService(service, 1, out _);
                int error = accepted ? 0 : Marshal.GetLastWin32Error();
                current = lease.Query();
                if (!accepted && current.Status.State is not (Stopped or StopPending))
                    throw new InstallProblem("networkServiceStop", error);
            }

            clock.Restart();
            while (current.Status.State != Stopped)
            {
                if (current.Status.State is not (Running or StopPending) ||
                    current.Pid != 0 && current.Pid != previousPid)
                    throw new InstallProblem("networkServiceStop",1061);
                if (clock.ElapsedMilliseconds >= 60000) throw new InstallProblem("networkServiceStop",1460);
                await Task.Delay(150).ConfigureAwait(false);
                current = lease.Query();
            }
            if (current.Status.Win32Exit != 0)
                throw new InstallProblem("networkServiceStop", (int)current.Status.Win32Exit);
            if (previousProcess != null)
            {
                uint result = await Task.Run(()=>WaitForSingleObject(previousProcess,30000)).ConfigureAwait(false);
                if(result==258)throw new InstallProblem("networkServiceStop",1460);
                if (result != 0) throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());
            }
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }

    ServiceProcessStatus Query() => QueryServiceStatusEx(service, 0, out var status, Marshal.SizeOf<ServiceProcessStatus>(), out _)
        ? status : throw new InstallProblem("networkServiceStop", Marshal.GetLastWin32Error());

    static SafeWaitHandle? OpenPreviousProcess(uint pid)
    {
        if (pid == 0) return null;
        const uint synchronize = 0x00100000;
        const int invalidParameter = 87;
        var handle = OpenProcess(synchronize, false, pid);
        if (!handle.IsInvalid) return handle;
        int error = Marshal.GetLastWin32Error();
        handle.Dispose();
        if (error == invalidParameter) return null; // Previous process already exited.
        throw new InstallProblem("networkServiceStop", error);
    }

    bool wasStopped;
    public void RequireRunning()
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        ServiceProcessStatus current;
        while((current=Query()).Status.State==StartPending && clock.ElapsedMilliseconds<35000)Thread.Sleep(150);
        if (current.Status.State != Running||current.Pid==0) throw new InstallProblem("networkServiceStop",
            current.Status.Win32Exit==0?1460:(int)current.Status.Win32Exit);
    }

    public void ResumeAfterRollback()
    {
        if (wasStopped)return;
        if (Query().Status.State == Stopped && !StartServiceW(service, 0, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        RequireRunning();
    }

    public void Dispose()
    {
        CloseServiceHandle(service);
        CloseServiceHandle(manager);
    }
}
