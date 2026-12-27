using System.Diagnostics;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

public sealed class AgentClient : IDisposable, IAsyncDisposable
{
    readonly Process process;
    readonly object closeLock=new();
    Task<bool>? cleanup;
    int ended;
    volatile bool managedNetwork;
    readonly SemaphoreSlim gate=new(1,1);
    public event Action<AgentReply>? StageChanged;
    public AgentClient():this(Launch()){}
    AgentClient(Process worker)
    {
        process=worker;
        _=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
    }
    static Process Launch()
    {
        string path=Path.Combine(AppContext.BaseDirectory,"Rovunet.Agent"+(OperatingSystem.IsWindows()?".exe":""));
        if(!File.Exists(path))throw new SafeError("MAC_AGENT_MISSING");
        return Process.Start(new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"--stdio"}})??throw new SafeError("CORE_START_FAILED");
    }
    public async Task<AgentReply> Send(AgentCommand command,CancellationToken ct=default)
    {
        await gate.WaitAsync(ct);
        try{
            if(Volatile.Read(ref ended)!=0)throw new SafeError("CORE_EXITED");
            managedNetwork|=command.SystemProxy||command.SystemTun||command.Action=="proxy-recover";
            await Wire.Write(process.StandardInput.BaseStream,command,ct).ConfigureAwait(false);
            while(true){var reply=await Wire.Read<AgentReply>(process.StandardOutput.BaseStream,ct).ConfigureAwait(false);if(reply.State=="engine-started"){StageChanged?.Invoke(reply);continue;}return reply;}
        }catch(SafeError){throw;}catch(OperationCanceledException){await DisposeAsync().ConfigureAwait(false);throw;}catch{throw new SafeError("CORE_EXITED");}finally{gate.Release();}
    }
    internal void EndSession(){
        if(Interlocked.Exchange(ref ended,1)!=0)return;
        try{process.StandardInput.Close();}catch(InvalidOperationException){}catch(IOException){}
    }

    // One orderly EOF per worker. The agent owns network recovery and has its
    // own time limits. Never wait for the process on the window thread.
    Task<bool> Finish(){
        lock(closeLock)return cleanup??=Task.Run(()=>{
            EndSession();
            try{
                if(process.WaitForExit(managedNetwork?25000:3500))return process.ExitCode==0;
                EngineProcess.Terminate(process);
                process.WaitForExit(1000);
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}
            finally{process.Dispose();}
            return false;
        });
    }

    internal async Task<string> StopAsync(bool interrupt,string pending)
    {
        string error="";
        try{
            // A probe might own the pipe indefinitely. Closing stdin cancels the
            // operation in the worker without sharing a frame with its reader.
            if(!interrupt&&gate.CurrentCount!=0){
                var reply=await Send(new(){Action="stop"}).WaitAsync(TimeSpan.FromSeconds(managedNetwork?25:5));
                error=reply.Error;
            }
        }catch(Exception e)when(e is TimeoutException or SafeError or OperationCanceledException){error=pending;}
        if(!await Finish()&&error.Length==0)error=pending;
        return error;
    }
    public async ValueTask DisposeAsync()=>_=await Finish().ConfigureAwait(false);
    public void Dispose()=>Finish().GetAwaiter().GetResult();
}
