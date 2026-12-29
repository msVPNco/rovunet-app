using System.Net;
using System.Net.Sockets;
using System.Text;
using Rovunet.Core;

namespace Rovunet.Agent;

/// <summary>
/// The OpenVPN management interface over loopback TCP. The engine reports its
/// tunnel state and counters as "&gt;STATE:" and "&gt;BYTECOUNT:" notifications.
/// Nothing here retains config lines, credentials or peer addresses.
/// </summary>
sealed class OpenVpnManagement : IDisposable
{
    readonly TcpClient client;
    readonly StreamReader reader;
    readonly StreamWriter writer;
    readonly CancellationTokenSource stop = new();
    readonly Task pump;
    readonly TaskCompletionSource<bool> held=new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly SemaphoreSlim acknowledgements=new(0);
    long uploaded, downloaded;
    string state = "", detail = "", error = "";

    OpenVpnManagement(TcpClient client)
    {
        this.client = client;
        var stream = client.GetStream();
        reader = new StreamReader(stream, new UTF8Encoding(false), false, 1024, leaveOpen: true);
        writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
        pump = Task.Run(PumpAsync);
    }

    IPAddress? tunnelAddress;
    public string State => Volatile.Read(ref state);
    public IPAddress? TunnelAddress => Volatile.Read(ref tunnelAddress);
    public string Error => Volatile.Read(ref error);
    public long Uploaded => Interlocked.Read(ref uploaded);
    public long Downloaded => Interlocked.Read(ref downloaded);

    /// <summary>Attaches to a running engine; the password is the one passed on its command line.</summary>
    public static async Task<OpenVpnManagement> Attach(int port, string password, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(15);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var client = new TcpClient();
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, ct);
                var management = new OpenVpnManagement(client);
                await management.writer.WriteLineAsync(password.AsMemory(), ct);
                await management.held.Task.WaitAsync(TimeSpan.FromSeconds(6),ct);
                await management.writer.WriteLineAsync("state on".AsMemory(), ct);
                if(!await management.acknowledgements.WaitAsync(4000,ct))throw new SafeError("OVPN_TIMEOUT");
                await management.writer.WriteLineAsync("bytecount 1".AsMemory(), ct);
                if(!await management.acknowledgements.WaitAsync(4000,ct))throw new SafeError("OVPN_TIMEOUT");
                await management.writer.WriteLineAsync("hold release".AsMemory(), ct);
                return management;
            }
            catch (SocketException) when (DateTimeOffset.UtcNow < deadline)
            {
                client.Dispose();
                await Task.Delay(100, ct);
            }
            catch { client.Dispose(); throw; }
        }
    }

    async Task PumpAsync()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(stop.Token);
                if (line == null) break;
                Parse(line);
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
    }

    void Parse(string line)
    {
        if(line.Contains(">HOLD:",StringComparison.Ordinal))held.TrySetResult(true);
        if(held.Task.IsCompleted && line.StartsWith("SUCCESS:",StringComparison.Ordinal))acknowledgements.Release();
        if (line.StartsWith(">STATE:", StringComparison.Ordinal))
        {
            var parts = line[7..].Split(',');
            if (parts.Length > 1)
            {
                IPAddress? assigned = null;
                if (parts[1] == "CONNECTED" && parts.Length > 3)
                    IPAddress.TryParse(parts[3], out assigned);
                Volatile.Write(ref tunnelAddress, assigned);
                Volatile.Write(ref state, parts[1]);
            }
            if (parts.Length > 2) Volatile.Write(ref detail, parts[2]);
            if (parts.Length > 3 && parts[1] is "EXITING" or "FAILED") Volatile.Write(ref error, parts[3]);
            return;
        }
        if (line.StartsWith(">BYTECOUNT:", StringComparison.Ordinal))
        {
            var parts = line[11..].Split(',');
            if (parts.Length >= 2 && long.TryParse(parts[0], out long up) && long.TryParse(parts[1], out long down))
            {
                Interlocked.Exchange(ref uploaded, up);
                Interlocked.Exchange(ref downloaded, down);
            }
            return;
        }
        if (line.StartsWith(">FATAL:", StringComparison.Ordinal)) Volatile.Write(ref error, line[7..]);
    }

    /// <summary>Waits for a named state, failing on EXITING/FAILED or when the engine dies.</summary>
    public async Task WaitFor(string wanted, Func<bool> engineAlive, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            string current = State;
            if (current == wanted) return;
            if (current is "EXITING" or "FAILED" || !engineAlive()) throw new SafeError("OVPN_HANDSHAKE_FAILED");
            await Task.Delay(100, ct);
        }
        throw new SafeError("OVPN_TIMEOUT");
    }

    /// <summary>Asks the engine to shut down so it removes its routes and DNS itself.</summary>
    public async Task Terminate()
    {
        try { await writer.WriteLineAsync("signal SIGTERM".AsMemory()).WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
    }

    public void Dispose()
    {
        stop.Cancel();
        try { pump.Wait(TimeSpan.FromSeconds(1)); } catch { }
        try { writer.Dispose(); } catch { }
        try { reader.Dispose(); } catch { }
        try { client.Dispose(); } catch { }
        stop.Dispose();
    }
}
