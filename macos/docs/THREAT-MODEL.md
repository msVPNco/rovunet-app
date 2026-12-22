# Trust boundaries and evidence — 0.1.7 Beta 1

The app is a .NET/Avalonia GUI, an ordinary-user Agent/supervisor, pinned
protocol engines and a narrowly scoped privileged TUN service. Parser success,
engine startup, an authenticated server session, independent HTTPS proof and
device-wide routing are separate observations.

| Actor or input | Boundary and control | Evidence and limit |
|---|---|---|
| Untrusted network or subscription | Verified HTTPS, bounded redirects/input, strict protocol conversion and preserved unknown-option failures | Managed import/network tests; not universal server interoperability |
| Malicious or replaced server | SSH/Slipstream first-use review scoped to identity; changed identities require review; TLS checks stay enabled | Trust fixtures and pinned discovery leaf tests; native Mac identity review remains required |
| Concurrent ordinary-user apps | AES-GCM encrypted document, random nonce, AAD, unchanged login-Keychain service/account; file replacement only after complete encryption | Tamper/missing-key/cache fixtures; new locked compare-before-write rejects stale or unloaded writers and failed-load resets; native Keychain behavior remains untested here |
| Local non-root process contacting helper | Kernel peer UID/PID, console-user check, root-owned non-writable policy, Security.framework CDHash check, bounded duplicate/unknown-field rejection | Source audit plus native control/lifecycle tests; Windows/Linux do not exercise Darwin authorization |
| Crashed Agent/core/client | Owned lease, heartbeat/EOF cleanup, transactional proxy journal; no inherited secret in argv | Fake-preference tests and isolated Linux data/EOF tests; Mac sleep/network/logout and restoration require native acceptance |
| Tampered update or wrong platform | Official repository URL bounds, explicit Mac version/channel/RID/minimum-OS selection, strict schema, trusted-HTTPS manifest/asset hashes and size checks, atomic final-file promotion | Updater negative/route fixtures and production loopback CONNECT test; hashes are download integrity, not independent publisher authentication |
| Release-account or build-system compromise | Pinned dependency/source identities, corresponding licenses/source, exact package digests and separate publisher-signing stage | Structural/tamper checks only; Developer ID, notarization and key rotation/revocation operations require the owner's actual identity and a Mac |
| Device owner/root or compromised login session | Outside a claim of absolute secret isolation or anonymity | Root can inspect processes and user data; this product does not promise otherwise |

The TUN service receives only start/status/stop/recover, bounded loopback SOCKS
credentials and a bounded policy: up to 64 process names, up to 16 endpoint IP
addresses and four booleans. It receives no encryption master key, raw profile,
arbitrary executable, shell command, path or caller-selected configuration file.
The GUI/Agent never become root. Manual connections remain independent of ping
and scans.

An OpenVPN document is handled entirely in an ordinary-user gateway. The
gateway's reader accepts only the directives the pinned client implements;
`up`/`down`, `plugin`, `config`, `management`, `script-security`, file-valued
`ca`/`cert`/`key`/`tls-*`/`auth-user-pass` and unknown directives are refused,
so an imported file cannot execute a program, read another file or load a
second configuration. The gateway publishes only an authenticated loopback
SOCKS listener; it creates no adapter and changes no route or DNS setting.

Kill Switch is opt-in, default off, and implemented as a fail-closed pf anchor
(`org.rovunet.killswitch`) rather than a replacement of the user's ruleset. The
helper writes the anchor file, appends one managed anchor reference to
`/etc/pf.conf` once (keeping `/etc/pf.conf.rovunet-backup`), loads the anchor and
reloads the ruleset; stop flushes the anchor and leaves pf itself enabled. A
worker killed with SIGKILL intentionally leaves the rules loaded until the next
stop or the explicit `recover` action; that escape path is bounded to flushing
this anchor. Any failure during start aborts the connection and flushes whatever
was loaded. The anchor permits loopback, the tunnel interface, DHCP/NDP, the
pinned endpoint addresses and optional LAN ranges, and blocks the rest; edge
cases (Apple anchors evaluated first, unusual user pf.conf, sleep/network change)
still require acceptance on a real Mac and are recorded as open. Process-enforced
per-app routing is implemented as a `PROCESS-NAME` allow-list inside the tunnel
engine, not as a WFP-equivalent kernel filter; arbitrary profile chains remain
unfinished.

The updater only saves a verified download, never executes or installs it.
While Rovunet is connected it explicitly uses its loopback HTTP proxy, including
metadata and CDN redirects. It restarts a partial download when the route
changes; a disconnected, reachable system route is allowed by the owner.
It never treats failure of an otherwise active proxy as permission to bypass it.
An independent Kill Switch policy, if later enabled, must not be silently
overridden by updater fallback.

Rollback means quitting the new app and restoring the prior compatible app
bundle, retaining its encrypted profile store and Keychain item. A newly
publisher-signed native client needs its matching embedded service package;
rebuild and verify the CDHash policy after signing. Never solve migration by
deleting keys, weakening the helper allowlist or granting all apps Keychain access.

## Helper identity in 0.1.7.14

Security.framework now obtains the code object using kSecGuestAttributeAudit and the kernel Unix-socket LOCAL_PEERTOKEN. The root-managed CDHash policy is version-specific. The installed .13 managed launchers are ad hoc and a signed stdin bridge accepts frames from its parent. Those properties do not authorize a new privileged proxy RPC. The implementation retains bounded TUN operations and the existing authorization path for system proxy changes.
