[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 34 · TUN fix

**Pre-release · build 0.1.7.34 · macOS 15+**

| Mac | Installer and checksum |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |

## Install the app and TUN service

1. Disconnect and quit Rovunet before upgrading. Download the PKG for your Mac and verify it against the release checksum.
2. Install the PKG and open Rovunet.
3. Open **Settings**, choose **Install TUN service**, and approve the macOS administrator prompt. Install the service again after upgrading from an earlier Beta 34 build so it matches the new app.
4. Enable TUN and connect.

### Opening the package without Apple signing

This preview uses a local ad hoc signature and has no Apple Developer ID or notarization. macOS may therefore display “Apple could not verify…” or “Not Opened.”

1. Download the processor-matching PKG only from the [official Rovunet release](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) and compare its hash with that release's `SHA256SUMS.txt`.
2. Open the PKG. If the Apple verification warning appears, click **Done**.
3. Open **Apple menu → System Settings → Privacy & Security**, then scroll to **Security**.
4. Find the blocked-file message for **that exact Rovunet file** and click **Open Anyway**.
5. Read the next warning. Only if you trust the file's source, **personally click Open and complete any Touch ID or Mac password confirmation**.
6. Continue in Installer. Preserve application data and Keychain items when upgrading. If the installed Rovunet app is also blocked, repeat these steps for the app.

If Open Anyway is missing, try opening the same file again, then return to Privacy & Security; an administrator's policy may restrict this on managed Macs. Do not disable Gatekeeper globally, remove quarantine through Terminal, or enable “Anywhere.” These instructions cover an unverified-developer warning; stop and investigate the file/hash if macOS explicitly says it will damage your computer or is damaged.

[Apple's official instructions](https://support.apple.com/en-us/102445)

The Apple Silicon and Intel CI jobs both installed the release package, transferred HTTPS traffic through TUN, and verified route restoration. The Apple Silicon package was also tested on a physical Mac.

[Release notes](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [Source commit](https://github.com/msVPNco/rovunet-app/commit/960bbbf79849925feaa89318a2c0e769037080f8) · [CI results](https://github.com/msVPNco/rovunet-app/actions/runs/51080369358) · [Previous 0.1.8 Beta record](releases/0.1.8-beta.md)
