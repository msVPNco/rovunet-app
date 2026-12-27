using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Rovunet.Setup;

internal static class ClosePrevious
{
    delegate bool EnumWindow(IntPtr hwnd,IntPtr parameter);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindow callback,IntPtr parameter);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr result);

    internal static async Task Run(string destination)
    {
        if(!InstallTransaction.IsUpgrade(destination))return;
        string target=Path.GetFullPath(Path.Combine(destination,"Rovunet.exe"));
        foreach(var process in Process.GetProcessesByName("Rovunet"))
        using(process)
        {
            string? executable;
            try { executable=process.MainModule?.FileName; }
            catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // A window can only be signalled after verifying its image path.
                // The install transaction preflights any executable still in use.
                continue;
            }
            if(executable==null || !Path.GetFullPath(executable).Equals(target,StringComparison.OrdinalIgnoreCase))continue;

            var deadline=Stopwatch.StartNew();
            var limit=TimeSpan.FromSeconds(20);
            while(!process.HasExited)
            {
                var remaining=limit-deadline.Elapsed;
                if(remaining<=TimeSpan.Zero)throw new InstallProblem("desktopExit");

                // WPF's hidden session window may be created after the process
                // becomes visible. Enumerate again until it receives the query.
                var windows=new List<IntPtr>();
                EnumWindows((hwnd,_)=>{
                    GetWindowThreadProcessId(hwnd,out uint id);
                    if(id==process.Id)windows.Add(hwnd);
                    return true;
                },IntPtr.Zero);
                foreach(var hwnd in windows)
                {
                    if(process.HasExited||deadline.Elapsed>=limit)break;
                    GetWindowThreadProcessId(hwnd,out uint id);
                    if(id==process.Id)
                        SendMessageTimeout(hwnd,0x11,IntPtr.Zero,new IntPtr(1),2,750,out _);
                }
                if(!process.HasExited)await Task.Delay(250);
            }
        }
        // The Agent restores the session on pipe loss, after the UI exits.
        // Do not race recovery, kill another installation or signal by name.
        string agent=Path.GetFullPath(Path.Combine(destination,"Rovunet.Agent.exe"));
        using var drain=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        foreach(var worker in Process.GetProcessesByName("Rovunet.Agent"))using(worker){
            try{
                if(!string.Equals(worker.MainModule?.FileName,agent,StringComparison.OrdinalIgnoreCase))continue;
                await worker.WaitForExitAsync(drain.Token);
            }catch(InvalidOperationException){/* Process has exited. */}
            catch(System.ComponentModel.Win32Exception){/* Exclusive file preflight below is authoritative. */}
            catch(OperationCanceledException){throw new InstallProblem("appRunning");}
        }
    }
}
