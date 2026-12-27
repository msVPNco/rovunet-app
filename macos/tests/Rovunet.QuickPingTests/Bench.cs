using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

// Strictly loopback workload. The echo check measures scheduling, not HTTPS latency.
static class Bench
{
    internal static async Task Run(int? pairSize=null)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(128);
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        using var closed=new TcpListener(IPAddress.Loopback,0);
        closed.Start(); int refused=((IPEndPoint)closed.LocalEndpoint).Port; closed.Stop();
        using var stop=new CancellationTokenSource();
        async Task Reply(TcpClient peer){
            using(peer)try{
                var io=peer.GetStream(); var data=new byte[1];
                await io.ReadExactlyAsync(data,stop.Token);
                await Task.Delay(data[0] switch{2=>36,3=>140,_=>7},stop.Token);
                if(data[0]==4)data[0]=255;
                await io.WriteAsync(data,stop.Token);
            }catch(Exception e)when(e is IOException or OperationCanceledException){}
        }
        var serve=Task.Run(async()=>{
            try{while(true)_=Reply(await listener.AcceptTcpClientAsync(stop.Token));}
            catch(OperationCanceledException){}
        });
        using var proc=Process.GetCurrentProcess();
        // The baseline may be loaded alongside this runner. Read its field at
        // runtime so the C# compiler cannot inline the new concurrency limit.
        int workers=(int)typeof(CollectionTestPolicy).GetField(nameof(CollectionTestPolicy.MaximumParallelTcpProbes))!.GetRawConstantValue()!;
        foreach(var n in pairSize is {} size?new[]{size}:new[]{120,500}){
            var paths=Enumerable.Range(0,n).Select(i=>new Profile{Id=i.ToString()}).ToArray();
            for(int round=0;round<(pairSize==null?5:1);round++)foreach(var warm in new[]{false,true}){
                long first=0;int attempts=0,fp=0,fn=0,timeouts=0;
                async Task<bool> Probe(Profile p,CancellationToken cancel){
                    Interlocked.Increment(ref attempts);
                    byte kind=(byte)(int.Parse(p.Id)%5);
                    using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                    deadline.CancelAfter(80);
                    bool pass=false;
                    try{
                        using var peer=new TcpClient();
                        await peer.ConnectAsync(IPAddress.Loopback,kind==1?refused:port,deadline.Token);
                        var io=peer.GetStream();await io.WriteAsync(new byte[]{kind},deadline.Token);
                        var data=new byte[1];await io.ReadExactlyAsync(data,deadline.Token);pass=data[0]==kind;
                    }catch(OperationCanceledException)when(!cancel.IsCancellationRequested){Interlocked.Increment(ref timeouts);}
                    catch(Exception ex)when(ex is IOException or SocketException){}
                    Interlocked.CompareExchange(ref first,Stopwatch.GetTimestamp(),0);
                    if(pass&&kind is not (0 or 2))Interlocked.Increment(ref fp);
                    if(!pass&&kind is 0 or 2)Interlocked.Increment(ref fn);
                    return pass;
                }
                var cpu=proc.TotalProcessorTime;
                long start=Stopwatch.GetTimestamp();
                var result=await CollectionTestPolicy.Run(paths,false,Probe,_=>Task.FromResult(false),(_,_)=>{},stop.Token,_=>true);
                double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                proc.Refresh();
                var used=(proc.TotalProcessorTime-cpu).TotalMilliseconds;
                using var cancel=new CancellationTokenSource();
                var task=CollectionTestPolicy.Run(paths,false,async(_,ct)=>{await Task.Delay(500,ct);return false;},_=>Task.FromResult(false),(_,_)=>{},cancel.Token,_=>true);
                long t=Stopwatch.GetTimestamp();cancel.Cancel();
                try{await task;throw new Exception("cancel missed");}catch(OperationCanceledException){}
                double cancelMs=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                Console.WriteLine(JsonSerializer.Serialize(new{workers,n,round,warm,elapsed,first=Stopwatch.GetElapsedTime(start,first).TotalMilliseconds,attempts,result,timeouts,fp,fn,cancelMs,cpuMs=used,rss=proc.WorkingSet64}));
                if(attempts!=n||fp!=0||fn!=0||timeouts!=n/5||result!=2*n/5)throw new Exception("invalid probe run");
            }
        }
        stop.Cancel();await serve;
    }
}
