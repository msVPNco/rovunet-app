<div dir="rtl">


<p align="center"><img src="assets/rovunet-logo.png" alt="Rovunet" width="140"></p>

<h1 align="center">رووُنت (Rovunet)</h1>

<p align="center"><b>چند مسیر به سرور خودتان، روی هر دستگاه</b><br>تونل‌های DNS، SSH، پروکسی‌های HTTPS و پروفایل‌های Xray در مجموعه‌های نام‌دار، با اتصال مستقیم و تست واقعی HTTPS.</p>

<p align="center" dir="ltr">
  <a href="https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk"><img alt="Android release" src="https://img.shields.io/badge/Android-alpha23.9%20Full%20%C2%B7%20code71-0E7C86"></a>
  <img alt="Platforms" src="https://img.shields.io/badge/platforms-Android%20%C2%B7%20Windows%20%C2%B7%20Linux%20%C2%B7%20macOS-14304D">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/badge/license-AGPL--3.0-6D4AFF"></a>
  <a href="https://t.me/RovunetVPN"><img alt="Telegram" src="https://img.shields.io/badge/Telegram-RovunetVPN-2F6FEB?logo=telegram&logoColor=white"></a>
</p>

<p align="center" dir="ltr"><a href="README.md">English</a> · <b>فارسی</b> · <a href="README.ru.md">Русский</a> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center">📥 <a href="#apps">دانلود</a> · 📘 <a href="docs/guides/Rovunet-App-Guide-FA.pdf">راهنمای جامع (PDF)</a> · <a href="docs/USER_GUIDE.md">راهنمای کاربر</a> · <a href="https://github.com/msVPNco/rovunet-panel">پنل سرور</a></p>

---

**رووُنت مجموعه‌ای از کلاینت‌های VPN برای دسترسی به سرور شخصی از چند مسیر متفاوت است.** تونل‌های DNS، روش‌های اتصال SSH، پراکسی‌های HTTPS و کانفیگ‌های مبتنی بر Xray را در یک رابط جمع می‌کند. مسیرهای مرتبط در مجموعه‌های نام‌دار کنار هم می‌مانند؛ مسیر دلخواه را مستقیم وصل کنید یا جداگانه HTTPS را از داخل تونل اندازه بگیرید. همهٔ کلاینت‌ها در همین یک مخزن‌اند و سمت سرور آن [پنل رووُنت](https://github.com/msVPNco/rovunet-panel) است.

<a id="apps"></a>


## برنامه‌ها

| پلتفرم | وضعیت | دانلود و جزئیات |
| --- | --- | --- |
| **اندروید** | **0.3.0 Alpha 23.9 · code 71 · پری‌ریلیز** | [APK کامل یونیورسال](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk) · [پری‌ریلیز](https://github.com/msVPNco/rovunet-app/releases/tag/v0.3.0-alpha23.9-code71) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/SHA256SUMS.txt) · [راهنمای اندروید](docs/android/README.fa.md) |
| **ویندوز** | **0.2.5 Preview 20 · x64 · پری‌ریلیز** | [نصاب x64](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe) · [پری‌ریلیز](https://github.com/msVPNco/rovunet-app/releases/tag/windows-v0.2.5-preview.20) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/SHA256.txt) · [راهنمای ویندوز](windows/README.md) |
| **لینوکس** | برنامه‌ریزی‌شده | هنوز انتشاری ندارد |
| **مک** | **0.2.1 Beta 34 · TUN fix · macOS 15+ · پری‌ریلیز** | [Apple Silicon](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [Intel](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [پری‌ریلیز](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) · [راهنمای مک](docs/macos/README.fa.md) |

**نصب سرویس TUN مک:** بستهٔ TUN-Verified متناسب با پردازنده را نصب کنید؛ سپس از تنظیمات روونت، **نصب سرویس TUN** را بزنید و درخواست مدیر مک را تأیید کنید. TUN را روشن و دوباره وصل شوید. CI هر دو معماری موفق است؛ آزمون روی مک اینتل واقعی هنوز انجام نشده.

هر پلتفرم برچسب، فایل، هش و امضای جداگانهٔ خودش را دارد. «آخرین انتشار» گیت‌هاب برای کل مخزن است و فید مخصوص هر پلتفرم نیست؛ پس همیشه از انتشاری دانلود کنید که نام پلتفرم شما را دارد. قاعدهٔ برچسب‌ها و به‌روزرسانی: [پلتفرم‌ها و کانال‌های انتشار](docs/PLATFORMS.md). تا وقتی یک انتشار صریحاً نگفته باشد، هیچ چیز در این جدول ادعای پشتیبانی پروتکل یا آزمون نصب روی دسکتاپ نیست.

## رووُنت چه می‌کند

شرح قابلیت‌ها عمدتاً مربوط به اندروید است؛ برای امکانات و محدودیت‌های دسکتاپ به راهنما و توضیحات انتشار همان پلتفرم مراجعه کنید.

- **مجموعه‌ها**: مسیرهای مرتبط را بر اساس سرور و حساب گروه می‌کنند؛ انتخاب صریح و نتیجهٔ تست‌های کامل‌شده حفظ می‌شود.
- **اتصال مستقیم**: لمس اول مسیر را انتخاب می‌کند و لمس دوم وصل می‌کند. پینگ یا اسکن اجباری پیش از اتصال نداریم.
- **تست واقعی HTTPS**: درخواست واقعی HTTPS با پاسخ ۲۰۴ از داخل تونل، همراه با بررسی گواهی، نسبت موفقیت و پراکندگی تأخیر. شکست یک اندازه‌گیری قبلی مانع اتصال دستی نیست.
- **پروتکل‌های متعدد**: SSH، تونل‌های DNS (DNSTT، NoizDNS، VayDNS، Slipstream و Soar)، NaiveProxy، SOCKS5، DoH، VLESS WebSocket، REALITY، XHTTP، Hysteria2، WireGuard و Tor.
- **اشتراک و اشتراک‌گذاری**: اشتراک HTTPS، لینک‌های `rovunet://`، QR، فایل و پشتیبان رمزدار.
- **چهار زبان**: فارسی، انگلیسی، روسی و چینی ساده.

فهرست کامل، محدودیت‌ها و هشدارها در [صفحهٔ اندروید](docs/android/README.fa.md) است. برای سرور شخصی، اعتبارنامهٔ معتبر لازم است. روونت رایگان V2 در نسخه‌های پشتیبانی‌شده در دسترس است و به وضعیت کاتالوگ بستگی دارد؛ هیچ پروتکلی تضمین عبور از هر شبکه را ندارد.

## شروع سریع در اندروید

1. **دانلود**: APK کامل را از [صفحهٔ انتشار](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk) بگیرید و نصب کنید. ارتقا از کد ۷۰ روی شبیه‌ساز تأیید شده است؛ برنامه و داده‌های فعلی را حذف نکنید.
2. **باز کردن**: زبان و تم را انتخاب کنید و مجوز VPN اندروید را بدهید.
3. **ورود کانفیگ**: اشتراک‌ها ← لینک اشتراک HTTPS را بچسبانید ← **ایمپورت**؛ یا **+ ← ورود** برای لینک، QR یا فایل.
4. **اتصال**: مجموعه را باز کنید، مسیر را یک بار لمس کنید تا انتخاب شود و دوباره لمس کنید تا وصل شود.

## راهنماها

| | |
|---|---|
| 📘 راهنمای جامع (PDF) | [English](docs/guides/Rovunet-App-Guide-EN.pdf) · [فارسی](docs/guides/Rovunet-App-Guide-FA.pdf) · [Русский](docs/guides/Rovunet-App-Guide-RU.pdf) · [简体中文](docs/guides/Rovunet-App-Guide-ZH.pdf) |
| [راهنمای کاربر](docs/USER_GUIDE.md) | نصب، ورود کانفیگ، اتصال، تست، Soar، اطلاعات ورود و عیب‌یابی |
| [صفحهٔ اندروید](docs/android/README.fa.md) | وضعیت انتشار، قابلیت‌ها، پروتکل‌ها و محدودیت‌ها |
| [پلتفرم‌ها](docs/PLATFORMS.md) · [وضعیت فعلی](docs/STATUS.md) · [ارتقا](docs/UPGRADE.md) | کانال‌های انتشار، وضعیت انتشار، امضا و مهاجرت |

قالب و ویرایش آلفا۱۵.۴ راهنماهای PDF حفظ شده است؛ رفتار تازهٔ وضعیت حساب، منو و بیکاری را در راهنمای کاربر فعلی و [یادداشت آلفا۲۰](docs/releases/alpha20.md) بخوانید.

## سورس و پشتیبانی

[ساخت](docs/BUILDING.md) · [انتشار](docs/RELEASING.md) · [امنیت](SECURITY.md).

برای گزارش مشکل، نسخهٔ برنامه و سیستم‌عامل، پروتکل، مراحل تکرار و گزارش امن محلی را بفرستید. لینک کانفیگ، رمز، کلید خصوصی و شناسهٔ دستگاه را عمومی نکنید. ارتباط: [گروه تلگرام Rovunet](https://t.me/RovunetVPN).

## حمایت اختیاری از توسعه

اگر مایل به کمک به پیشرفت رووُنت هستید، حمایت مالی کاملاً اختیاری است و استفاده از برنامه به آن وابسته نیست. **USDT فقط روی شبکهٔ Tron/TRC20:**

`TG3Mhou3pdq9KaFgJSHjDiDx2ahhJuHvbJ`

## مجوز و انتساب

- مجوز پروژه: **AGPL-3.0**؛ [مجوز](LICENSE) و [انتساب‌ها](NOTICE.md).
- مجوز هستهٔ Xray: **MPL-2.0**؛ نسخهٔ سورس و اعلان‌ها حفظ شده‌اند.
- پایهٔ اپ: [SlipNet نسخهٔ ۲٫۵٫۶ Full](https://github.com/anonvector/SlipNet)، ساختهٔ Anonvector. رووُنت پروژه‌ای مستقل و بدون وابستگی رسمی به SlipNet است.

</div>

