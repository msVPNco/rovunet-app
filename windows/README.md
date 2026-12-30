<div align="center">

# Rovunet · Windows

**0.2.7 · Windows x64**

[Download x64 / دریافت](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.7/Rovunet-Windows-0.2.7-x64-Setup.exe) · [Release / توضیحات](https://github.com/msVPNco/rovunet-app/releases/tag/windows-v0.2.7) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.7/SHA256.txt)

Setup includes OpenVPN Community, the Interactive Service and DCO. · پیش‌نیاز OpenVPN، سرویس Interactive و DCO داخل نصاب است.

[فارسی](#فارسی) · [English](#english) · [简体中文](#简体中文) · [Русский](#русский)

</div>

## فارسی

رابط HTML/CSS با سه پوستهٔ روشن، تیره و AMOLED، قاب جمع‌وجور و منوی کناری در نمای گسترده. زبان‌ها از منوی سه‌نقطه انتخاب می‌شوند و شانزده زبان کامل دارند. نوشته‌های بلند فقط هنگام فعال‌بودن پنجره حرکت می‌کنند. دکمه‌ها وضعیت فشرده‌شدن، انجام کار و توقف را نشان می‌دهند.

تست سریع برای مسیرهای عادی است: TCP یا دست‌دهی واقعی HY2، TUIC و WireGuard/AmneziaWG؛ تست دقیق از HTTPS استفاده می‌کند. تونل‌های DNS در جست‌وجوی ریزالور بررسی می‌شوند و به تست سریع یا جایگزینی خودکار اضافه نمی‌شوند. تعداد مسیرهای داخل و خارج آزمون روشن است؛ انتخاب دستی مستقل از نتیجهٔ تست است.

اشتراک دلخواه با یک دکمهٔ چسباندن، منابع مهسا و انونیموس، ویرایش پروفایل‌ها، وضعیت حساب، پراکسی محلی HTTP/SOCKS5 و پراکسی اختیاری ویندوز در دسترس‌اند. گزینهٔ Local فقط نشانی IPv4 شبکه را انتخاب می‌کند؛ نبود IPv4 ورودی قبلی را پاک نمی‌کند. نشانی منابع آماده پنهان می‌ماند. گواهی Slipstream از سرور اشتراک و پس از بررسی هویت و هش دریافت می‌شود؛ سرور باید مسیر گواهی معتبر را ارائه کند. خطا، داده و گواهی قبلی را پاک نمی‌کند.

Rovunet Free قدیمی در ۰٫۲٫۷ کنار گذاشته شد. مهسا و انونیموس در منابع عمومی هستند. افزودن اشتراک شخصی از منوی افزودن انجام می‌شود. تازه‌سازی موفق، فهرست همان اشتراک را جایگزین می‌کند. خطای دریافت، آخرین فهرست سالم را حفظ می‌کند.

WARP در حالت TUN روی VM ویندوز با HTTPS و DNS در هر دو حالت UDP روشن و خاموش پاس شد. حالت UDP روشن ترافیک UDP غیرِ DNS را هم عبور داد. نصب روی نسخهٔ قبلی و قطع اتصال آزموده شدند. Psiphon مستقل در حالت TUN آزمون عبور ترافیک را نگذراند. نصاب امضای Authenticode ندارد.

[راهنما](docs/USER-GUIDE-FA.txt) · [وضعیت و محدودیت‌ها](docs/STATUS.md) · [آزمون‌ها](docs/TESTING.md) · [تاریخچهٔ تغییرات LIVE35](docs/LIVE35.md) · [ساخت](docs/BUILDING.md)

## English

A compact HTML/CSS interface with light, dark and AMOLED themes and a wide-window sidebar. Languages are chosen from the three-dot menu, with sixteen complete translations. Overflow text moves only while the app is active. Buttons show pressed, busy and Stop states.

Quick tests use TCP or authenticated HY2, TUIC and WireGuard/AmneziaWG protocol probes. Accurate tests use HTTPS. DNS tunnels are checked separately in Resolver Scanner and excluded from quick tests and automatic replacement; eligible/excluded counts are explicit. Manual connection remains independent of test results.

Includes one subscription Paste action, managed Mahsa/Anonymous sources, profile editors, account status, local HTTP/SOCKS5 and optional Windows system proxy. Local resolver discovery selects IPv4 only and preserves the previous input when none is found; manual IPv6 remains supported. Managed source addresses stay hidden. Automatic Slipstream certificates require a valid same-source companion, bound identity and DER hash; failures preserve previous data and pins.

The old Rovunet Free catalog is retired in 0.2.7. The Public sources page offers Mahsa and Anonymous. Add opens personal subscription import. A valid refresh replaces the saved paths for that subscription. A failed refresh keeps the last valid list.

WARP TUN passed HTTPS and DNS on a Windows VM with UDP off and on. The UDP run also passed non-DNS traffic. In-place installation and disconnect cleanup were verified. Standalone Psiphon did not pass the TUN traffic checks. The installer has no Authenticode signature.

[Status](docs/STATUS.md) · [Testing](docs/TESTING.md) · [Historical LIVE35 scope](docs/LIVE35.md) · [Build](docs/BUILDING.md) · [Historical README](docs/README-HISTORY-BEFORE-0.1.4.md)

## 简体中文

紧凑的 HTML/CSS 界面，支持浅色、深色和 AMOLED 主题及宽窗口侧栏。语言在三点菜单中选择，共十六种完整翻译。长文本仅在窗口处于活动状态时滚动，按钮显示按下、执行和停止状态。

快速测试使用 TCP 或 HY2、TUIC、WireGuard/AmneziaWG 的真实协议验证；精确测试使用 HTTPS。DNS 隧道在解析器扫描中单独测试，不参与快速测试或自动切换，并显示纳入和排除的数量。手动连接不依赖测试结果。

支持单一订阅粘贴按钮、Mahsa/Anonymous、配置编辑、账户状态、本地 HTTP/SOCKS5 和可选的 Windows 系统代理。Local 仅选择 IPv4；未找到时保留原输入，手动 IPv6 仍受支持。自动获取 Slipstream 证书需要服务器提供同源证书文件，并通过身份与哈希验证；失败时保留原有数据和证书。

0.2.7 已停用旧版 Rovunet Free 目录。公共来源提供 Mahsa 和 Anonymous，个人订阅可从添加菜单导入。刷新成功后会替换该订阅的旧节点列表，失败时保留最后一次有效结果。

Windows 虚拟机中，WARP TUN 在开启和关闭 UDP 时均通过 HTTPS 和 DNS 测试。开启 UDP 时也通过了非 DNS UDP 测试。已验证覆盖安装和断开后的清理。独立 Psiphon 未通过 TUN 流量测试。安装包未使用 Authenticode 签名。

## Русский

Компактный интерфейс HTML/CSS со светлой, тёмной и AMOLED темами и боковым меню в широком окне. Язык выбирается в меню с тремя точками; полностью переведены шестнадцать языков. Длинный текст движется только в активном окне. Кнопки показывают нажатие, выполнение и остановку.

Быстрая проверка использует TCP или подтверждённый обмен HY2, TUIC и WireGuard/AmneziaWG; точная — HTTPS. DNS-туннели проверяются отдельно в сканере резолверов и исключены из быстрой проверки и автоматической замены. Количество включённых и исключённых маршрутов указано явно. Ручное подключение не зависит от проверки.

Доступны одна кнопка вставки подписки, Mahsa/Anonymous, редакторы профилей, состояние счёта, локальные HTTP/SOCKS5 и необязательный системный прокси Windows. Local выбирает только IPv4; если адрес не найден, прежний ввод сохраняется. Ручной IPv6 поддерживается. Для автоматического сертификата Slipstream сервер должен предоставить файл с того же источника; проверяются привязка личности и хеш DER. Ошибка не удаляет прежние данные и сертификаты.

В 0.2.7 старый каталог Rovunet Free выведен из эксплуатации. Mahsa и Anonymous доступны в общедоступных источниках, личные подписки добавляются через меню добавления. Успешное обновление заменяет список путей подписки. При ошибке сохраняется последний рабочий список.

На виртуальной машине Windows режим WARP TUN прошёл проверки HTTPS и DNS с включённым и выключенным UDP. При включённом UDP также прошла проверка трафика, отличного от DNS. Проверены установка поверх предыдущей версии и очистка после отключения. Отдельный режим Psiphon не прошёл проверку трафика через TUN. Установщик не подписан Authenticode.

## Source and licences

The release includes the exact Windows source archive, provenance and checksums.
Pinned native engines and their corresponding source offers retain their own
licences. See [notices](NOTICE.md) and the source offer shipped with
the installer. Previous release tags and assets are preserved.
