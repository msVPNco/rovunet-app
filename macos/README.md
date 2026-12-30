# Rovunet for macOS · 0.2.1 Beta 36

Local review build **0.1.7.44** for macOS 15 or newer. [Beta 35](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.2.1-beta.35) remains the published version.

## Free connections

Use Add to home on Aether · WARP or Tor. Connect from the card and remove it from the card menu. WARP supports a local proxy and an experimental macOS TUN path. Install the updated TUN service from Settings before using TUN with build 42. The older service does not recognize this build. WARP does not silently downgrade to a proxy. Choose Auto or a country on the home card. Auto accepts the exit chosen by WARP. Choosing a country restricts accepted exits to that country, so a connection can fail if it is unavailable. Successful HTTPS with a matching Cloudflare trace is required before the connection is shown as active. A gateway pin mismatch over HTTP/2 triggers one HTTP/3 retry with the same TLS checks.

Mahsa, Anonymous and personal subscriptions remain available. Manage subscriptions to edit, refresh, delete or disable opening refresh. The retired official feed and its two known v2 locations are removed by URL during migration.

## OpenVPN and the connection card

The macOS package contains its own OpenVPN client. For panel TCP profiles, refresh the private subscription and select the OpenVPN path. No Windows installer, external client or extra kernel extension is required. The panel path is limited to eligible active, unmetered accounts without expiry. With TUN and Kill Switch enabled, the client uses the verified VPN socket’s remote IP for the endpoint rule. Protected TCP opens a fresh authenticated data connection after the firewall is ready. This can add a few seconds. If the endpoint is unavailable, startup stops before any routing change. Plain TCP ping is a reachability check. Use the HTTPS check to verify traffic. The shield opens connection details. Add and Connect stay together in the status card when you resize the window.

## Installing a review build

1. Choose Apple Silicon for an M-series Mac or Intel x64 for an Intel Mac. Compare the PKG SHA-256 with the value delivered for that build. Keep the previous installer.
2. Disconnect and quit with Command-Q. Install the PKG into Applications. Leave profiles and Keychain entries in place. If prompted after launch, unlock saved profiles on the Mac.
3. For system-wide VPN, check **Settings → Install / update TUN service**. Install the bundled service before first use or when the signed client changes. Verify its status before enabling TUN. Local app proxies work independently.
4. This local build is ad hoc signed. Developer ID signing, notarization and the Intel hardware run remain open.

## Changes since Beta 34

- Saved sources can refresh on launch and on return from the menu bar. Control this per source in Manage collections. Launch at login is optional.
- Search by localized country, code or flag. Missing labels can use offline IP ranges after the engine manifest has been verified.
- Quick and HTTPS checks retain independent results. The network monitor tracks loss, jitter and spikes. Real transfer checks decide automatic health.
- Updates preserve subscription ownership. Removed edits, pinned rows and chain dependencies are kept outside the selectable list for review.

[راهنمای نصب](packaging/INSTALL-FA.txt) · [گزارش فنی](docs/BETA35-FA.md) · [Testing](docs/TESTING.md) · [Handoff and release notes](docs/BETA35-HANDOFF.md)

## Build and corresponding source

Use a complete checkout of the exact review commit. macos projects reference portable sources and locale files under windows in that same tree. Do not mix branches. Both architectures use .NET 10, pinned Avalonia 12.1.6, ZXing.Net 0.16.11 and BouncyCastle.Cryptography 2.7.0. See the [handoff](docs/BETA35-HANDOFF.md) for native components, build tools and remaining checks.

```powershell
./scripts/build.ps1 -Rid osx-arm64
./scripts/build.ps1 -Rid osx-x64
dotnet run --project tests/Rovunet.SharedRegression -c Release
dotnet run --project tests/Rovunet.UiTests -c Release -- artifacts/ui
```

All outputs remain under macos/artifacts. The PKG installs to /Applications without running the GUI as root. Profiles remain encrypted in the existing application store, with the key in the user's Keychain. Failed unlock does not replace saved data.

AGPL-3.0; upstream component licenses, source pins and attribution are retained. macOS releases use macos-v tags and do not replace repository-wide Latest.
