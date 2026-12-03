# Rovunet macOS — internal 0.1.7.18 candidate

Native Mac interface for Rovunet, with separate Apple Silicon arm64 and Intel x64 PKG packages. Requires **macOS 15 or newer**. This candidate retains the .15 improvements and fixes legacy status1 partial usage with a null cap, clarifies the three path modes, adopts a live session without reconnecting when monitoring is selected, and bounds precise temporary tests. It retains TCP endpoint ping and adds authenticated UDP protocol checks: HY2 authentication, WireGuard/AWG Noise receipts and small authenticated protocol replies for TUIC/Mieru. Old ICMP-only UDP receipts are invalidated. Precise HTTPS remains separate. The UDP worker has a three-second budget and a four-second host deadline. Ping results never become verified data evidence. Slipstream first-use public certificates are retrieved and encrypted automatically under the owner-authorized first-use policy; existing pins are retained. Smart independent candidate speed comparison remains unavailable with global TUN. HTML UI concepts are separate previews, not a shipped renderer. Apple Silicon local/isolated tests are recorded separately from global TUN acceptance. **Intel is NOT TESTED on physical Intel hardware.** Global TUN/recovery/kill switch remain experimental. The candidate uses prospective public version0.1.8-beta; it does not replace an existing release.

[Published 0.1.7-beta / internal0.1.7.14](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.1.7-beta) · [فارسی](https://github.com/msVPNco/rovunet-app/blob/main/docs/macos/README.fa.md) · [English](https://github.com/msVPNco/rovunet-app/blob/main/docs/macos/README.md) · [Русский](https://github.com/msVPNco/rovunet-app/blob/main/docs/macos/README.ru.md) · [简体中文](https://github.com/msVPNco/rovunet-app/blob/main/docs/macos/README.zh-CN.md)

## Install or update

Disconnect normally, quit Rovunet with Command-Q, run the PKG for your processor, then open it from Applications. Keep profiles, subscriptions and Keychain items; retain the previous installer for rollback without clearing data. No DMG is supplied for this candidate. Local ad-hoc signatures are not Developer ID or notarization. Do not disable Gatekeeper. Use the matching dev.4 TUN helper only when needed; global TUN acceptance remains outstanding. Local proxy testing does not need TUN.

M1/M2/M3/M4 and newer M-series Macs use **AppleSilicon-arm64**. Intel Macs use **Intel-x64**. Display size and Air/Pro do not need different packages.

## Features and scope

Compact 14-inch layout, four languages/themes, localized four-state menu-bar mark, subscriptions with usage/expiry, fixed save/apply actions, per-profile selection modes, DNS resolver discovery and separate real tunnel verification, system proxy, opt-in TUN and local proxy for compatible apps such as Telegram. SSH retains first-use host-key approval. Slipstream public certificate first enrollment is automatic; a known changed pin is rejected. The per-profile TLS exception command retrieves and saves its certificate pin without a second confirmation page. Standard CA TLS remains enabled. Manual connection is independent of scans and ping.

[Capability matrix](docs/CAPABILITIES.md) · [Validation scope](docs/TESTING.md) · [Remaining work](docs/BACKLOG.md). See the release's VERIFICATION.json and SHA256SUMS.txt for exact artifact evidence. Hardware owner acceptance covers the Apple Silicon functional base, not an exhaustive protocol or Intel hardware test.

## Build and corresponding source

Keep macos/ beside the unchanged Windows source at **562a3d71670ceb7de909146bf68116d5cc614496**: portable Core projects use explicit source links. The release source archive includes that exact dependency tree. Do not substitute the repository's newer Windows code without revalidating compatibility.

Tools: .NET SDK 10.0.403, Go 1.27.3, PowerShell 7, Python 3, Git. Avalonia 12.1.6 and ZXing 0.16.11 are locked. Native archives, sources and notices are pinned; all eleven engines and private dependencies are recorded per architecture. Native source is supplied separately with the release.

```powershell
./scripts/build.ps1 -Rid osx-arm64
./scripts/build.ps1 -Rid osx-x64
dotnet run --project tests/Rovunet.SharedRegression -c Release
dotnet run --project tests/Rovunet.UiTests -c Release -- artifacts/ui
```

All outputs remain under macos/artifacts. The PKG installs to /Applications without running the GUI as root. Profiles remain encrypted in the existing application store, with the key in the user's Keychain. Failed unlock does not replace saved data.

AGPL-3.0; upstream component licenses, source pins and attribution are retained. macOS releases use macos-v tags and do not replace repository-wide Latest.
