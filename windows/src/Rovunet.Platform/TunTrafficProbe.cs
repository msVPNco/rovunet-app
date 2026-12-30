using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Rovunet.Core;

namespace Rovunet.Platform;

public static class TunTrafficProbe
{
    public static IPInterfaceProperties? FindTunnel(Guid device) =>
        NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(adapter =>
            adapter.OperationalStatus == OperationalStatus.Up && Guid.TryParse(adapter.Id, out var id) && id == device)
        ?.GetIPProperties();

    public static bool PreferredTunnelAddress(UnicastIPAddressInformation address)
    {
        var ip = address.Address;
        if (address.DuplicateAddressDetectionState != DuplicateAddressDetectionState.Preferred || IPAddress.IsLoopback(ip))
            return false;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();
            return bytes[0] != 0 && !(bytes[0] == 169 && bytes[1] == 254);
        }
        return ip.AddressFamily == AddressFamily.InterNetworkV6 && !ip.IsIPv6LinkLocal &&
            !ip.IsIPv6Multicast && !ip.Equals(IPAddress.IPv6Any);
    }

    public static async ValueTask<Stream> ConnectViaTunnel(Guid device, SocketsHttpConnectionContext context, CancellationToken stop)
    {
        var properties = FindTunnel(device) ?? throw new IOException("TUN unavailable");
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, stop).ConfigureAwait(false);
        foreach (var ip in addresses)
        {
            bool v4 = ip.AddressFamily == AddressFamily.InterNetwork;
            var source = device == TunPlan29.AdapterGuid
                ? properties.UnicastAddresses.FirstOrDefault(u =>
                    u.Address.Equals(IPAddress.Parse(v4 ? TunPlan29.Gateway4 : TunPlan29.Gateway6)))?.Address
                : properties.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == ip.AddressFamily &&
                    PreferredTunnelAddress(u))?.Address;
            if (source == null) continue;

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

    public static Task<AgentReply> Check(string url, bool fallbacks, CancellationToken stop)
    {
        try { return Check(HttpsProbePolicy.Targets(url, fallbacks), false, stop); }
        catch (SafeError error) { return Task.FromResult(new AgentReply { State = "connected", TunActive = true, ProbeStage = "https", Error = error.Code }); }
    }

    public static Task<AgentReply> CheckWarp(CancellationToken stop) => Check(FreeRoutes08.WarpHealthTargets, true, stop);

    static async Task<AgentReply> Check(IReadOnlyList<string> targets, bool expectNoContent, CancellationToken stop)
    {
        var reply = new AgentReply { State = "connected", TunActive = true, ProbeStage = "https", Error = "HTTPS_TEST_FAILED" };

        using var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, ConnectCallback = (context, token) => ConnectViaTunnel(TunPlan29.AdapterGuid, context, token) };
        using var client = new HttpClient(handler);
        var total = Stopwatch.StartNew();
        for (int i = 0; i < targets.Count; i++)
        {
            stop.ThrowIfCancellationRequested();
            int remaining = 18000 - (int)total.ElapsedMilliseconds;
            if (remaining <= 0) break;
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(stop);
            reply.ProbeAttemptBudgetMs = HttpsProbePolicy.TunAttemptBudget(remaining, targets.Count - i, i == 0);
            attempt.CancelAfter(reply.ProbeAttemptBudgetMs);
            var clock = Stopwatch.StartNew();
            reply.ProbeTargetsTried = i + 1;
            reply.ProbeHttpStatus = 0;
            try
            {
                using var response = await client.GetAsync(targets[i], HttpCompletionOption.ResponseHeadersRead, attempt.Token).ConfigureAwait(false);
                reply.ProbeHttpStatus = (int)response.StatusCode;
                reply.Verified = expectNoContent ? response.StatusCode == HttpStatusCode.NoContent : response.IsSuccessStatusCode;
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
