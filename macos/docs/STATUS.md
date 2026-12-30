## Build 42 · macOS

Build 42 uses a temporary exact IPv4 host exclusion for the verified MASQUE gateway only. A new native helper is required. No global preference change.

## Beta 36 · build 41 · local WARP TUN candidate

Build 40 suppressed TUN in the UI, rejected direct TUN requests in the agent, and omitted Aether from the native engine list. Build 41 forwards the requested mode and checks service compatibility. Reinstall the bundled service from Settings. The TLS-verified WARP path passed through an isolated Darwin packet channel on arm64. Live default-route replacement has not been tested.

## Beta 36 · build 39 · local review

Based on macOS dd1bc5eb, compared with Android release/android-code73-warp at 13e9d607. Windows 0.2.7 was unavailable at review time. Only macOS files changed. No production signing or release. The Apple Silicon session failed at gateway identity verification. Do not mark the feature live or release until verified on a real network.

## macOS 0.2.1 Beta 35 · local candidate

Build 0.1.7.38 is for local Apple Silicon review. It includes the earlier shutdown, disconnect and latency work, offline country labels, source-scoped startup refresh, and per-row shared balances. The installed TUN helper and routing policy are unchanged. The GitHub builds are authorized. VPS acceptance of new quota-only donations, tagging and public release are deferred. See [the review notes](BETA35-FA.md).

Build 35 rejected the panel’s compression prohibition before negotiating TLS. A local Apple Silicon run reproduced that error, then received HTTP 200 and the complete expected HTTPS body via both loopback proxy types with the rebuilt engine. Both listeners closed. Default routes, DNS, interface list and system proxy were unchanged. Build 36 still stopped with MAC_TUN_KILL_SWITCH_UNAVAILABLE because the outer transport appeared as a loopback proxy. Build 37 forwards only the authenticated OpenVPN socket’s remote IP for that lease. The protected request, rule generation, DNS and HTTPS passed with the saved profile on an isolated stack. The owner reported a connected session without page loads on build 37. The existing TCP stream predated the packet filter state. To test that explanation, build 38 uses a second authenticated TCP connection on the original uplink after the lease starts. No packet filter or service changes. Live system-wide OpenVPN traffic on build 38 still requires separate acceptance.

## Local arm64 follow-up to 2a516af

The unresponsive probe case now exits through one shared stop operation. The tray hides the ordinary window and does not veto OS shutdown. A signed test app passed the proxy authorization round trip on the Mac that returned -60008 under the command-line host. This establishes only read access and session transfer. No authorization policy or production TUN helper was changed.

# macOS local review · 2026-12-27

Apple Silicon, local only. The shutdown regression reproduced with the original assemblies. The revised window accepts OS shutdown and still hides on a normal close when configured. Managed Release outputs were built without owner keys. Installed software and GitHub were left unchanged. This branch is not cleared for distribution. See [the Persian report](LOCAL-MAC-FA.md).

V2 subscription rotation on an existing panel now waits for fresh account status. Ten local checks cover early responses, retry, encrypted persistence and a second verified account. The separate Linux panel QA was not run.

## Beta 34 approved Design Review 02 revision (candidate)
The owner confirmed the supplied offline HTML reference (Android Code 70), including an explicit wide-window Connect override. The compact home uses fixed lower Add/Connect controls, a 420 DIP default, a 320 DIP minimum, and a 760 DIP adaptive breakpoint. Wide content preserves a 360–440 DIP portrait pane, draws real sampled network rates in a secondary pane, and moves the sole Connect action to the physical right at 80 DIP. No synthetic traffic or new Free credentials. The prior exact candidate passed both architecture managed/native fixtures and Intel DMG validation; the ARM signing attempt encountered runner timestamp skew and its queued retry was cancelled. This changed source requires a fresh two-architecture CI run. No publication.
