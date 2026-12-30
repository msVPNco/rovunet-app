[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 36

**Pre-release · build 0.1.7.44 · macOS 15+**

| Mac | Installer and checksum |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.36/Rovunet-macOS-0.2.1-beta.36-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.36/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.36/Rovunet-macOS-0.2.1-beta.36-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.36/SHA256SUMS.txt) |

## Install the app and TUN service

1. Choose **Apple Silicon** for an M-series Mac or **Intel** for an Intel Mac. Check **Apple menu → About This Mac** if unsure. Verify the PKG against the SHA-256 file above.
2. Disconnect and quit Rovunet with **Command-Q**. Run the PKG, then open Rovunet from Applications. Keep existing profiles and Keychain entries.
3. For system-wide VPN, go to **Settings → Install / update TUN service**. Complete the macOS administrator prompt. Repeat this step after upgrading to Beta 36 so the service matches the app.
4. Enable **System-wide VPN (TUN)** and connect. If you only need a local app proxy, leave TUN off. Switching network routes can interrupt existing calls or chat sessions.

## OpenVPN TCP and connection controls

Refresh your eligible private subscription, select **OpenVPN TCP** and connect. The Mac app includes the client. With Kill Switch enabled, the app verifies the server before starting a fresh connection through the protected route. Allow a few extra seconds. Use the HTTPS test to check data transfer.

## WARP and Tor

Open **Get free connection** and add **Aether · WARP** or **Tor**. Each has its own home card. On the WARP card, start with **Auto** and press Connect. If the selected country is unavailable, select **Use Auto** and reconnect. A first attempt can fail. Check the connection details before retrying. Keep TLS verification enabled.

The official Rovunet Free source has been retired. Mahsa, Anonymous and private subscriptions remain available.

### Opening the package without Apple signing

This preview uses a local ad hoc signature and has no Apple Developer ID or notarization. macOS may therefore display “Apple could not verify…” or “Not Opened.”

1. Download the processor-matching PKG only from the [official Rovunet release](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.2.1-beta.36) and compare its hash with that release's `SHA256SUMS.txt`.
2. Open the PKG. If the Apple verification warning appears, click **Done**.
3. Open **Apple menu → System Settings → Privacy & Security**, then scroll to **Security**.
4. Find the blocked-file message for **that exact Rovunet file** and click **Open Anyway**.
5. Read the next warning. Only if you trust the file's source, **personally click Open and complete any Touch ID or Mac password confirmation**.
6. Continue in Installer. Preserve application data and Keychain items when upgrading. If the installed Rovunet app is also blocked, repeat these steps for the app.

If Open Anyway is missing, try opening the same file again, then return to Privacy & Security; an administrator's policy may restrict this on managed Macs. Do not disable Gatekeeper globally, remove quarantine through Terminal, or enable “Anywhere.” These instructions cover an unverified-developer warning; stop and investigate the file/hash if macOS explicitly says it will damage your computer or is damaged.

[Apple's official instructions](https://support.apple.com/en-us/102445)

Both packages passed installation, a 128 KiB HTTPS transfer through TUN and route restoration on GitHub runners. A local build on Apple Silicon passed two WARP connections with split TUN. Testing on a physical Intel Mac remains open.

[Release notes](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.2.1-beta.36) · [Source commit](https://github.com/msVPNco/rovunet-app/commit/351cce1e5821a90b8aa6dafd91ce3f2a96ffaab9) · [CI results](https://github.com/msVPNco/rovunet-app/actions/runs/52802847100) · [Previous 0.1.8 Beta record](releases/0.1.8-beta.md)
