<div align="center">

# Rovunet · Windows

**0.2.5 Preview 20 · Windows x64 · Prerelease**

[Download x64 / دریافت](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe) · [Release / توضیحات](https://github.com/msVPNco/rovunet-app/releases/tag/windows-v0.2.5-preview.20) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/SHA256.txt) · [CI](https://github.com/msVPNco/rovunet-app/actions/runs/50679606112)

[فارسی](#فارسی) · [English](#english) · [简体中文](#简体中文) · [Русский](#русский)

</div>

## فارسی

رابط HTML/CSS با سه پوستهٔ روشن، تیره و AMOLED، قاب جمع‌وجور و منوی کناری در نمای گسترده. زبان‌ها از منوی سه‌نقطه انتخاب می‌شوند و شانزده زبان کامل دارند. نوشته‌های بلند فقط هنگام فعال‌بودن پنجره حرکت می‌کنند. دکمه‌ها وضعیت فشرده‌شدن، انجام کار و توقف را نشان می‌دهند.

تست سریع برای مسیرهای عادی است: TCP یا دست‌دهی واقعی HY2، TUIC و WireGuard/AmneziaWG؛ تست دقیق از HTTPS استفاده می‌کند. تونل‌های DNS در جست‌وجوی ریزالور بررسی می‌شوند و به تست سریع یا جایگزینی خودکار اضافه نمی‌شوند. تعداد مسیرهای داخل و خارج آزمون روشن است؛ انتخاب دستی مستقل از نتیجهٔ تست است.

اشتراک دلخواه با یک دکمهٔ چسباندن، منابع مهسا و انونیموس، ویرایش پروفایل‌ها، وضعیت حساب، پراکسی محلی HTTP/SOCKS5 و پراکسی اختیاری ویندوز در دسترس‌اند. گزینهٔ Local فقط نشانی IPv4 شبکه را انتخاب می‌کند؛ نبود IPv4 ورودی قبلی را پاک نمی‌کند. نشانی منابع آماده پنهان می‌ماند. گواهی Slipstream از سرور اشتراک و پس از بررسی هویت و هش دریافت می‌شود؛ سرور باید مسیر گواهی معتبر را ارائه کند. خطا، داده و گواهی قبلی را پاک نمی‌کند.

روونت رایگان در پریویو ۲۰ با ۱۲ ورودی احراز اصالت‌شده و یک آزمون زندهٔ HTTPS بررسی شده است. ناشر جداگانهٔ کاتالوگ به تنظیمات امضای مالک نیاز دارد؛ دسترسی آتی تابع وضعیت کاتالوگ است.

پریویو ۲۰ در CI روی Windows Server 2025 آزمون TUN واقعی، UDP مربوط به DNS و غیر DNS در WARP و ارتقا از پریویو ۱۱ را گذرانده است. حالت‌های Psiphon، UDP خام را رد می‌کنند. آزمون Windows 10/11 واقعی و kill switch در این اجرا تأیید نشده؛ نصاب امضای Authenticode ندارد.

[راهنما](docs/USER-GUIDE-FA.txt) · [وضعیت و محدودیت‌ها](docs/STATUS.md) · [آزمون‌ها](docs/TESTING.md) · [تاریخچهٔ تغییرات LIVE35](docs/LIVE35.md) · [ساخت](docs/BUILDING.md)

## English

A compact HTML/CSS interface with light, dark and AMOLED themes and a wide-window sidebar. Languages are chosen from the three-dot menu, with sixteen complete translations. Overflow text moves only while the app is active. Buttons show pressed, busy and Stop states.

Quick tests use TCP or authenticated HY2, TUIC and WireGuard/AmneziaWG protocol probes. Accurate tests use HTTPS. DNS tunnels are checked separately in Resolver Scanner and excluded from quick tests and automatic replacement; eligible/excluded counts are explicit. Manual connection remains independent of test results.

Includes one subscription Paste action, managed Mahsa/Anonymous sources, profile editors, account status, local HTTP/SOCKS5 and optional Windows system proxy. Local resolver discovery selects IPv4 only and preserves the previous input when none is found; manual IPv6 remains supported. Managed source addresses stay hidden. Automatic Slipstream certificates require a valid same-source companion, bound identity and DER hash; failures preserve previous data and pins.

The official Rovunet Free catalog was verified in Preview 20 with 12 authenticated entries and one live HTTPS check. The separate catalog publisher needs owner-managed signing configuration; continued availability depends on the catalog.

Preview 20 passed real TUN, WARP DNS and non-DNS UDP and upgrade from Preview 11 on Windows Server 2025 CI. Psiphon modes reject raw UDP; physical Windows 10/11 and kill switch are not qualified. The installer is unsigned (no Authenticode).

[Status](docs/STATUS.md) · [Testing](docs/TESTING.md) · [Historical LIVE35 scope](docs/LIVE35.md) · [Build](docs/BUILDING.md) · [Historical README](docs/README-HISTORY-BEFORE-0.1.4.md)

## 简体中文

紧凑的 HTML/CSS 界面，支持浅色、深色和 AMOLED 主题及宽窗口侧栏。语言在三点菜单中选择，共十六种完整翻译。长文本仅在窗口处于活动状态时滚动，按钮显示按下、执行和停止状态。

快速测试使用 TCP 或 HY2、TUIC、WireGuard/AmneziaWG 的真实协议验证；精确测试使用 HTTPS。DNS 隧道在解析器扫描中单独测试，不参与快速测试或自动切换，并显示纳入和排除的数量。手动连接不依赖测试结果。

支持单一订阅粘贴按钮、Mahsa/Anonymous、配置编辑、账户状态、本地 HTTP/SOCKS5 和可选的 Windows 系统代理。Local 仅选择 IPv4；未找到时保留原输入，手动 IPv6 仍受支持。自动获取 Slipstream 证书需要服务器提供同源证书文件，并通过身份与哈希验证；失败时保留原有数据和证书。

Preview 20 已验证官方 Rovunet Free 目录中的 12 个认证条目和一次实时 HTTPS 检查。独立目录发布器需要所有者管理的签名配置；后续可用性取决于目录。

Preview 20 在 Windows Server 2025 CI 通过实际 TUN、WARP DNS 和非 DNS UDP、从 Preview 11 升级测试。Psiphon 模式拒绝原始 UDP；本次未验证实体 Windows 10/11 或断网保护。安装包无 Authenticode 签名。

## Русский

Компактный интерфейс HTML/CSS со светлой, тёмной и AMOLED темами и боковым меню в широком окне. Язык выбирается в меню с тремя точками; полностью переведены шестнадцать языков. Длинный текст движется только в активном окне. Кнопки показывают нажатие, выполнение и остановку.

Быстрая проверка использует TCP или подтверждённый обмен HY2, TUIC и WireGuard/AmneziaWG; точная — HTTPS. DNS-туннели проверяются отдельно в сканере резолверов и исключены из быстрой проверки и автоматической замены. Количество включённых и исключённых маршрутов указано явно. Ручное подключение не зависит от проверки.

Доступны одна кнопка вставки подписки, Mahsa/Anonymous, редакторы профилей, состояние счёта, локальные HTTP/SOCKS5 и необязательный системный прокси Windows. Local выбирает только IPv4; если адрес не найден, прежний ввод сохраняется. Ручной IPv6 поддерживается. Для автоматического сертификата Slipstream сервер должен предоставить файл с того же источника; проверяются привязка личности и хеш DER. Ошибка не удаляет прежние данные и сертификаты.

В Preview 20 проверены официальный каталог Rovunet Free, 12 аутентифицированных записей и один реальный HTTPS-запрос. Отдельному издателю каталога нужна настройка подписи владельцем; доступность зависит от каталога.

В Preview 20 проверены реальный TUN, DNS и другой UDP через WARP, обновление с Preview 11 в CI на Windows Server 2025. Режимы Psiphon отклоняют обычный UDP; физические Windows 10/11 и kill switch в этом запуске не проверены. Установщик не подписан Authenticode.

## Source and licences

The release includes the exact Windows source archive, provenance and checksums.
Pinned native engines and their corresponding source offers retain their own
licences. See [notices](NOTICE.md) and the source offer shipped with
the installer. Previous release tags and assets are preserved.
