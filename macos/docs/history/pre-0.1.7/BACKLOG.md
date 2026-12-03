# Active implementation — 0.1.7 Beta 1, 2026-11-12

The owner explicitly resumed implementation and package builds, superseding the historical stop notes below. The supplied Mac prompt and all 19 earlier tasks are retained in the work registry. New managed features are implemented and undergoing final package verification; native Mac/Intel/signing acceptance remains a separate gate. No new public release is requested.

> Pending owner text-color request, 2026-11-12 (P1-07): fresh successful ping/test text green; stale ping text light gray; error, failed-test/connection and disconnected status text red. Preserve stage-specific DNS/tunnel/HTTPS truth and reject stale-attempt color updates. Verify four languages and three themes on the next pass. This concerns text; retain the separate prior menu-bar icon color policy. The supplied Mac prompt is preserved under the Mac workspace reference/requirements directory for later reconciliation. Documentation/reference save only: no implementation, test run, build or publication.

> Updated owner requirement, 2026-11-12 (P1-01): replace the prior browser-release link proposal with an in-app check-and-download action above the small, English-only SlipNet/license footer. Select newer compatible macos-v releases/assets by version, architecture and OS, including the chosen Beta channel; repository-wide Latest is insufficient. With Rovunet connected, route metadata, hashes, destination resolution, downloads and GitHub/CDN redirects through the active tunnel, explicitly using its local proxy even in local-only mode. Owner clarification: when the tunnel is disconnected and GitHub/update downloads are directly reachable over verified HTTPS, check/download directly, including a validated resume/restart after mid-download tunnel loss. Show the chosen route; use the tunnel again when active. Tunnel-off must not block a reachable direct download. Report failure only if no usable route exists. Verify size/hash, show progress/cancellation and preserve TLS checks. Browser opening does not satisfy this request. Full acceptance cases are in the saved Persian priorities. Requirements only: no implementation, tests, downloads, builds or publication started.

> Owner clarification, 2026-11-12: https://t.me/RovunetVPN is the official Telegram channel. Correct the pending About labels to channel in all four languages on the next development pass. This update saves instructions only; source/build/test/publication work remains stopped.

# Priorities saved — 2026-11-12; work stopped at owner request

Canonical Persian continuation list: `../../../../NEXT-STEPS-PRIORITIES-FA.txt` (Mac workspace root). P0: native Keychain/upgrade regression, real TUN routing/restoration, Intel acceptance. P1: finish/test the local About community/support/QR work; protocol/DNS/trust/selection/subscription/native-UI checks; then a separately versioned delivery. P2: process routing, persistent kill switch, arbitrary chains, expanded formats/scanning and distribution identity. P3: older OS and broader hardware/performance coverage if needed.

The owner explicitly requested saving priorities only, with no further development, tests, package build or publication now. The 0.1.6 Beta release and README activation are complete; historical publication-pending language below is superseded. Existing implemented features needing native verification are not automatically open defects. Full details, dependencies and completion criteria are in the saved Persian list.

Historical records follow.

# Remaining work — 0.1.6 Beta

Apple Silicon functional base accepted by the owner. Intel remains limited-test Beta: collect native install/upgrade, Keychain, menu, DNS and routed-traffic feedback on a physical Intel Mac. Continue protocol-specific tests with actual servers, older/other Apple Silicon models and network changes. Full Mieru documents/multiple bindings, arbitrary chains and process-enforced per-app routing remain outside this release. Distribution identity work is tracked separately; this release makes no Developer ID/notarization claim.

Historical dev.6 follow-up checklist (owner acceptance above supersedes its general acceptance-pending wording):

# Remaining work — dev.6

1. On the M3 Pro, install over the previous build and exercise Allow / Always Allow / Deny, two complete quit/relaunch cycles, and locked login keychain. Verify old profiles remain decryptable.
2. From the same profile and from each DNS settings list, stop/resume a known resolver test, inspect DNS/server/HTTPS separately and apply. Confirm DNS preference priority on the next connection.
3. Verify native menu language, installed TUN detection and system routing/restoration. Test abandoned proxy recovery from its explicit button, including administrator cancellation.
4. Developer ID application/installer signing and Apple notarization are outstanding. Both architectures are packaged; native Intel acceptance is still pending. Full-bank network sweeps and unbounded CIDR expansion are not part of this version.

Verify the four-color menu-bar icon on the M3 in light/dark menu bars, including Tor bootstrap, cancellation and a failed connection followed by a successful one. The owner already reports the dev.5 menu and DNS behaving correctly.

Exercise the fresh AnyTLS, TUIC and Mieru adapter with the owner's real servers on M3, including TUN. Verify Slipstream first-use fingerprint approval, relaunch with a saved certificate and explicit review after certificate rotation. Verify Telegram's macOS URL handler and local-only proxy mode on the weak connection. Full Mieru documents/multiple bindings, arbitrary chains and process-enforced per-app routing are separate unfinished capabilities.


Verify the card's Connection selection submenu and its persisted mode on M3. Exercise explicit failure recovery, a cancelled candidate and restoration after a rejected Smart switch, including TUN. Confirm both supplied subscription links through the Mac's own network and execute their imported profiles. The current host evidence proves fetch/import and simulated automatic ownership, not target-Mac routing or live switching.


Before treating this as a stable public release, exercise each exact PKG on its native Mac architecture: install/upgrade, Keychain reopen, first-use identity review, same-profile DNS application, native menu and TUN connect/disconnect/restoration. Intel should also exercise the x64 supplemental engines. Developer ID application/Installer signatures and notarization remain outstanding. Older macOS 14/13 builds are not included; the present bundled OpenSSL requires macOS 15. A local prerelease manifest and four-language release notes accompany the combined artifacts.
