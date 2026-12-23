# Shared Rovunet application repository

Canonical repository: **[msVPNco/rovunet-app](https://github.com/msVPNco/rovunet-app)**.
The original repository was renamed; its numeric identity remains 1445854036.

| Platform | Current status | Release channel | Installable asset |
| --- | --- | --- | --- |
| Android | **0.3.0 Alpha 23.9 / code71**, signed universal APK; Free V2 enabled | [v0.3.0-alpha23.9-code71 (prerelease)](https://github.com/msVPNco/rovunet-app/releases/tag/v0.3.0-alpha23.9-code71) | [APK](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/SHA256SUMS.txt) |
| Windows | **0.2.5 Preview 20 x64**; [scope and limits](../windows/README.md) | [windows-v0.2.5-preview.20 (prerelease)](https://github.com/msVPNco/rovunet-app/releases/tag/windows-v0.2.5-preview.20) | [Installer](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/SHA256.txt) |
| Linux | Planned for this repository | `linux-v<version>` (proposed; not yet used) | Linux-specific package, when implemented |
| macOS | **0.2.1 Beta 34 TUN fix**, macOS 15+; both hosted CI architectures passed | [macos-beta34-tun-fix (prerelease)](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) | [arm64 PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [Intel PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) · [Guide](macos/README.md) |

This records repository organization, not a claim of desktop protocol support,
installation testing, code signing or a completed installer. Desktop work must
remain separate from the current Android application/build tree. Do not move
Android files merely to rename the repository. A platform-specific directory is
appropriate for new desktop code; coordinate its path with the existing work.

## Update and download rules

- GitHub Latest is shared by the whole repository; it is not a per-platform feed.
- Android checks published numeric Android releases with an unambiguous compatible
  APK. Windows/macOS releases, source archives, unsigned/test APKs and incompatible
  Full/Lite assets must not become an Android update. Preserve the preview setting.
- Keep source identity, version ordering, signing and checksums per platform.
  Use pinned platform download links in documentation; do not combine a fixed
  Android filename with `/releases/latest/download/`.
- Repository/asset URL checks remain narrow. Never accept another repository,
  disable checksum/signature verification or change the Android package/signer
  just to make a renamed download work.
- Existing alpha16/code32 embeds the former repository URL and needs one direct
  compatibility APK installation using the published alpha19 Full APK. Changing
  web links alone does not update an installed APK.
- Public alpha16 assets remain unchanged. Historical manifests, APK reconstruction
  records and archived PDF editions keep their original release identities.

<div dir="rtl">

## فارسی

همهٔ کلاینت‌ها در همین مخزن قرار می‌گیرند؛ مخزن مستقل ویندوز ساخته نمی‌شود.
نسخه‌های فعلی: اندروید آلفا 23.9 کد 71، ویندوز پریویو 20 و مک بتا 34 با اصلاح TUN. هر سه پری‌ریلیز هستند و برچسب، فایل و امضای مستقل دارند.
«آخرین انتشار» گیت‌هاب می‌تواند متعلق به هر پلتفرم باشد؛ آپدیتر و لینک دانلود هر
کلاینت باید نسخهٔ سازگار خودش را انتخاب کند. انتشار نسخهٔ تازه به تأیید مالک نیاز
دارد. قالب فعلی READMEها و سابقهٔ انتشارهای قبلی حفظ می‌شوند.

</div>

## Русский

Android, Windows и macOS находятся в одном репозитории. У каждой платформы
свои теги, файлы, хеши и подпись; общий Latest не является каналом Android.
Текущие предварительные выпуски: Android alpha23.9/code71, Windows Preview 20
и macOS Beta 34 TUN fix. Новая публикация требует одобрения владельца; оформление README и история
старых выпусков сохраняются.

## 简体中文

Android、Windows 与 macOS 共用此仓库，各平台使用独立标签、文件、校验和及签名。
全仓库 Latest 不是 Android 专用更新渠道。目前预发布为 Android alpha23.9/code71、Windows Preview 20 和 macOS Beta 34 TUN fix。新版本须经所有者批准发布，保留 README 版式与历史发布证据。

