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

    internal async Task RunProbeBenchmark(string report)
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
            var members = Enumerable.Range(1, 100)
                .Select(i => Importer.Single($"socks5://127.0.0.1:{port}#Fixture-{i}")).ToList();
            foreach (var member in members)
            {
                member.CollectionId = "benchmark";
                member.CollectionName = "Benchmark";
            }
            data.LatencyUrl = "https://example.com/";
            data.OpenCollectionId = "benchmark";
            data.SelectedId = members[0].Id;
            foreach (bool quick in new[] { true, false })
            {
                for (int i = 0; i < 12; i++)
                {
                    data.Profiles = members.ToList();
                    data.PingMeasurements.Clear();
                    data.Measurements.Clear();
                    collectionRuns.Clear();
                    Build();
                    await Idle18();
                    probeBenchmarkBaseline = i % 2 == 0;
                    collectionProbeFixture = async (_, ct) =>
                    {
                        await Task.Delay(2, ct);
                        return new AgentReply { Verified = true, ElapsedMs = 2 };
                    };
                    var elapsed = Stopwatch.StartNew();
                    StartCollectionTest(members, 1, quick);
                    await collectionTask!.WaitAsync(TimeSpan.FromSeconds(35));
                    elapsed.Stop();
                    var result = collectionRuns["benchmark"];
                    if (result.Passed != members.Count || result.Completed != members.Count)
                        throw new InvalidOperationException($"Incomplete benchmark: {quick} {result.Passed} {result.Completed} {result.Error}");
                    if (i >= 2)
                        samples.Add(new { quick, baseline = probeBenchmarkBaseline, ms = elapsed.Elapsed.TotalMilliseconds,
                            result.Passed, result.Completed });
                }
            }
            File.WriteAllText(report, JsonSerializer.Serialize(samples));
        }
        finally
        {
            probeBenchmarkBaseline = false;
            collectionProbeFixture = null;
            storeSaveFixture28 = null;
            routingConnectFixture28 = null;
            stop.Cancel();
            await server;
        }
    }
}
