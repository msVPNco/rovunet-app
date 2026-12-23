[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 34 · TUN fix

**پیش‌انتشار · بیلد 0.1.7.34 · macOS 15 به بالا**

| Mac | نصب‌کننده و هش |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |

## نصب برنامه و سرویس TUN

1. قبل از ارتقا، اتصال را قطع کن و از روونت خارج شو. بستهٔ مناسب مک خودت را دانلود کن و هش آن را با فایل هش انتشار تطبیق بده.
2. بستهٔ PKG را نصب کن و روونت را باز کن.
3. در **تنظیمات** گزینهٔ **نصب سرویس TUN** را بزن و درخواست مدیر مک را تأیید کن. اگر از بیلد قبلی بتا ۳۴ ارتقا می‌دهی، سرویس را دوباره نصب کن تا با برنامهٔ جدید منطبق شود.
4. TUN را روشن کن و وصل شو.

### بازکردن بسته بدون امضای اپل

این نسخه امضای محلی ad hoc دارد و فاقد Developer ID و notarization اپل است. در نتیجه ممکن است macOS پیام «Apple could not verify…» یا «Not Opened» نشان دهد.

1. بستهٔ متناسب با پردازنده را فقط از [ریلیز رسمی Rovunet](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) بگیرید و هش آن را با `SHA256SUMS.txt` همان ریلیز تطبیق دهید.
2. PKG را باز کنید؛ اگر هشدار تأییدنشدن اپل ظاهر شد، **Done** را بزنید.
3. وارد **Apple menu → System Settings → Privacy & Security** شوید و پایین صفحه، بخش **Security** را پیدا کنید.
4. کنار پیام مسدودشدن **همین فایل Rovunet**، **Open Anyway** را بزنید.
5. هشدار بعدی را بخوانید؛ فقط اگر به منبع فایل اعتماد دارید، **خودتان Open و تأیید Touch ID یا رمز مک را انجام دهید**.
6. نصب‌کننده را ادامه دهید. هنگام ارتقا، داده‌ها و Keychain را حذف نکنید. اگر پس از نصب خود برنامهٔ Rovunet هم مسدود شد، همین مراحل را برای آن تکرار کنید.

اگر Open Anyway دیده نمی‌شود، دوباره تلاش کنید همان فایل را باز کنید و سپس به این صفحه برگردید؛ در مک تحت مدیریت سازمان، سیاست مدیر سیستم می‌تواند مانع شود. Gatekeeper را سراسری خاموش نکنید؛ فرمان حذف quarantine یا فعال‌کردن «Anywhere» لازم نیست. این راهنما مخصوص هشدار تأییدنشدن توسعه‌دهنده است؛ برای پیام صریح آسیب‌رسان‌بودن یا خراب‌بودن فایل، نصب را ادامه ندهید و فایل/هش را بررسی کنید.

[راهنمای رسمی اپل](https://support.apple.com/en-us/102445)

آزمون CI هر دو معماری، نصب بسته، عبور HTTPS از TUN و بازیابی مسیر شبکه را تأیید کرد. بستهٔ Apple Silicon روی یک مک واقعی هم آزموده شد.

[یادداشت انتشار](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [کامیت سورس](https://github.com/msVPNco/rovunet-app/commit/960bbbf79849925feaa89318a2c0e769037080f8) · [نتایج CI](https://github.com/msVPNco/rovunet-app/actions/runs/51080369358) · [سوابق بتا ۰.۱.۸](releases/0.1.8-beta.md)
