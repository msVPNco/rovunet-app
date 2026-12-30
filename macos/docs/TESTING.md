## Build 42 · macOS

The opt-in WARP packet test now also sends resolver requests through the isolated channel. A DNS answer alone does not pass the test. The HTTPS bodies and WARP marker remain mandatory.

## Build 41 · WARP

Use scripts/check-local-packets.sh against the pinned Mihomo tree. For opt-in live testing set ROVUNET_TEST_WARP_PORT to the ephemeral loopback port of the verified Aether process, set the Xray and TunFixture paths as in the script, and run TestIsolatedWarpHTTPS. It uses host destination lookup and an isolated Darwin socket pair through the gVisor backend and authenticated Xray relay. Cloudflare trace and GitHub require HTTP 200 bodies and normal TLS. This does not test system routes, DNS registration or pf. Check those on an isolated Mac before release.

## Beta 36 · macOS

Run the FeedTests, ProtocolTests, UpdateTests and UiTests projects using separate temporary output folders. Repeat UiTests with an output folder and --warp-ui for the country picker and --open-review followed by the engine directory for stored state, flags and network-return fixtures. Check the two Aether archives with scripts/prepare-aether.py for osx-arm64 and osx-x64. Verify the AGPL-3.0-only license, notices, architecture and executable before signing. [Corresponding upstream source](https://github.com/CluvexStudio/Aether/tree/v2.5.0).

On direct Wi-Fi, two Apple Silicon agent attempts returned MAC_UDP_TLS_FAILED. Both ended disconnected. Proxy, DNS, interface list and default route matched before and after each attempt. A separate cancellation returned CANCELLED. No successful live WARP traffic, physical network handoff or Intel runtime result. Never treat a listener, test fixture or architecture check as a successful connection.

## OpenVPN and status dock, build 0.1.7.38

Run `python3 scripts/build-openvpn.py --source "$MIHOMO" --output "$OUT/rovunet-openvpn"` with CGO disabled on the target architecture. The isolated overlay runs document and certificate tests including a different CA, wrong CN, missing server EKU, minimum TLS, the panel TCP template and forbidden directives. Other engines build from the untouched pinned checkout.

The Tests project exercises a 30 + 1 item feed, restart repair, pinned selection and credential renewal. UiTests checks action bounds in 320–1440 px layouts, resize, RTL, scroll and connected traffic. For a live check, use one authorized OpenVPN profile with TUN and system proxy off. Validate TLS and expected response body over both local HTTP and SOCKS5, stop, and confirm both sockets are closed. Never capture the link, certificate material, subscription URL or agent input in test logs.

On Apple Silicon, the same saved profile failed at directive parsing on build 35 and completed both HTTPS requests with the new engine. The separate socket-pair regression exercised five transports at MTU 1280, 1360 and 1400. In the protected OpenVPN case, the engine must send a single canonical IP only after the handshake. Exercise missing and invalid peer markers, then validate the protected start request and generated permit plus final deny in memory. An isolated packet test with the selected TCP profile verified DNS and a 577-byte HTTPS response matching the loopback SHA-256. No host firewall rule was installed. On an isolated Mac, also enable TUN, DNS protection and Kill Switch together, load a complete HTTPS response, disconnect and verify DNS, routes and packet filter cleanup. For build 38, capture only phase transitions and response digests. The protected engine reserves the local port, returns PEER and blocks until a bounded START plus EOF. Transport traffic is accepted only after READY. Test invalid activation, preflight failure, cancellation, a changed source or peer, and protected startup. macOS pf.conf documents the default stateful SYN rule. The fresh TCP socket keeps the verified address, server port, original uplink, CA, certificate name and server role. The same saved TCP profile returned identical example.com (577 bytes) and GitHub robots.txt (30,190 bytes) bodies on the local proxy and isolated TUN paths for each target. Hosted generic system TUN acceptance is a separate gate.

## Beta 35 · on-device and offline coverage

Use the repository's .NET 10 toolchain from the macOS directory. The first three commands use synthetic profiles, a temporary encrypted store, local socket tests and packaged data. The final script requires the pinned Mihomo checkout, a Release TunFixture build and local Xray. It never requests host routes.

    dotnet run -c Release --project tests/Rovunet.UiTests -- artifacts/check-open --open-review engines/osx-arm64
    dotnet run -c Release --project tests/Rovunet.QuickPingTests -- --countries engines/osx-arm64
    dotnet run -c Release --project tests/Rovunet.FeedTests -- artifacts/check-feeds
    bash scripts/check-local-packets.sh "$MIHOMO_CHECKOUT"

Verified startup shrink from 32 to 30 with an unrelated source and manual row, retry, disabled source, stale completion after connection, cold reload, shared quota retirement, tag rendering and country grouping. Packet tests passed all 20 transport/MTU combinations, eight checks each, plus both negative controls. The Darwin socketpair needed receive buffering and bounded retries for queue saturation during bidirectional WebSocket frames. This does not reproduce an OS route change.

Two optional read-only feed checks require a network connection. Never run these as part of the default suite. Use the reviewed package assemblies for the official source. The tests print aggregate counts only.

    dotnet run -c Release --project tests/Rovunet.FeedTests -- --public-coverage mahsa engines/osx-arm64
    dotnet "$fixture/Rovunet.FeedTests.dll" --free-summary

## Free-enabled app smoke and UI checks

The managed UI assembly for local product d3d8a9e was built with the validated metadata carried by the owner's existing package. Its only dependency-version difference from the packaged host was the .NET runtime patch. The package retains the previously verified 10.0.16 runtime, native engines and TUN binary. Run the normal UI suite without metadata first. On an isolated copy of the test output replace the product assemblies with those from the expanded package, then use an independent JSON dictionary of SHA-256 digests keyed by MainWindow (Rovunet.dll), ImportReview (Rovunet.Platform.dll), and Profile (Rovunet.Core.dll). Do not use any configuration value as a test argument.

    dotnet "$fixture/Rovunet.UiTests.dll" "$out/free-ui" "$expectedHashes" --free-enabled

The previous fixture expected a disabled placeholder even for a configured app, failing that assertion in all 48 layouts. With explicit expectations, 3,605 unconfigured and 3,656 configured checks passed. The second run verifies the three delivered assembly hashes, all 48 in-app Free actions and absence of the catalog URL in editable text fields. No live catalog or account was accessed. The product commit is unchanged by these fixture-only corrections.

## Disconnect and Mac application context

From macos, build the Release NativeUiFixture and ProxyTests projects. Run the following in a fresh output directory with DOTNET_ROOT set.

    dotnet tests/Rovunet.NativeUiFixture/bin/Release/net10.0/Rovunet.NativeUiFixture.dll "$out/stop" --disconnect
    bash scripts/check-macos-proxy.sh

The native fixture sends 32 address notifications, stalls a pipe peer, requests stop twice and verifies that the window keeps processing events, the owner detaches, and subsequent changes still register. Before the fix a 3.5 s watchdog was needed, for 4331 ms including the simulated 800 ms unwind. Three independent runs took 906, 919 and 924 ms. Queued resets fell from 32 to 1. This is a local IPC experiment. No physical network is exercised.

The ad-hoc app wrapper runs the same ProxyTests assembly, with neither a system write nor an interactive rights request. All 34 checks passed in the wrapper. SCPreferences commit on the fixture file remained skipped by the OS. Unbundled AuthorizationCreate failed with -60008 without a prompt.

## Local arm64 review · 2026-12-27

The [test report and reproduction commands](LOCAL-MAC-FA.md) separate 4,617 passing managed checks, the native window run and the system proxy authorization failure. The packet suite now accepts 1400, 1360 and 1280 for its isolated channel only. Run `bash scripts/check-local-packets.sh "$MIHOMO_SOURCE"` from macos with the pinned checkout and local fixture apphost. It checks all six subtests for every transport and verifies both negative controls. Physical utun, installed helper and real host shutdown remain outside this test.

# Validation — 0.1.7 Beta 1

The current run is Windows x64, .NET10.0.14 / SDK10.0.403. Native fixtures are pinned Windows engines; no Darwin execution is substituted by these results.

| Suite | Passing checks | Scope |
|---|---:|---|
| UI | 1439 | Real rendered Avalonia controls; four languages, three themes, narrow/desktop widths; QR decode, clipboard, injected channel launch, hidden source URLs, status colors and stale-session results |
| Updater/store | 56 | Metadata/RID/OS/version/hash/redirect/route/cancel negatives; actual loopback HTTPS CONNECT without bypassing TLS; corrupt/oversized/stale writer preservation |
| DNS | 21 | Separate resolver, server-path and HTTPS states; cancellation, history and same-profile application |
| Mac domain | 123 | Import, trust, controller/session and capability behavior |
| Proxy | 23 | Simulated native configuration ownership/recovery; no real SCPreferences claim |
| Protocol | 89 | Parser/editor preservation and actual pinned Windows core configuration validation |
| Network | 21 | Real loopback VLESS TCP HTTP/SOCKS/IPv6/reconnect and three encrypted SS2022 methods; TLS rejection |
| Feeds/banks | 46 | Mahsa decoder/atomic replacement/failure preservation/hidden-source contract; bank inventory |
| Shared regression | 239 | Unchanged pinned portable Core contracts |
| Total | 2057 | Zero fixture failures |

Additional evidence: four fresh Go TUN control tests from the exact source; fresh isolated Linux namespace TCP/UDP, IPv4/IPv6, DNS and EOF cleanup using unchanged Linux binaries. These are not Darwin helper authentication or routed-traffic acceptance. Four shell scripts pass bash syntax validation; an independent fixture verifies eleven executable plus six dependency hashes in the Unix manifest writer. Actual Apple signing/notarization was not run.

The private supplied encrypted responses are test inputs only and are excluded from source/packages/logs. One ciphertext fails the supplied AES key/IV; another decrypts but contains two TLS_UNVERIFIED entries. Strict atomic failure preserves old data; valid protocol rows separately survive the same decoder. No raw private config or ads URL is requested or reported.

A separate live public feed observation on 2026-11-12: Mahsa fails TLS_UNVERIFIED; Anonymous has 111 accepted and 72 rejected with explicit reasons, including TLS policy and unsupported options. This one live failure is recorded separately from the passing deterministic suites; source contents may change. No real remote server sessions were initiated from these feed checks.

Final package evidence checks both PKG and DMG: extracted bytes against staged app, independent XAR/cpio checksums, modes and BOM, Mach-O architecture/load paths, resource/code seals, four tamper cases, version/source commit and unchanged native/helper hashes. Counts/hashes are in the accompanying VERIFICATION.json. Build completion is distinct from native acceptance.

Native gates: login-Keychain lock/deny/unlock/upgrade, Installer/Finder/AppKit/tray, physical Intel and exact changed ARM package, real per-family TCP/UDP/DNS/IPv6/reconnect, TUN sleep/interface/logout/error recovery and owner-authorized publisher signing. The CI template in ci/ has not been installed or dispatched. Persistent Kill Switch follows successful native TUN recovery.

Historical detailed family evidence is preserved in history/pre-0.1.7/TESTING.md and CAPABILITIES.md. No historical native result is relabeled as a fresh run.

## 2026-11-13 Mac review scope

- Exact stock arm64 PKG: native Installer upgrade succeeded; stored profiles preserved; unlock screen observed. Password entry/Allow choice were not reliably observed, so no credential-handling claim is made.
- Stock 0.1.7.1: REALITY 1 real TUN HTTPS 200, domain and pinned-IP requests; utun90 route.
- Connected-card change: 1442 headless UI checks on macOS, 0 failures, including four new ordering regressions. These are separate from native UI/network evidence.
- Local review integrity: Apple codesign strict/deep succeeds; independent verification covers 34 Mach-O files and 488 resources; all 30 engine-directory files equal the stock package.
- Intel, clean install, fresh TUN-helper installation, new Keychain ACL decisions, all-protocol matrix and long-duration recovery remain untested this session.


## Native owner review — 2026-11-13, Local Review 3

Installed exact arm64 package: Rovunet-macOS-0.1.7.4-Local-Review-3-arm64.pkg.
This is a local modified review based on source snapshot 21d41a565acca8dad64ac9d17adefc3fd13f70ad, not a published release. macOS 27.2.1 (26B131), Apple M3 Pro / Mac15,6, arm64, 18 GiB.
Native/UI results belong to this package; older dev6 results are not reused as acceptance.
The staged, installed and expanded package app each contain 491 files with identical SHA256 content maps. Apple codesign --verify --deep --strict passes. Ad hoc integrity is not Developer ID trust or notarization.
Managed suites: 610 checks, zero failures. Final UI suite: 1539 checks, zero failures. Total deterministic suite: 2149; remote feed/path acceptance is separate.
24 supplied atlas paths were attempted with system-wide TUN; 9 passed both TLS-verified domain and pinned-address HTTPS via utun90. Pass: REALITY 1/2, VLESS Encryption, Naive SOCKS5/SSH, StunTLS SSH, direct SSH, AmneziaWG, Shadowsocks 2022. 14 other paths failed real traffic; Slipstream SSH failed handshake before TUN. These are configuration/network-specific observations, not proof entire protocol families are universally unsupported.
Group test ran only 14 non-DNS paths, 12 succeeded; the 10 DNS profiles were not rerun. Stop/cancel and update disabled/success/failure feedback observed natively. Headless tests also cover no-fast-success DNS consent, refusal, cancellation and stale-result suppression.
Normal disconnect restored en0; controlled UI SIGKILL restored en0 within the first ~1.02-second observation, DNS/proxy matched baseline, direct HTTPS 200. Two full quit/relaunch cycles preserved data without repeated password prompt. Login Keychain lock/deny, logout, sleep/Wi-Fi change and reboot remain untested.
Original beta1 DMG mounted read-only, native Finder displayed Rovunet and Applications icons; no drag replacement was performed over the final installed review. Original package welcome/readme stale 0.1.6 version corrected in source templates.
Live feeds: Mahsa TLS_UNVERIFIED safely rejected; Anonymous 108 accepted / 69 rejected. No TLS bypass. Four private supplied feed bodies imported 11/11/1/1 profiles with no rejects; private bodies are excluded from delivery.
Performance samples are short UI-process measurements under a review/automation session, not battery-life benchmarks. Charging was not altered. Sustained energy, large-list performance, Intel native acceptance, full IPv6/UDP remote parity, updater production publication and persistent kill switch remain open.
Formal Developer ID Application/Installer and notarization deferred: no valid certificate/account entitlement available, owner requested deferral if membership/country restrictions are relevant. Do not call the ad hoc build trusted distribution, and do not disable Gatekeeper.


## Final local review 0.1.7.6 — 2026-11-13
Final UI1647 + latest managed639 =2286 checks, zero failures. Network26 includes real native Xray certificate pin correct/wrong/revoked and destination HTTPS validation. Source import and update flows fixed; Patterniha restored; observed persisted source counts Mahsa9/Anonymous166/Patterniha34. Mac-only per-profile certificate approval is bound to profile ID/content and certificate hash. AnyTLS/TUIC custom pin unsupported; no global TLS bypass.
Initial 24-path TUN matrix belongs to0.1.7.4; final0.1.7.6 retested12 paths,9 pass and WS/XHTTP/Trojan fail. Full DNS retest stopped at owner's request to preserve Codex connectivity. Final short local-only Soar test kept route=en0, received HTTPS200 headers but timed out at3s before body. No native Codex process exclusion implemented.
New build required owner-completed Keychain approval (SecurityAgent automation blocked); clean relaunch of the same final build preserved233 profiles without another prompt. Final long-session idle RSS1410MiB; fresh idle204MiB,CPU0.1% one core. Memory retention and active-session energy remain open.
Known visual issue: long unbroken certificate fingerprint can widen/clip RTL warning text. Owner explicitly queued7-second live latency for the next update; not implemented now. Formal Developer ID/notarization remains deferred. See NATIVE-REVIEW-20261113-FA.txt and UI-OWNER-REVIEW-FA.txt.

Local review 0.1.7.10, 2026-11-13. Completed settings/resolver/profile edits return to their origin after a successful save. Search uses close while empty or applied, and execute for a changed query, with Enter support. Import completion still goes Home. GUI retains a session AuthorizationRef for system proxy operations, passed only over inherited IPC to each guardian. Repeated external-form export/import and preferences reads passed in a signed test app, with no system writes. Actual prompt suppression across reconnect/expiry remains a native acceptance item. UI1707 and Network29 passed. The pinned Mihomo Darwin process-table offsets matched controlled TCP/UDP loopback sockets on this host. TUN data path and engine self-capture acceptance remain open.

Local review 0.1.7.11, 2026-11-13. Collection connection feedback is derived from the active, pending or failed child in that collection, updated without rebuilding the list. Add-existing and Update use the same state-bound removal plan and confirmation, with full encrypted-byte preservation on cancellation. Panel status delegates freshness to the shared StatusSnapshot evaluator, with sample time and monotonic session receipt; a restarted window treats old receipts as unverified. Runtime test assembly locations and hashes are recorded by the UI harness, with optional expected-hash assertions. Real TUN, repeated system-proxy authorization prompts, physical network recovery and battery acceptance remain open.

Local review 0.1.7.12, 2026-11-13. All macOS UI controls use the platform default font; technical labels and diagnostics use Menlo. Rendering preference is OpenGL with Software fallback. A native isolated rendering fixture showed correct full-width content and circular controls with Software and fresh Metal; the owner's long-lived Metal window had stretched content and a right-side gap. The fallback is a local mitigation pending extended resize/display/energy validation. TUN native binaries remain from the accepted same-architecture package. Supersedes the intermediate 0.1.7.10 and 0.1.7.11 installers locally.


## Review 0.1.7.12 handoff, 2026-11-13

Exact installed bundle 0.1.7.12 remains a partial local review. Package SHA256 7e82768015643420d4bc160e54bab571e59c307cf85efe343804ce75c42feaad; source ZIP a4fc62b7c5eae0d5002a3ea0631a1956d6b24b411dae698228b0497484d33046. All 491 installed/staged/expanded payload files match; ad hoc deep/strict integrity passes, not Developer ID/notarization. Source snapshot contains 1358 files and matched the checkout before this handoff and subsequent owner follow-up.

Fresh positive scope: 2387 checks across nine suites, plus 99 additional warning-layout checks (actual localized warning, four languages/three themes/320 width) and 3 installer architecture checks =2489. Headless/fixture/TestVault results are not physical UI, operational panel or Keychain acceptance. Intentional wrong assembly hash exits 1; initial harness loader/path/signature and wrong warning-key attempts are retained and excluded from acceptance.

MAC-0179-REMOVE-01, FRESHNESS-01 and PROVENANCE-01 are fixed with scoped evidence. Full endpoint/override/clone/reappearance binding remains open. ACT03-MACOS-01/02/03/04 remain partial. During an already active owner session, Trojan produced valid HTTPS bodies through utun90 and its local HTTP proxy; this is limited fresh evidence, not a full TUN matrix or HY2 acceptance. Initial short Telegram website TLS timeout and later same-session success are retained separately. No test started/stopped system TUN or wrote system proxy preferences.

System-proxy repeated authorization is OPEN. The owner's password dialog requests changes to system settings. Read-only authdb and authd show system.services.systemconfiguration.network -> authenticate-admin-nonshared timeout30; credentials expired at31.434/35.368 seconds. Retaining AuthorizationRef does not solve expiry. Touch ID versus password cause remains unproven; no policy, password storage or Keychain protection was changed.

Native UI performance remains OPEN: home CPU delta41.39%, settings1.23%, home repeat41.45% of one core with the same active connection. Two-minute RSS541-544MiB; sample physical footprint672MiB/peak698MiB. This is not a battery benchmark, leak diagnosis or proof of a renderer cause. Long-duration energy, display changes, recovery/sleep/Wi-Fi/reboot/Keychain deny, Intel, kill switch and native Codex exclusion remain open.

Owner follow-up after freezing the 0.1.7.12 report: pause marquee animation/shared clock without window focus and preserve position on return. Live latency was initially off; it is now observed enabled with refreshed active-card values. Fresh GUI probes were not propagated to the connection-status banner, explaining contradictory unverified text. These code fixes belong to candidate0.1.7.13, not retroactive 0.1.7.12 success. Native acceptance/install of that candidate must be recorded separately; preserve the active connection.


## Installed follow-up 0.1.7.13, 2026-11-13
The owner disconnected the active tunnel and authorized installation. Bundle/receipt now identify0.1.7.13. All491 installed/staged/expanded payload files match, ad hoc deep/strict integrity passes, native helper unchanged. Exact staged DLL UI suite1750 passes; 14 added checks cover focus/clock lifecycle and session-bound live status. Native observation showed live Trojan1239ms at19:03:46 and matching verified hero/collection/footer. Later owner TUN activation was observed, not initiated by the test harness. Marquee pause is installed; native focus/energy A/B remains an acceptance gate. An older network-change notice was also still present and is an open follow-up. Main report0.1.7.12 evidence and its source ZIP are frozen separately; this install does not retroactively fix that artifact.

## 0.1.7.14 local evidence

Exact packaged assemblies passed 1804 headless UI checks, 67 feed, 123 domain, 29 network, and 106 protocol checks. The native-bundle proxy harness passed 34 checks. An ordinary user's real SCPreferences lock on a private test file was denied before any write. The first plain-dotnet proxy harness failed in native authorization setup and is retained. A separate real-window same-page A/B measured only rendering with fixed synthetic state. See TEST-RESULTS.json, linked logs and per-run hashes in the local manager package. The four transport fixtures each exercised HTTPS and UDP on IPv4/IPv6 and DNS on TCP/UDP. The incorrect certificate pin was rejected.

## Final installed acceptance0.1.7.14

Final installed acceptance adds four negative cases against the real authenticated daemon before data-plane creation: no loopback SOCKS listener, refused SOCKS credentials, rejected authentication method, and an unsigned direct socket caller. Each is rejected with its specific code. DNS/proxy fingerprints, interfaces and route remain equal. Three additional service tests with synthetic workers cover restore-error propagation/lease release, startup code propagation, and worker exit; each repeated five times. These results do not establish host-global route recovery under an actual worker crash.


## Publication and next-update checkpoint 2026-11-14

WS bootstrap regression: actual packaged native helper cannot resolve a reserved invalid outer hostname before preparation; runtime-only endpoint preparation transfers a complete HTTP response through local WS/VLESS.10 assertions pass, including Host/path/options/source preservation, unchanged TLS/SNI fields and empty-resolver failure. This fixture uses plain local WS for transfer; TLS field preservation is not an actual TLS handshake test, and this is not global TUN/user-profile acceptance. Agent build succeeds. Intel package: 34 Mach-O files checked for x86_64,492 payload files exactly extracted, ad-hoc signatures/resources verified independently and via codesign --deep --strict. Embedded Mach-O Info.plist sections in the fresh .NET runtime require the companion Intel verifier. No physical Intel test was performed.


## Candidate 0.1.7.15 — 2026-11-14

The native WS outer endpoint is resolved before a TUN session changes DNS. A bounded session-only IP list preserves both families and retries candidates without changing any of the88 profile fields, WS Host, SNI or certificate verification. Local native TLS tests include valid transfer, unreachable candidates, wrong SNI/certificate rejection, TLS fragmentation and incomplete HTTP bodies. The owner-supplied WS profile transferred a full577-byte verified HTTPS body through installed-baseline and candidate local HTTP/SOCKS, then matching DNS/HTTPS through isolated Darwin packet processing. The system route stayed en0. These are not global-TUN acceptance or proof that every WS failure is fixed.

Private status2 has its own strict model/store and canonical lowercase32-hex/no-query v2 mappings. Null, exact mathematical int64, confirmed/pending, explicit limit/expiry kinds, hold/archived, HTTP Date/generated/sample times are distinct. Server/account/period revision and confirmed highwater persist across alias/token rotation and restart; old periods and late plans are rejected. Legacy status1/feed1 remain independent.503/502/404 preserve authoritative history as stale/unknown. No public panel production endpoint or server settings were changed/tested.

Collection view state now permits one open collection or all closed, normalizes legacy preferences and keeps connect/select independent. Sharing-restricted native profiles show disabled export/QR actions with a reason; restrictions are preserved. Shareable document and QR roundtrips pass. The supplied WS profile has sharing disabled, so export/QR rejection for that profile is expected.

Reduced-motion is an optional persisted setting. Native same-window six-second A/B samples: moving21.78/18.33% of one CPU core; reduced-motion0.98/0.29%; minimized0.27%. Reduced mode had zero animation ticks/transforms. No battery-life, overnight or long-term memory guarantee is inferred.

The ready .14 preview remains unchanged at macos-v0.1.7-beta. Nine public README/platform documents were updated on main at ac606f15dc8dd283a4d5247a2cca1877f643bd97. Candidate .15 is separate. Global routing/recovery/kill-switch acceptance, bounded authenticated proxy RPC/repeated admin prompts, trusted Apple signing/notarization, physical Intel acceptance, ordinary WireGuard and production panel HTTPS remain open. All four ACT03 remain partial;33+5 obligations are retained.


## Installed-update candidate 0.1.7.16 — 2026-11-14

Owner-reported US subscription update failure reproduced as INVALID_STATUS in the legacy account parser. The HTTPS feed returned 30 items; status1 reported partial usage with a null limit and null sampled_at. The shared Windows parser required a finite cap. A macOS-only compatibility adapter now accepts this precise nullable-limit/known-partial-usage shape while retaining strict identifiers, types, revision, timestamps, duplicate/unknown-field rejection and account identity/replay checks. Null limit remains unknown, never advertised as unlimited. Shared Core/Windows files unchanged. A memory-only probe accepted all 30 live items and a 24-to-30 merge retained selection/pins/source identity. No protocol connection was initiated; actual traffic for the six additions is not claimed. UI regression1844 checks (without the optional three exact-assembly hash assertions), panel/state/sharing90 checks pass. Installation/packaged-assembly acceptance are recorded separately in the new handoff. Public macos-v0.1.7-beta remains internal.14; no new publication.

The owner requested HTML interface concepts and local USB independence. These are previews only, not an installed HTML renderer or a performance guarantee. Native runtime/TUN/Keychain privileges remain unchanged. Four ACT03 and all33+5 inherited obligations remain tracked. The repeated system-proxy authorization and disruptive global recovery gates are still open.


### Final .16 owner follow-up: path modes and test deadlines

Three per-collection choices are explicit: Manual; replacement on failure/failed connection; Smart only at half the current median latency or less. Existing two-minute minimum stay and three successful samples are retained. Switching monitoring policy can adopt the current established session without reconnecting; explicit disconnect/manual takeover still owns cancellation. Initial automatic selection honors the collection preferred path before last-connected order. With global TUN, independent candidate comparison is still gated; an explicit menu note exposes that limit rather than claiming Smart works under TUN. Failover remains separately available.

Each temporary group-test attempt now bounds connection startup plus the HTTPS result:12s for fast families,45s for DNS/Tor. Stability tests repeat this per attempt. The existing active live-probe deadline remains5s. Deadline expiry marks that path failed and proceeds to the next, while owner cancellation stops the group. A regression uses a deliberately hanging fixture and then a healthy path to verify continuation without host network changes. A controller fixture verifies policy adoption makes zero new connects/disconnects. Final exact-package assertion totals and native installation outcome are in the new handoff, not retroactively added to older artifacts.


## Internal 0.1.7.17 — 2026-11-14

New quick-ping tests use real loopback TCP/ICMP: a TCP reply sends zero TLS/HTTP/authentication bytes, UDP profiles never open a TCP probe, owner cancellation propagates, and unavailable/refused endpoints do not become HTTPS failures. Encrypted restart retains independent ping/proof caches. UI regressions exercise the actual card/menu actions, distinct caches, summary/sort, three-second timeout continuation, automatic initial Slipstream certificate storage and reuse after encrypted restart, changed-pin rejection, cancellation, profile binding and one-action/revocable TLS pinning in four languages. Final counts and exact packaged assembly hashes are in the .17 handoff; these checks are not remote protocol or global TUN acceptance.

The panel recovery/reboot/1 MiB report is owner-forwarded external evidence only. No Mac reboot, sleep recovery or active global-TUN test is included in .17. Intel is NOT TESTED on physical Intel hardware.


## Internal 0.1.7.18 — 2026-11-14

New native tests run real loopback WireGuard and AmneziaWG cryptographic handshakes with correct and wrong peer keys. Supplemental AnyTLS/TUIC/Mieru encrypted loopback traffic still passes. Quick protocol-reply fixtures cover valid credentials, wrong passwords, wrong TUIC TLS server name and mismatching/truncated DNS responses. An adapter that ignores cancellation verifies that the one-shot worker still returns by its three-second deadline. These fixtures create userspace devices only and do not open OS TUN or change routes.

Managed tests cover preservation of WG keys/PSK/addresses/allowed IPs/keepalive/DNS, HY2 Salamander and TLS validation, no TCP probe for UDP, no ICMP substitution, old-ICMP cache invalidation, handshake/protocol-reply labels and separation from HTTPS evidence. Final exact-package counts/hashes belong to the .18 handoff.

Live fast-family observations: US HY2 authentication about405–445ms, AWG authenticated receipt212ms and Mieru authenticated small reply377ms in the recorded development runs; per-build and exact-package evidence are separate. Direct WG/TUIC fail while both pass a diagnostic HY2-carried route with complete577-byte HTTPS bodies and identical SHA256. The diagnostic used no OS TUN. This is not all-family/global-TUN acceptance. Intel remains NOT TESTED on physical Intel hardware.

Other UDP core dialects use their original full profile in a temporary local-only Agent plus a small DNS-over-TCP reply, preserving masks and TLS options rather than discarding them. No direct retry or destination HTTPS GET occurs. Loopback fixtures reject wrong IDs and rejected CONNECT responses. The four-second attempt deadline is followed by bounded Agent shutdown cleanup. Unsupported/unavailable engines remain unavailable.


## Panel32 / local0.1.7.19

Run the four canonical feed files and11 independent status examples from the final Panel2.0.1 handoff through the exact Mac assembly. Preserve the original fixture hashes and the status fixture's7db0753 provenance. Record each item accepted/unsupported/rejected, stable IDs/order and state-preserving merge/restart. Invalid VayDNS and unknown finite WS fixtures must stay visible in results; the fixtures are not live profiles.

Synthetic EC certificates cover DER versus SPKI, hash/expiry/notBefore mismatch, multiple/mixed PEM/key, wrong binding/item/domain, duplicate keys/items, old ambiguous two-source pins, renewal, explicit recovery and persistence. Headless UI exercises first confirmation/cancel, cancellation token, concurrent request,404/503/TLS/missing status, late profile edits and encrypted-store failure. Real loopback TLS with an untrusted/wrong-host certificate is rejected by the production HTTP client without adding system trust. No Agent/TUN or external customer endpoint is used. Full headless/UI and Panel2/domain/feed/quick suites are separate from physical GUI/network acceptance.

2026-11-15 owner-authorized server45 live checks used the installed .19 DLLs/native engines and loopback proxies. Full HTTP200/577-byte SHA256-matched HTTPS passed18/20 fast paths (three SSH paths additionally exercised through the installed GUI's existing pins); WG/TUIC failed direct quick/HTTPS. Four non-SSH DNS paths passed temporary TCP8.8.8.8/1.1.1.1 and TCP8.8.8.8-only controls; original UDP short checks failed. Four DNS SSH paths reached trust gating without accepting a new key. Both Slipstream GUI paths stopped at companion404, before network payload. HY2 authenticated handshake passed; wrong password and wrong TLS hostname were rejected. DNS/system-proxy snapshots stayed identical and default route stayed en0. Source inputs, per-route stage/body/hash and limits are in ROVUNET-01719-PANEL201-LIVE-TESTS.zip. Historical nested-HY2 results were not rerun or substituted for direct results. Do not replay WG/AWG peer keys concurrently or enable the panel renderer automatically.


## 2026-11-15 saved DNS TCP / SSH follow-up

Fresh follow-up:8/8 installed GUI DNS paths passed HTTPS200/577-byte identical-hash bodies with saved TCP settings; all8 persisted after real refresh and form reopen. Existing GUI SSH pins were reused without new trust acceptance. VayDNS SOCKS retained one failed5-second-connect attempt and a successful10-second-connect retry. Panel legacy route Go reproduction fails canonical trust before the patch and passes after; dry-run applies to exact201 source. This is extracted-function testing, not full panel CI/Caddy deployment. Both OS proxy and DNS snapshots remained identical, route en0, zero residual engines.


## 2026-11-15 unreleased scanner layout correction

Compact DNS result rows keep address/selection, DNS latency and separate DNS/tunnel/HTTPS states visible; technical details use a scoped disclosure, while active progress/errors remain visible. Release build and2139 headless UI checks passed (0 failures), including bounded collapsed height and independent expansion/selection. Source only: installed .19 unchanged; no live/network/TUN action. Installer and physical macOS verification remain pending. Owner reports Canada Panel2.0.2 passes all routes except TUIC across multiple apps; this is owner evidence, not new macOS acceptance.


## Installed0.1.7.20 scanner layout update

Internal0.1.7.20 packaged forARM/Intel and installed/opened on the ownerARM Mac. All492 installed files match the signed package payload;2139 UI assertions passed. DNS/system proxy snapshots stayed identical, default route en0, no active engines. Scanner row compaction only; no network protocol or trust change. Native engines/helper reused from19; physicalIntel and physical scanner-layout feedback remain pending. Public release HOLD. See installation receipt in the local0.1.7.20 delivery; the source snapshot records build-time bytes and later documentation is operational evidence.


## Owner acceptance and preview readiness —2026-11-15

Owner feedback on2026-11-15 accepts the actual0.1.7.20 scanner UI and reports excellent daily TUN operation. Daily-use acceptance is distinct from forced-termination/sleep-wake recovery and kill-switch gates, which remain open. Apple Developer ID/notarization is currently unavailable to the owner and is not an absolute preview blocker; local signing must be disclosed. A preview with explicit limits is recommended for manager/owner review; public publication HOLD has not been lifted by this readiness assessment. Intel hardware remains untested. Canada Panel2.0.2/TUIC observations remain owner reports, separate from historical server45 evidence.


## Final publication readback —2026-11-15
GitHub independently returns draft=false, prerelease=true, five uploaded assets. All five remote digests/sizes match exact staged local bytes. Four root README variants, four Mac guides and the release record were read back at main; new version links and the four-language Open Anyway guide are present. These are publication/document checks, not new protocol, Gatekeeper installation, physical Intel, disruptive recovery or battery tests. Internal20 still has2139 scoped UI assertions and492 matching installed ARM files; all11 native engines and helper are reused from19. Earlier19/18 and owner Canada2.0.2 connectivity evidence remain distinct. Published VERIFICATION.json retains the historical LOCAL_DRAFT_NOT_UPLOADED status field; final API receipt/report records actual public state without silently replacing the asset. No routing/TUN/proxy mutation was performed for publication or reporting.

### Build 31 update delivery

Build 31 update delivery: update fixtures 57/57, Apple Silicon local network checks 29/29, both package payloads match staging. Intel was cross-built; no physical Intel runtime test.

## Beta 34 candidate tests
New deterministic fixtures: source country scoping (unrelated source remains visible), bounded TCP probe concurrency 12 and no dropped attempts, TrustTunnel parser/editor/HTTP2/QUIC distinction, secure authenticated loopback and verification refusal. Go relay tests ported from Windows Preview 20. These additions are test definitions, not passing evidence until the exact CI run completes.

## Design Review 02 regression coverage (pending fresh CI)
The previous run 51031193900 passed all 398 shared domain fixtures, managed suites and native protocol/relay/network/DNS fixtures on both architectures; Intel review DMG verified. ARM review signing hit a runner clock error and the retry was cancelled in the queue. The revised candidate tests the owner-approved portrait layout at 320/390/420/820/1440 DIP in English and Persian, persistent lower buttons during scrolling, reparenting of the same 56/80 DIP Connect action across the breakpoint, right placement in wide mode, no invented traffic samples, and scoped country count/summary. Preserve native ad-hoc signature verification and DMG checksum validation; explicit no-timestamp ad-hoc signing avoids a timestamp-server dependency. The current source must pass again before acceptance.
