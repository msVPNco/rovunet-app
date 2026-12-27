using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Rovunet.Core;

namespace Rovunet.Platform;

public static class TunTrafficProbe
{
    static async ValueTask<Stream> Connect(SocketsHttpConnectionContext context, CancellationToken stop)
    {
        var adapter = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n =>
            n.OperationalStatus == OperationalStatus.Up && Guid.TryParse(n.Id, out var id) && id == TunPlan29.AdapterGuid);
        if (adapter == null) throw new IOException("TUN unavailable");

        var properties = adapter.GetIPProperties();
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, stop).ConfigureAwait(false);
        foreach (var ip in addresses)
        {
            bool v4 = ip.AddressFamily == AddressFamily.InterNetwork;
            var source = IPAddress.Parse(v4 ? TunPlan29.Gateway4 : TunPlan29.Gateway6);
            if (!properties.UnicastAddresses.Any(u => u.Address.Equals(source))) continue;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                // Both Winsock unicast-interface options are 31. Only IPv4 takes network byte order.
                int index = v4 ? IPAddress.HostToNetworkOrder(properties.GetIPv4Properties().Index)
                               : properties.GetIPv6Properties().Index;
                socket.SetSocketOption(v4 ? SocketOptionLevel.IP : SocketOptionLevel.IPv6, (SocketOptionName)31, index);
                socket.Bind(new IPEndPoint(source, 0));
                await socket.ConnectAsync(ip, context.DnsEndPoint.Port, timeout.Token).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException) { socket.Dispose(); }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested) { socket.Dispose(); }
            catch { socket.Dispose(); throw; }
        }
        throw new IOException("TUN connection failed");
    }

    public static async Task<AgentReply> Check(string url, bool fallbacks, CancellationToken stop)
    {
        var reply = new AgentReply { State = "connected", TunActive = true, ProbeStage = "https", Error = "HTTPS_TEST_FAILED" };
        string[] targets;
        try { targets = HttpsProbePolicy.Targets(url, fallbacks); }
        catch (SafeError error) { reply.Error = error.Code; return reply; }

        using var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, ConnectCallback = Connect };
        using var client = new HttpClient(handler);
        var total = Stopwatch.StartNew();
        for (int i = 0; i < targets.Length; i++)
        {
            stop.ThrowIfCancellationRequested();
            int remaining = 18000 - (int)total.ElapsedMilliseconds;
            if (remaining <= 0) break;
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(stop);
            reply.ProbeAttemptBudgetMs = HttpsProbePolicy.TunAttemptBudget(remaining, targets.Length - i, i == 0);
            attempt.CancelAfter(reply.ProbeAttemptBudgetMs);
            var clock = Stopwatch.StartNew();
            reply.ProbeTargetsTried = i + 1;
            reply.ProbeHttpStatus = 0;
            try
            {
                using var response = await client.GetAsync(targets[i], HttpCompletionOption.ResponseHeadersRead, attempt.Token).ConfigureAwait(false);
                reply.ProbeHttpStatus = (int)response.StatusCode;
                reply.Verified = response.IsSuccessStatusCode;
                reply.Error = reply.Verified ? "" : "HTTPS_STATUS_FAILED";
            }
            catch (HttpRequestException) { reply.Error = "HTTPS_TEST_FAILED"; }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested) { reply.Error = "PROBE_TIMEOUT"; }
            reply.ElapsedMs = clock.ElapsedMilliseconds;
            if (reply.Verified) { reply.ProbeFallbackUsed = i > 0; break; }
        }
        reply.ProbeRoundElapsedMs = total.ElapsedMilliseconds;
        return reply;
    }
}
