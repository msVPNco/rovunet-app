using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Rovunet.Core;

namespace Rovunet.Desktop;
public sealed partial class MainWindow
{
    bool probeBenchmarkBaseline;
    bool probeBenchmarkSequential;

    internal async Task RunProbeBenchmark(string report,bool live=false)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stop = new CancellationTokenSource();
        var server = Task.Run(async () =>
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    using var socket = await listener.AcceptTcpClientAsync(stop.Token);
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        });

        var samples = new List<object>();
        storeSaveFixture28 = () => { };
        routingConnectFixture28 = _ => Task.CompletedTask;
        try
        {
            List<Profile> members;
            if(live){
                var feed=await PublicFeed.Fetch(RovunetFreeCatalog.Url,stop.Token);
                members=feed.Body.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
                    .Where(line=>line.StartsWith("vless://",StringComparison.OrdinalIgnoreCase)).Take(12).Select(Importer.Single).ToList();
                if(members.Count<3)throw new InvalidOperationException("Insufficient verified Free paths for the benchmark.");
                data.ProbeFallbacks=false;
            }else{
                members=Enumerable.Range(1,100)
                    .Select(i=>Importer.Single($"vless://00000000-0000-4000-8000-000000000001@127.0.0.1:{port}?encryption=none&security=none&type=tcp#Fixture-{i}")).ToList();
            }
            foreach (var member in members)
            {
                member.CollectionId = "benchmark";
                member.CollectionName = "Benchmark";
            }
            data.LatencyUrl = "https://example.com/";
            data.OpenCollectionId = "benchmark";
            data.SelectedId = members[0].Id;
            foreach (bool quick in live ? new[] { false } : new[] { true, false })
            {
                for (int i = 0; i < (live?2:12); i++)
                {
                    data.Profiles = members.ToList();
                    data.PingMeasurements.Clear();
                    data.Measurements.Clear();
                    collectionRuns.Clear();
                    Build();
                    await Idle18();
                    bool baseline = i % 2 == 0;
                    probeBenchmarkBaseline = quick && baseline;
                    probeBenchmarkSequential = !quick && baseline;
                    int probesInFlight=0, peakProbes=0;
                    var retryOnce=members.Take(2).Select(p=>p.Id).ToHashSet();
                    collectionProbeFixture = live ? null : async (p, ct) =>
                    {
                        peakProbes=Math.Max(peakProbes,++probesInFlight);
                        try{
                            await Task.Delay(30, ct);
                            if(!baseline&&retryOnce.Remove(p.Id))return new AgentReply {Error="TEST_TIMEOUT"};
                            return new AgentReply { Verified = true, ElapsedMs = 30 };
                        }
                        finally{probesInFlight--;}
                    };
                    var elapsed = Stopwatch.StartNew();
                    StartCollectionTest(members, 1, quick);
                    await collectionTask!.WaitAsync(TimeSpan.FromSeconds(live?250:35));
                    elapsed.Stop();
                    var result = collectionRuns["benchmark"];
                    if ((!live&&result.Passed != members.Count) || result.Completed != members.Count)
                        throw new InvalidOperationException($"Incomplete benchmark: {quick} {result.Passed} {result.Completed} {result.Error}");
                    if(!live&&!quick&&(peakProbes!=(baseline?1:3)||result.SequentialRetries!=(baseline?0:2)))
                        throw new InvalidOperationException($"Unexpected probe concurrency or retries: {peakProbes}, {result.SequentialRetries}");
                    if (live || i >= 2)
                        samples.Add(new { live, quick, baseline, ms = elapsed.Elapsed.TotalMilliseconds,
                            result.Passed, result.Completed,result.SequentialRetries, peakProbes=live?(int?)null:peakProbes });
                }
            }
            File.WriteAllText(report, JsonSerializer.Serialize(samples));
        }
        finally
        {
            if(currentCollection is {Running:true})CancelCollectionTest();
            probeBenchmarkBaseline = false;
            probeBenchmarkSequential = false;
            collectionProbeFixture = null;
            storeSaveFixture28 = null;
            routingConnectFixture28 = null;
            stop.Cancel();
            await server;
        }
    }
}
