using System.Diagnostics;
using System.Net;
using System.Net.Http;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Desktop;

// QA-only, invoked from the existing GitHub Actions-only installed TUN test.
// The upstream SOCKS session is identical before and during TUN routing.
public sealed partial class MainWindow
{
    Func<AgentReply,Task>? beforeTunPerformance24;
    const int TunPerfBytes24=2*1024*1024;
    sealed record TunPerfSample24(string Phase,int Bytes,long HeadersMs,long FirstByteMs,long TotalMs,double Mbps,string Error)
    {
        public bool Passed=>Bytes==TunPerfBytes24&&Error.Length==0;
    }
    sealed record TunPerfCase24(string Kind,bool Udp)
    {
        public List<TunPerfSample24> Samples{get;}=[];
        double Rate(string phase)=>Samples.Where(s=>s.Phase==phase&&s.Passed).Select(s=>s.Mbps).DefaultIfEmpty(0).Average();
        bool Complete(string phase)=>Samples.Count(s=>s.Phase==phase&&s.Passed)==2;
        public double SocksBeforeMbps=>Rate("socks-before");
        public double SocksDuringMbps=>Rate("socks-during");
        public double TunMbps=>Rate("tun");
        public string Verdict=>!Complete("socks-before")||SocksBeforeMbps<1?"baseline-inconclusive":
            !Complete("socks-during")?"upstream-during-tun-failed":
            !Complete("tun")?"tun-transfer-failed":
            SocksDuringMbps<SocksBeforeMbps*0.5?"upstream-during-tun-slow":
            TunMbps<SocksDuringMbps*0.5||TunMbps<SocksBeforeMbps*0.5?"tun-path-slow":"pass";
        public bool Passed=>Verdict=="pass";
    }

    static async Task<TunPerfSample24> MeasureTun24(string phase,int socksPort)
    {
        int bytes=0;long headers=0,firstByte=0;
        var clock=Stopwatch.StartNew();
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try{
            bool tun=phase=="tun";
            if(socksPort is <1024 or >65535)throw new IOException("Missing upstream socket");
            using var handler=new SocketsHttpHandler{
                UseProxy=!tun,Proxy=tun?null:new WebProxy("socks5://127.0.0.1:"+socksPort),
                AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.None,
                ConnectTimeout=TimeSpan.FromSeconds(12)
            };
            if(tun)handler.ConnectCallback=TunTrafficProbe.Connect;
            using var web=new HttpClient(handler);
            using var request=new HttpRequestMessage(HttpMethod.Get,
                "https://speed.cloudflare.com/__down?bytes="+TunPerfBytes24+"&r="+Guid.NewGuid().ToString("N")){
                Version=HttpVersion.Version11,VersionPolicy=HttpVersionPolicy.RequestVersionExact
            };
            using var response=await web.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,stop.Token);
            headers=clock.ElapsedMilliseconds;
            if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("Unexpected HTTP status");
            if(response.Content.Headers.ContentLength is long length&&length!=TunPerfBytes24)throw new IOException("Unexpected body length");
            using var body=await response.Content.ReadAsStreamAsync(stop.Token);
            byte[] buffer=new byte[65536];
            while(bytes<=TunPerfBytes24){
                int n=await body.ReadAsync(buffer.AsMemory(0,Math.Min(buffer.Length,TunPerfBytes24+1-bytes)),stop.Token);
                if(n==0)break;
                if(bytes==0)firstByte=clock.ElapsedMilliseconds;
                bytes+=n;
            }
            if(bytes!=TunPerfBytes24)throw new IOException("Incomplete or oversized body");
            return Sample("");
        }catch(OperationCanceledException){return Sample("timeout");}
        catch(HttpRequestException e){return Sample("http-"+e.HttpRequestError);}
        catch(Exception e){return Sample(e.GetType().Name);}
        TunPerfSample24 Sample(string error){
            long elapsed=Math.Max(1,clock.ElapsedMilliseconds);
            return new(phase,bytes,headers,firstByte,elapsed,bytes*8.0/elapsed/1000,error);
        }
    }
}
