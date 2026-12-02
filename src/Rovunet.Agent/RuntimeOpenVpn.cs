using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Rovunet.Core;
using Rovunet.Platform;

namespace Rovunet.Agent;

public sealed partial class Runtime
{
    /// <summary>OpenVPN 2.7.9 community engine, extracted from the OpenVPN Inc. signed MSI.</summary>
    public const string OpenVpnSha256 = "57752886d3aa913a77709095acfd45653ef41a8d25020480bfcbf5180b91f3d5";
    /// <summary>Wintun 0.14.1 driver DLL, signed by WireGuard LLC; no TAP driver install is needed.</summary>
    public const string WintunSha256 = "e5da8447dc2c320edc0fc52fa01885c103de8c118481f683643cacc3220dafce";

    /// <summary>
    /// Runs one OpenVPN session. The engine creates the tunnel adapter itself, so
    /// there are no local proxy ports and the system proxy is never touched. The
    /// panel's document is used verbatim; only transient switches are added here.
    /// </summary>
    async Task<AgentReply> ConnectOpenVpn(Profile profile, CancellationToken ct)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "engines", "openvpn");
        string exe = Path.Combine(directory, "openvpn.exe"), wintun = Path.Combine(directory, "wintun.dll");
        if (!File.Exists(exe) || !File.Exists(wintun)) throw new SafeError("OVPN_ENGINE_MISSING");
        using (var file = File.OpenRead(exe))
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(OpenVpnSha256, StringComparison.OrdinalIgnoreCase)) throw new SafeError("ENGINE_HASH_MISMATCH");
        using (var file = File.OpenRead(wintun))
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(WintunSha256, StringComparison.OrdinalIgnoreCase)) throw new SafeError("ENGINE_HASH_MISMATCH");

        var reservation = new TcpListener(IPAddress.Loopback, 0);
        reservation.Start();
        int port = ((IPEndPoint)reservation.LocalEndpoint).Port;
        reservation.Stop();
        string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var clock = Stopwatch.StartNew();
        job = new ProcessJob();
        // Credentials live in these owner-only transient files only while the engine starts.
        ephemeral = new EphemeralConfig(profile.OvpnConfig);
        // --management takes a password *file*; the same value is sent on the socket.
        var passwordFile = new EphemeralConfig(password + "\n");
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in new[]
        {
            "--config", ephemeral.Path,
            "--windows-driver", "wintun",
            "--management", "127.0.0.1", port.ToString(System.Globalization.CultureInfo.InvariantCulture), passwordFile.Path,
            "--management-query-passwords", "--auth-nocache",
            "--connect-timeout", "30", "--connect-retry-max", "1",
            "--verb", "3",
        }) info.ArgumentList.Add(argument);
        openvpn = Process.Start(info) ?? throw new SafeError("CORE_START_FAILED");
        job.Assign(openvpn);
        _ = Drain(openvpn.StandardOutput); _ = Drain(openvpn.StandardError);
        try
        {
            management = await OpenVpnManagement.Attach(port, password, ct);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(75));
            await management.WaitFor("CONNECTED", () => openvpn is { HasExited: false }, TimeSpan.FromSeconds(75), deadline.Token);
            // The engine has parsed the document; the copy on disk is no longer needed.
            ephemeral.Dispose(); ephemeral = null;
            openvpn.EnableRaisingEvents = true; openvpn.Exited += OnCoreExit;
            if (openvpn.HasExited) throw new SafeError("CORE_EXITED");
            return new() { State = "connected", TunActive = true, TunnelEstablished = true, ElapsedMs = clock.ElapsedMilliseconds };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { Stop(); throw; }
        catch (OperationCanceledException) { Stop(); throw new SafeError("OVPN_TIMEOUT"); }
        catch (SafeError e) { Stop(); throw new SafeError(e.Code is "OVPN_TIMEOUT" or "OVPN_HANDSHAKE_FAILED" ? e.Code : "OVPN_HANDSHAKE_FAILED"); }
        catch { Stop(); throw new SafeError("OVPN_HANDSHAKE_FAILED"); }
        finally { passwordFile.Dispose(); }
    }
}
