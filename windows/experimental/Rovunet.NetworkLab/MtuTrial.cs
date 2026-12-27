using System.Diagnostics;
using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.NetworkLab;

internal static class MtuTrial
{
    const string PreferenceName = "tun-mtu.dpapi";
    static string PreferenceDirectory => Path.Combine(PrivateStore.Root, "NetworkLab");
    static readonly IPAddress[] EchoHosts = [IPAddress.Parse("198.18.0.10"), IPAddress.Parse("2001:db8:1::10")];

    internal sealed record Preference(string Network, string[] Peers, bool Udp, int Mtu)
    {
        public int Match(string network, string[] peers, bool udp) =>
            network == Network && Peers != null && peers.SequenceEqual(Peers, StringComparer.Ordinal) &&
            udp == Udp && TunPlan29.MtuCandidates.Contains(Mtu) ? Mtu : 0;
    }

    sealed record Attempt(int Mtu, int Ipv4Mtu, int Ipv6Mtu, string Error, NetworkProbe30.ProbeResult[] Probes)
    {
        public bool Passed => Error.Length == 0;
    }

    internal static string[] Peers(TunRequest29 request) =>
        TunPlan29.ValidateLab(request).Select(ip => ip.ToString()).Order(StringComparer.Ordinal).ToArray();

    internal static int SavedMtu(TunRequest29 request)
    {
        if (request.KillSwitch) return 0;
        try
        {
            var saved = PrivateStore.LoadFrom<Preference>(PreferenceDirectory, PreferenceName);
            return saved?.Match(NetworkEnvironment30.Read(), Peers(request), request.EnableUdp) ?? 0;
        }
        catch (SafeError) { return 0; }
        catch (NetworkInformationException) { return 0; }
    }

    static Task<NetworkProbe30.ProbeResult[]> Probe(bool udp)
    {
        var probes = EchoHosts.Select(ip => NetworkProbe30.Probe(ip, 18880, true));
        if (udp) probes = probes.Concat(EchoHosts.Select(ip => NetworkProbe30.Probe(ip, 18881, false)));
        return Task.WhenAll(probes);
    }

    static void RequireInactive(TunReply29 reply)
    {
        if (reply.Error.Length != 0 || reply.State != "inactive" || reply.Session != Guid.Empty || reply.ProtectionInstalled || reply.TunReady)
            throw new SafeError("LAB_MTU_INACTIVE_REQUIRED");
    }

    static async Task<(int Ipv4, int Ipv6)> ReadAdapterMtu(int expected, CancellationToken stop)
    {
        var clock = Stopwatch.StartNew();
        (int ipv4, int ipv6) applied;
        do
        {
            var adapter = NetworkInterface.GetAllNetworkInterfaces().SingleOrDefault(i =>
                i.Name == TunPlan29.Adapter && i.OperationalStatus == OperationalStatus.Up &&
                Guid.TryParse(i.Id, out var guid) && guid == TunPlan29.AdapterGuid);
            var properties = adapter?.GetIPProperties();
            applied = (properties?.GetIPv4Properties()?.Mtu ?? 0, properties?.GetIPv6Properties()?.Mtu ?? 0);
            if (applied == (expected, expected)) break;
            await Task.Delay(100, stop);
        }
        while (clock.Elapsed < TimeSpan.FromSeconds(2));
        return applied;
    }

    internal static async Task<int> Run(string root, NamedPipeClientStream pipe, TunRequest29 template)
    {
        if (template.KillSwitch) throw new SafeError("LAB_MTU_INACTIVE_REQUIRED");
        string[] peers = Peers(template);
        string epoch = NetworkEnvironment30.Read();
        var attempts = new List<Attempt>();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        async Task<TunReply29> Send(TunRequest29 request)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(50));
            try { return await ServiceClient30.Send(pipe, request, timeout.Token); }
            catch (Exception error) when (error is IOException or OperationCanceledException)
            {
                pipe.Dispose();
                throw;
            }
        }

        Task<TunReply29> Status() => Send(new() { Session = Guid.NewGuid() });
        void RequireSameNetwork()
        {
            if (NetworkEnvironment30.Read() != epoch) throw new SafeError("LAB_MTU_NETWORK_CHANGED");
        }

        async Task StopOwned(Guid session)
        {
            // Only our session may be stopped, even if the start reply was lost.
            var request = new TunRequest29 { Action = "stop", Session = session };
            if (pipe.IsConnected)
            {
                try { RequireInactive(await Send(request)); return; }
                catch (Exception error) when (error is IOException or OperationCanceledException) { }
            }

            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var recovery = await ServiceClient30.Open(root, deadline.Token);
            RequireInactive(await ServiceClient30.Send(recovery, request, deadline.Token));
        }

        try
        {
            RequireInactive(await Status());
            if ((await Probe(template.EnableUdp)).Any(probe => probe.success))
                throw new SafeError("LAB_MTU_ECHO_REACHABLE_WITHOUT_TUN");

            foreach (int mtu in TunPlan29.MtuCandidates.ToArray())
            {
                RequireSameNetwork();
                var request = new TunRequest29
                {
                    Version = 4, Action = "start", Session = Guid.NewGuid(), SocksPort = template.SocksPort,
                    Peers = peers, EnableUdp = template.EnableUdp, ExperimentalAcknowledged = true, Mtu = mtu
                };
                try
                {
                    var started = await Send(request);
                    if (started.Error.Length > 0 || !started.TunReady || started.Mtu != mtu ||
                        started.Session != request.Session || started.UdpForwarding != template.EnableUdp)
                    {
                        attempts.Add(new(mtu, 0, 0, started.Error.Length > 0 ? started.Error : "LAB_TUN_NOT_READY", []));
                        continue;
                    }
                    var (ipv4, ipv6) = await ReadAdapterMtu(mtu, lifetime.Token);
                    if (ipv4 != mtu || ipv6 != mtu)
                    {
                        attempts.Add(new(mtu, ipv4, ipv6, "LAB_TUN_MTU_MISMATCH", []));
                        continue;
                    }
                    var probes = await Probe(template.EnableUdp);
                    var current = await Status();
                    bool verified = probes.All(p => p.success) && current.TunReady &&
                        current.Session == request.Session && current.Error.Length == 0;
                    attempts.Add(new(mtu, ipv4, ipv6, verified ? "" : "LAB_MTU_PAYLOAD_FAILED", probes));
                }
                finally { await StopOwned(request.Session); }
            }

            RequireInactive(await Status());
            RequireSameNetwork();
            if ((await Probe(template.EnableUdp)).Any(probe => probe.success))
                throw new SafeError("LAB_MTU_ECHO_REACHABLE_WITHOUT_TUN");
            RequireSameNetwork();
            int? preferred = attempts.FirstOrDefault(attempt => attempt.Passed)?.Mtu;
            if (preferred is int mtuToSave)
                PrivateStore.SaveIn(PreferenceDirectory, PreferenceName, new Preference(epoch, peers, template.EnableUdp, mtuToSave));
            Console.WriteLine(JsonSerializer.Serialize(new { attempts, preferredMtu = preferred, saved = preferred.HasValue, synthetic = true }));
            return preferred.HasValue ? 0 : 1;
        }
        catch (Exception error)
        {
            string code = error is SafeError safe ? safe.Code : "LAB_MTU_TRIAL_FAILED";
            Console.WriteLine(JsonSerializer.Serialize(new { attempts, error = code, saved = false, synthetic = true }));
            return 1;
        }
    }
}
