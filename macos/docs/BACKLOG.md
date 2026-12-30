## Beta 36 release blockers

- Recheck [Aether 2.5.0](https://github.com/CluvexStudio/Aether/releases/tag/v2.5.0) gateway compatibility with upstream. Keep TLS verification and pins intact. Require two HTTPS bodies, a matching country, reconnection, real network change and clean disconnect. Run on physical Intel separately.
- Validate installed WARP TUN and helper upgrade, split apps, gateway changes, kill switch and cleanup on a disposable Mac before release. Retire the obsolete Free metadata step in the external CI workflow before a future release run. This change does not edit workflows.

## Beta 35 acceptance still pending

- Wait for the owner's new panel deployment. Check signed meter samples shared across one donation, null expiry, exhaustion with source retirement, and failure recovery on the live VPS.
- Validate a login on a separate user account, actual sleep and shutdown, and a long-lived WebSocket across a physical route change. Do not disrupt a working session to gather this evidence.
- Check the Intel and Apple Silicon installed TUN jobs. Verify the panel OpenVPN TCP path in system-wide mode separately on an isolated Mac before claiming that combination. Compare protected TCP on build 38 with the reported build 37 page-load failure. Confirm the bottom status card with the owner before publication.

## Follow-up acceptance

The read-only proxy authorization test now runs in a locally signed Mac app. Keep interactive SCPreferences write/restore, live utun, physical shutdown, and an actual network handover as separate acceptance checks. A successful authorization round trip does not verify them.

## Local arm64 review · 2026-12-27

- Recheck a real shutdown with an active session in a disposable macOS guest. Validate authorized proxy recovery, sleep, forced stop, network change, split routes, DNS leaks and fail-closed behavior there.
- Record actual utun MTU and selected route in that guest, including a direct negative control, before using any value. The offline selection tests have no production side effects.
- Check Intel, signed distribution, official private build inputs and live Free, resolver and OpenVPN endpoints separately. Recheck native VoiceOver and interaction with a fully expanded 500-path list. Track the remaining UI timer gaps and animation CPU.
- [Evidence and remaining limitations](LOCAL-MAC-FA.md).

# Remaining work — 0.1.7 Beta 1

All original requests, origins, priorities, dependencies, acceptance criteria and next steps are retained individually in TASK-REGISTRY.json and the two tables in WORK-STATUS-FA.md. Nothing was dropped because it was absent from the new attachment.

P0: native login-Keychain/upgrade/concurrency acceptance, native restricted-helper authentication and TUN recovery, exact Intel package acceptance. Existing controls are retained and host defects repaired; device-dependent results remain unknown.

P1: native family-by-family traffic and trust/identity rotation, DNS two-stage results and persistence, live failover, native menu/Finder/14-inch visuals, remaining advanced editor dialect parity. Mahsa source currently contains TLS_UNVERIFIED rows, so strict atomic update fails safely; do not weaken identity verification to make a public feed appear successful. Follow the documented low OpenSSL advisory with a validated update when available.

The attachment promotes persistent Kill Switch to P1 only after M1.2 native TUN recovery is proven. Distribution identity/signing is also P1: all-engine signing/helper-policy regeneration and notary stages are prepared but require a Mac and existing publisher credentials. Neither item is declared complete.

P2 extensions remain open: forced process routing (local proxy for compatible apps already exists), arbitrary multi-profile chains, full Mieru/multiple bindings and legitimate protected-link support, bounded queued large-bank scanning if needed. These need versioned contracts and independent runtime/negative acceptance; no decorative controls claim implementation.

P3: older macOS support if requested and wider hardware/CPU/RSS/energy measurements. Current minimum remains macOS15, with Metal-first UI unchanged.

The completed managed changes and final package evidence are described in STATUS.md and delivery VERIFICATION.json. Public 0.1.6 remains unchanged; this candidate has no public publication authorization. Historical backlog and stop notes are under history/pre-0.1.7/.

## 2026-11-13 observed native UX review

- Connected/recent path promotion implemented in Local Review 1; validate native reordering and scroll on successful connection.
- Installer 0.1.7.1 displayed stale 0.1.6 welcome/readme/product metadata. Source templates corrected; local review installer uses an explicit local-review label.
- Path name and latency marquee overlap/clipping at narrow native window widths, in English and Persian. Review clipping, column minimums and compact actions.
- Collection usage/unknown/update area consumes excessive vertical space; prefer compact summary and progressive disclosure.
- Floating Add and persistent bottom status obscure lower cards. Verify viewport padding across window sizes.
- Existing error/notice text remains in previous language after switching. Store message keys and arguments for rerender.
- Distinguish selected card from connected card and make single-click vs second-click connection behavior clearer.
- Upgrade unlock copy covers Allow/Always Allow but those OS choices were not reliably observed; test explicit denial, retry and next launch without resetting production Keychain data.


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

## Remaining after 0.1.7.14

Real host routing and recovery under independent macOS, sleep/wake, Wi-Fi handoff, abrupt worker death and reboot. Production private panel/status endpoints, ordinary WireGuard, native Intel, long-term CPU/energy and distribution signing. The existing system-proxy writer still needs the protected system right. Do not expose a new privileged proxy operation through the generic stdin client. Acceptance requires an authenticated application caller and service, fixed loopback operations and per-session ownership, journal and CAS, explicit installation consent and independent recovery tests. No weakening of authorizationdb or keychain protection was used.

## Final installed acceptance0.1.7.14

Canada HY2 direct Wi-Fi and installed helper/app acceptance now have evidence. Remaining release gates include global route/DNS recovery and reboot/sleep/wake, repeating system-proxy authorization, trusted bounded proxy RPC, Developer ID/notarization, Intel, ordinary WireGuard, production panel HTTPS, and long-term energy. All four ACT03 retain partial status. See outputs/review14/ROVUNET-MACOS-01714-MANAGER-FINAL.zip in the local handoff. The already shipped0.1.7.14 source snapshot is retained unchanged.


## Publication and next-update checkpoint 2026-11-14

Release gate for ready .14 is completed by public macos-v0.1.7-beta. Preserve the four partial ACT03 and33+5 commitments. Next: finish validating the native WS hostname bootstrap fix in the active-TUN scenario without changing owner routes; private panel status2 parser/store and alias/period/replay fixtures; single-expanded subscription/collection card state; reduced-motion energy A/B. Bounded proxy RPC, repeat authorization and disruptive recovery acceptance remain open. Do not claim controlled WS fixture success fixes every user WS failure.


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

Completed local implementation: split endpoint ping from precise HTTPS; visible card ping and two menu choices; separate persisted measurement/sort/summary state; automatic initial Slipstream certificate retrieval/reuse; one-action per-profile TLS pin command. Exact tested/installed scope belongs to the .17 handoff.

Remain open: disruptive global TUN/recovery/kill-switch acceptance; repeated system-proxy administrator prompts; independent Smart speed comparison under global TUN; physical Intel acceptance; ordinary WireGuard; trusted Apple signing/notarization; battery/long-duration measurements; production panel status2 endpoint validation; old-dependency security audit and safe certificate expiry/rotation remediation. All four ACT03 partial rows and inherited 33+5 obligations remain retained. HTML/theme migration is paused by the owner. The panel's reboot certificate evidence must not be substituted for Mac acceptance.


## Internal 0.1.7.18 — 2026-11-14

Implemented locally: replace UDP ICMP quick checks with protocol proof; clear old ICMP-only cache; retain independent HTTPS and manual connection. Native wrong-key/authentication/TLS-name/message/deadline negative tests added. Direct WG/TUIC diagnosis now isolates a path/source-dependent UDP failure: both inner configurations pass authenticated HTTPS traffic through HY2, while direct access fails. Further localization requires an alternate direct network or server-side ingress logs/firewall/listener review for UDP51820 (WG) and UDP33444 (TUIC). No server access/change was assumed and no hidden chaining was added.

Still open: direct WG/TUIC on the owner's present network; safe certificate rotation/expiry; global TUN/recovery/kill-switch acceptance; repeated system-proxy authorization; Smart independent comparison under global TUN; trusted Apple signing/notarization; physical Intel; sustained energy/RSS; production panel status2; old-dependency audit. Four ACT03 partial rows and all33+5 inherited obligations remain retained. Theme/HTML migration is paused.


## Panel32 continuation / .19 scope

Implemented locally: Mac-specific authenticated Slipstream companion, full tuple pins, explicit first-use/recovery confirmation, non-destructive legacy migration, GiB/MiB/KiB labels and canonical fixture/status/negative trust coverage. Publication remains HOLD.

Pending panel input: valid canonical VayDNS fields and finite WS native-kind explanation/replacement fixture; do not patch supplied fixtures to claim full acceptance. Owner server45 upgrade/live authorization was received and .19 live checks ran on2026-11-15:18/20 fast paths passed payload, direct WG/TUIC remain open. Prioritize the legacy companion404 for both Slipstream paths and explicit trusted-host/payload follow-up on four DNS SSH paths. Four non-SSH DNS paths passed temporary TCP resolver controls; do not silently rewrite imported UDP settings. No server66 tests. New final panel source/manifest receipt is distinct from the .19 client runtime receipt. Other inherited ACT03 obligations remain open at their previous scope. Publication remains HOLD.


## 2026-11-15 saved DNS TCP / SSH follow-up

Resolved locally: the four previously trust-unconfirmed DNS SSH paths now pass full HTTPS using existing installed GUI pins and saved TCP resolvers; the four non-SSH paths are also saved/tested and survive refresh. Pending Panel: review/deploy legacy .trust.json Caddy matcher fix, verify companion file generation and public endpoint, then explicit Slipstream enrollment and SOCKS/SSH payload. The renderer-off explanation alone is insufficient: legacy writer exists independently. Other prior gates stay open.


## 2026-11-15 unreleased scanner layout correction

Compact DNS result rows keep address/selection, DNS latency and separate DNS/tunnel/HTTPS states visible; technical details use a scoped disclosure, while active progress/errors remain visible. Release build and2139 headless UI checks passed (0 failures), including bounded collapsed height and independent expansion/selection. Source only: installed .19 unchanged; no live/network/TUN action. Installer and physical macOS verification remain pending. Owner reports Canada Panel2.0.2 passes all routes except TUIC across multiple apps; this is owner evidence, not new macOS acceptance.


## Installed0.1.7.20 scanner layout update

Internal0.1.7.20 packaged forARM/Intel and installed/opened on the ownerARM Mac. All492 installed files match the signed package payload;2139 UI assertions passed. DNS/system proxy snapshots stayed identical, default route en0, no active engines. Scanner row compaction only; no network protocol or trust change. Native engines/helper reused from19; physicalIntel and physical scanner-layout feedback remain pending. Public release HOLD. See installation receipt in the local0.1.7.20 delivery; the source snapshot records build-time bytes and later documentation is operational evidence.


## Owner acceptance and preview readiness —2026-11-15

Owner feedback on2026-11-15 accepts the actual0.1.7.20 scanner UI and reports excellent daily TUN operation. Daily-use acceptance is distinct from forced-termination/sleep-wake recovery and kill-switch gates, which remain open. Apple Developer ID/notarization is currently unavailable to the owner and is not an absolute preview blocker; local signing must be disclosed. A preview with explicit limits is recommended for manager/owner review; public publication HOLD has not been lifted by this readiness assessment. Intel hardware remains untested. Canada Panel2.0.2/TUIC observations remain owner reports, separate from historical server45 evidence.


## After public0.1.8 Beta —2026-11-15
Publication and four-language public installation guidance are complete. Still open: disruptive TUN/DNS/route recovery and kill switch; repeated system-proxy admin authorization and authenticated bounded RPC; current-server direct TUIC/WG localization with owner Canada results kept separate; current Slipstream companion/certificate acceptance; production private status2 and incomplete canonical fixtures; physical Intel; independent Smart comparison under global TUN; long-duration battery/RSS; safe certificate rotation/expiry and native dependency/security/license audit. Frozen public VERIFICATION.json still has a historical local-draft status label; clarify stage versus actual publication in next artifact generation without silently changing already published bytes. Preserve all four partial ACT03 and33+5 inherited obligations; HTML/theme migration stays paused. Final manager report identifies these separately from publication completion.

### Build 31 update delivery

Validate physical Intel runtime and perform a live download from public 0.1.8-beta after both PKGs and the update manifest are uploaded.

## Beta 34 gates
- [ ] Both native architecture builds, protocol/HTTPS and relay tests.
- [ ] Real TUN/UDP and app install/update verification on each architecture.
- [ ] Compare real 80-path test latency and outcomes with Beta 33 (not inferred from bounded concurrency).
- [ ] Owner-approved Free catalog metadata and signed/notarized installation.

## Design Review 02 review candidate
- [ ] Inspect exact CI screenshots and test evidence at narrow and expanded sizes, including both language directions, no horizontal clipping, and right-aligned enlarged Connect in wide mode.
- [ ] Verify final ARM and Intel review DMGs from the same commit; no Release or tag.
- [ ] Owner/physical device acceptance for signed/notarized installation, actual public Free network, TrustTunnel system TUN, long-duration throughput, recovery, kill-switch, sleep/wake, and full visual parity for all forms remains open. Preserve the currently shipped Beta 33 assets and Windows/Android sources.
