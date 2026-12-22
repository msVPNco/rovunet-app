# Rovunet macOS — 0.1.7 Beta 1, 2026-11-12

Implementation was explicitly resumed by the owner. This is a new local review candidate, not a public release. Published 0.1.6 Beta and its frozen files remain unchanged. Windows and Android application sources are read-only and unchanged.

Implemented in this candidate:

- About: official Telegram channel, optional support in four languages, exact USDT/TRC20 wallet copy and verified QR/PNG export. English-only legal attribution remains small; the in-app update action is immediately above it.
- Check/download newer compatible Mac releases, with explicit active-proxy routing or direct HTTPS when disconnected, route-change restart, size/SHA-256 validation, progress and cancellation. No automatic installation.
- Red disconnected/error/failed-test text, green fresh success and gray old measurements. Late probes cannot overwrite a new or disconnected session.
- Encrypted-store stale/unloaded writer rejection; failed/corrupt/oversized loads cannot replace existing data. Existing Keychain identity, encryption format and explicit unlock are preserved.
- Mac-owned Mahsa direct fetch/decode, legacy-source migration before request, atomic replacement and preservation on any failure. Only Mahsa and Anonymous remain prepared sources; their raw URLs are hidden from subscription forms. Patterniha is removed from prepared sources and its update path.
- Signing preparation covers all eleven engines and regenerated helper policy; separate notarization and dual-architecture native CI templates are prepared, not executed.

2057 managed host checks pass. Four fresh Go TUN control tests and isolated Linux traffic/cleanup checks also pass. A separate live-feed check reports Mahsa TLS_UNVERIFIED and Anonymous 111 accepted / 72 explicitly rejected: this is not counted as a fully passing live import sweep. Exact final file hashes, source commit, architecture/seal/tamper results and fresh/reused scope are in the delivery VERIFICATION.json.

Target: macOS15+, Apple Silicon arm64 and Intel x64. Intel remains limited testing. The owner accepted the older Apple Silicon dev.6 functional base; that is not native acceptance of this changed candidate. All eleven native engines and six dependencies are reused unchanged, not newly rebuilt.

Native Keychain, AppKit/tray/Finder, physical protocol traffic, TUN recovery and signing acceptance remain open. The full 19 earlier tasks and 14 attachment/shared rows are retained in [WORK-STATUS-FA.md](WORK-STATUS-FA.md) and [TASK-REGISTRY.json](TASK-REGISTRY.json). Historical records, including superseded stop notes, are archived under history/pre-0.1.7/ and do not govern this resumed pass.

## 2026-11-13 native Mac review

The owner supplied the exact 0.1.7 Beta 1 delivery on USB. Its arm64 PKG and source ZIP SHA-256 match the delivery list. Native Installer upgrade completed, Info.plist and receipt identify 0.1.7.1. Existing encrypted profiles loaded after the unlock flow. No administrator password prompt was observed during this upgrade; this does not establish clean-install behavior. REALITY 1 TUN routed via utun90 and HTTPS returned 200 with and without DNS.

Local Review 1 (bundle build 0.1.7.2) adds active/recent connection ordering, expands the connected collection and scrolls to the top on success. Original profile order is preserved. Managed UI suite: 1442 checks, zero failures. Native engines and TUN policy are reused unchanged. Native final review is recorded separately in the delivery report. No publication.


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

## 0.1.7.14 local review

Built from the frozen 0.1.7.13 source. Verified 491 packaged files and ad hoc app seal. User traffic kept its existing route in each trial. Hysteria 2 on the US (45) and Canadian (66) profiles, plus Canadian Trojan, WS and XHTTP, returned HTTPS 200 after a matching DNS answer through an isolated Darwin packet interface. The Canadian WS envelope chose the native transport helper. US HY2 and Canadian WS were also tested with the physical Wi-Fi as the observed underlying route. Operational logs record assembly and harness hashes per run. Review artifacts distinguish earlier test builds from exact final package binaries.

## Final installed acceptance0.1.7.14

Version0.1.7.14 and its matching0.1.0-dev.4 native helper are installed on the owner's Mac. All491 app files match the expanded package. Encrypted profile bytes were preserved through install before launch. Canada HY2/SALAMANDER, server.example.invalid:443 ->198.51.100.66, passed installed Agent HTTP/SOCKS/full-body probe and isolated Darwin DNS+HTTPS on underlying Wi-Fi. Codex's established external peers used en0 before and after. The final manager ZIP supersedes the pre-install report and preserves its frozen package/source.


## Publication and next-update checkpoint 2026-11-14

Public Local Preview published as macos-v0.1.7-beta, following macos-v0.1.6-beta, from frozen internal build0.1.7.14. URL: https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.1.7-beta . Tag commit ab577440f17193fd43cfbe761f63e2d2bffdacd8; frozen source1375 file hashes/modes matched. Arm64 PKG and source were downloaded from that release and their SHA-256 matched the frozen artifacts. An additional Intel x64 package is cross-built from the same frozen source; physical Intel launch/install/network tests NOT performed. The working-tree native WS bootstrap change is separate, not installed or shipped in this release.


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

The owner paused HTML/theme changes. Card testing now performs endpoint ping, with separate Quick test (ping) and Precise test (HTTPS) commands. TCP endpoints use a TCP handshake; UDP/QUIC families use ICMP host echo, including AmneziaWG. The three-second total deadline includes lookup. No engine, authentication, TLS, HTTPS, TUN or system proxy mutation occurs in the quick branch. Lack of an ICMP answer is not proof a UDP configuration is broken. Results, summaries, sort order and persisted caches remain separate from HTTPS evidence. Live HTTPS monitoring retains its own verified-session state.

Under the owner's explicit instruction, Slipstream first-use public certificate discovery saves one domain-scoped certificate in the encrypted store without a confirmation page. Cached identities are reused; explicit discovery of a changed known pin is rejected without replacement. Cancellation or a changed profile cannot commit a late identity. Connect, detailed tests, automatic probes and resolver precise verification share this path. Ordinary CA TLS is unchanged. Invoking the existing per-profile TLS exception command now fetches and stores the exact certificate pin in one action, preserving the warning, profile-content binding and revocation. SSH host-key approval is unchanged. Private client keys/certificates cannot be invented or obtained from a server by this feature.

The panel owner's forwarded report records a successful active-tunnel/reboot Slipstream recovery and 1 MiB hash checks plus SQLite update regression. It is panel-side evidence, not a Mac reboot or a new macOS traffic acceptance result. Old-dependency audit remains open. All eleven native engines and dev.4 TUN helper are reused unchanged. No host TUN, network service, DNS/proxy setting or reboot was used for this change. The exact package/hashes, tests and installation outcome are recorded in the local .17 handoff. Public preview remains .14.


## Internal 0.1.7.18 — 2026-11-14

UDP quick tests no longer substitute ICMP host echo for protocol success. HY2 completes its own TLS/HTTP3 authentication; WireGuard/AWG require a fresh Noise handshake receipt from the peer. The userspace device is brought up synchronously before its control packet is sent. TUIC5 has no authentication-success acknowledgement, and Mieru may dial lazily, so they require a matching small DNS-over-TCP response inside their UDP transport; no destination HTTPS GET is issued and UDP relay support is not required. Wrong credentials, wrong TLS server name and unrelated DNS messages cannot pass. The one-shot native worker is bounded to three seconds even if a library ignores cancellation; the managed parent has a four-second total deadline. TCP quick ping remains a three-second endpoint check. DNS profiles use their existing authenticated helper handshake, only in the requested DNS phase. SSH identity approval and Slipstream first-use policy are preserved. Manual connection is not gated on quick results.

Quick UI labels distinguish handshake, protocol reply, authentication rejection, certificate rejection and no confirmation. Old .17 ICMP quick entries are removed without erasing precise HTTPS evidence. Quick results never set Measurement.Verified. Raw profiles and per-collection selection policies are unchanged.

Both owner-supplied US WireGuard and TUIC settings failed direct access. Correct IPv4 resolution, explicit endpoint address and disabling early data did not resolve TUIC. In an isolated process, the exact same inner settings succeeded through the working HY2 UDP path: WireGuard Noise receipt626ms and HTTPS200/full577-byte body; TUIC QUIC615ms and HTTPS200/full577-byte body. The two bodies had identical SHA256. Direct WireGuard timed out on its authenticated handshake; direct TUIC failed QUIC before destination TLS. This establishes valid credentials/services through the alternate origin and a direct-path/source-dependent UDP problem, not a bad destination certificate. It does not distinguish ISP/DPI filtering from server firewall/source policy. No server/panel configuration was changed. This diagnostic chain is not an automatic product fallback.

One native engine (rovunet-extra) is rebuilt for both architectures from the retained pinned Mihomo tree with additive Mac-owned outbound handshake methods. The other ten engines and dev.4 TUN helper remain unchanged. No global TUN, system proxy, DNS setting or Codex route is altered by these tests. Public preview remains .14; theme/HTML work remains paused. Exact-package tests and installation are recorded separately in the .18 handoff.

Other UDP core dialects use their original full profile in a temporary local-only Agent plus a small DNS-over-TCP reply, preserving masks and TLS options rather than discarding them. No direct retry or destination HTTPS GET occurs. Loopback fixtures reject wrong IDs and rejected CONNECT responses. The four-second attempt deadline is followed by bounded Agent shutdown cleanup. Unsupported/unavailable engines remain unavailable.


## Internal0.1.7.19 — local Panel2 integration, publication HOLD

Panel candidate06/source2f2c26b689946e0ab9bac10e2c0e48ab9f348fdc is the contract reference. The Mac-owned Slipstream adapter maps both saved feed aliases to the one same-origin trust companion, validates strict public-only PEM, complete DER SHA256, validity/expiry, account/period/item/domain and persists source-scoped bindings separately from legacy domain pins. First-use enrollment requires owner confirmation; first-use standalone TOFU has an explicit unverified-identity warning and new standalone/file pins use the specific profile ID, taking priority over retained legacy domain entries. Known valid pins are reused without a repeat prompt. Explicit review/file recovery can replace an identity after confirmation; ordinary refresh cannot. Legacy pins remain for rollback, and ambiguous domain-wide migration is refused. Missing status, hold, TLS failure or invalid companion never triggers hidden TOFU. This is certificate/account identity preflight, not a panel session API.

Units now read GiB/MiB/KiB at unchanged1024 divisors, using Decimal for display only. Stored byte counts remain exact int64. Existing status2, atomic staged refresh, local overrides and checkpoint history are retained. New private requests use no-store and companion redirects are restricted to the canonical same-origin path. No native engine is rebuilt; all11 and the dev.4 helper are inherited from .18.

Canonical synthetic feed acceptance is28/30,27/29,5/6,5/6: both VayDNS examples lack required key/resolver-policy fields; the two finite WS examples explicitly encode native kind unknown. They remain rejected/unsupported with reasons; guards are not weakened and display names are not used to infer a different protocol. Placeholder WG/AWG key import is not crypto acceptance. See Panel32 fixture matrix and report.

The owner authorized server45/atlasmd.info live checks on 2026-11-15 after the panel upgrade receipt. Installed internal build .19 passed full HTTPS status/body/hash on18/20 fast paths; direct WG/TUIC still failed. Four non-SSH DNS paths passed with temporary TCP resolver variants, including a same-resolver8.8.8.8 control; original UDP short tests failed. Four DNS SSH paths need trusted-host/payload follow-up. Both Slipstream GUI preflights stopped at the missing companion (HTTP404). Server66 was excluded; no OS TUN or system proxy was enabled. Public .14 preview remains unchanged; .19 local packages are not public or Developer-ID/notarized. TUN/recovery/kill switch, physicalIntel and long-run energy gates remain open. See the separate ROVUNET-01719-PANEL201-LIVE-TESTS.zip evidence appendix; this documentation update does not alter frozen .19 artifacts.


## 2026-11-15 saved DNS TCP / SSH follow-up

Installed .19 owner configuration follow-up on2026-11-15: eight server45 DNS profiles (Soar/DNSTT/NoizDNS/VayDNS, non-SSH and SSH) now save TCP8.8.8.8/1.1.1.1 local overrides. All eight passed complete HTTPS through installed GUI loopback proxies; same-subscription refresh preserved all eight settings. Slipstream remains blocked at missing legacy companion. Canonical panel201 legacy publisher writes trust but its Caddy matcher omits .trust.json; a tested minimal panel patch is prepared, not deployed. OS TUN/system proxy stayed off; binaries unchanged; release HOLD.


## 2026-11-15 unreleased scanner layout correction

Compact DNS result rows keep address/selection, DNS latency and separate DNS/tunnel/HTTPS states visible; technical details use a scoped disclosure, while active progress/errors remain visible. Release build and2139 headless UI checks passed (0 failures), including bounded collapsed height and independent expansion/selection. Source only: installed .19 unchanged; no live/network/TUN action. Installer and physical macOS verification remain pending. Owner reports Canada Panel2.0.2 passes all routes except TUIC across multiple apps; this is owner evidence, not new macOS acceptance.


## Installed0.1.7.20 scanner layout update

Internal0.1.7.20 packaged forARM/Intel and installed/opened on the ownerARM Mac. All492 installed files match the signed package payload;2139 UI assertions passed. DNS/system proxy snapshots stayed identical, default route en0, no active engines. Scanner row compaction only; no network protocol or trust change. Native engines/helper reused from19; physicalIntel and physical scanner-layout feedback remain pending. Public release HOLD. See installation receipt in the local0.1.7.20 delivery; the source snapshot records build-time bytes and later documentation is operational evidence.


## Owner acceptance and preview readiness —2026-11-15

Owner feedback on2026-11-15 accepts the actual0.1.7.20 scanner UI and reports excellent daily TUN operation. Daily-use acceptance is distinct from forced-termination/sleep-wake recovery and kill-switch gates, which remain open. Apple Developer ID/notarization is currently unavailable to the owner and is not an absolute preview blocker; local signing must be disclosed. A preview with explicit limits is recommended for manager/owner review; public publication HOLD has not been lifted by this readiness assessment. Intel hardware remains untested. Canada Panel2.0.2/TUIC observations remain owner reports, separate from historical server45 evidence.


## Public0.1.8 Beta and final manager report —2026-11-15
Owner explicitly authorized publication: macos-v0.1.8-beta is public prerelease (not draft), mapping to unchanged internal0.1.7.20. ARM and Intel PKGs plus exact source, checksums and verification are published. Tag/documentation commit b0a6c601227957b961198bed2a5730ed09e5f0d0; subsequent four-language unsigned-install guide on main is9ce0a699a4e741c901cdf67b763f55fb29e2e865. The actual application source remains local snapshot71adb8900c68fb3b97f97903877902db718f586a, supplied as the explicit source asset; automatic GitHub tag archives are not the exact application source. Owner UI/daily-TUN acceptance does not close recovery/kill-switch gates. Final Persian report and verified lightweight evidence ZIP are in deliveries/0.1.8-beta and on Desktop as ROVUNET-MACOS-018-BETA-FINAL-MANAGER-REPORT.zip. Earlier HOLD statements are historical; publication authorization does not close remaining technical work.

### Build 31 update delivery

Build 31 update delivery contains both macOS installers and an architecture-aware update manifest. The app now identifies itself as 0.2.1-beta.31.

## Beta 34 candidate (unvalidated)
Exact starting commit: 26a7f1d7950bfba75e4a0da667660a2fc6f27084. Candidate implements source-scoped country filters, contextual wide UI, bounded TCP quick probes, TrustTunnel HTTP/2 and QUIC HTTP/3 parser, manual editor and a pinned native helper. Release and native acceptance remain blocked until the exact build is tested. TrustTunnel TUN is explicitly blocked pending privileged acceptance; no Free credential or signing identity is generated.
