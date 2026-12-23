<p align="center"><img src="assets/rovunet-logo.png" alt="Rovunet" width="140"></p>


<h1 align="center">Rovunet</h1>

<p align="center"><b>Несколько путей к вашему серверу — на любом устройстве</b><br>DNS-туннели, SSH, HTTPS-прокси и профили Xray в именованных группах, с прямым подключением и настоящими тестами HTTPS.</p>

<p align="center">
  <a href="https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk"><img alt="Android release" src="https://img.shields.io/badge/Android-alpha23.9%20Full%20%C2%B7%20code71-0E7C86"></a>
  <img alt="Platforms" src="https://img.shields.io/badge/platforms-Android%20%C2%B7%20Windows%20%C2%B7%20Linux%20%C2%B7%20macOS-14304D">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/badge/license-AGPL--3.0-6D4AFF"></a>
  <a href="https://t.me/RovunetVPN"><img alt="Telegram" src="https://img.shields.io/badge/Telegram-RovunetVPN-2F6FEB?logo=telegram&logoColor=white"></a>
</p>

<p align="center"><a href="README.md">English</a> · <a href="README.fa.md">فارسی</a> · <b>Русский</b> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center">📥 <a href="#apps">Скачать</a> · 📘 <a href="docs/guides/Rovunet-App-Guide-RU.pdf">Полное руководство (PDF)</a> · <a href="docs/USER_GUIDE.ru.md">Руководство</a> · <a href="https://github.com/msVPNco/rovunet-panel">Серверная панель</a></p>

---

**Rovunet — семейство VPN-клиентов для доступа к собственному серверу разными путями.** DNS-туннели, SSH, HTTPS-прокси и профили на базе Xray собраны в одном интерфейсе. Связанные пути остаются вместе в именованных группах: подключайте выбранный путь напрямую или отдельно измеряйте HTTPS через настоящий туннель. Все клиенты находятся в одном репозитории; серверная часть — [Rovunet Panel](https://github.com/msVPNco/rovunet-panel).

<a id="apps"></a>


## Приложения

| Платформа | Состояние | Загрузка и подробности |
| --- | --- | --- |
| **Android** | **0.3.0 Alpha 23.9 · code 71 · Предварительный выпуск** | [Универсальный APK](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk) · [Предварительный выпуск](https://github.com/msVPNco/rovunet-app/releases/tag/v0.3.0-alpha23.9-code71) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/SHA256SUMS.txt) · [Руководство Android](docs/android/README.ru.md) |
| **Windows** | **0.2.5 Preview 20 · x64 · Предварительный выпуск** | [Установщик x64](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe) · [Предварительный выпуск](https://github.com/msVPNco/rovunet-app/releases/tag/windows-v0.2.5-preview.20) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.20/SHA256.txt) · [Руководство Windows](windows/README.md) |
| **Linux** | Планируется | Выпусков пока нет |
| **macOS** | **0.2.1 Beta 34 · TUN fix · macOS 15+ · Предварительный выпуск** | [Apple Silicon](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [Intel](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [Предварительный выпуск](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) · [Руководство Mac](docs/macos/README.ru.md) |

**Настройка TUN на macOS.** Установите PKG TUN-Verified для своего процессора. В настройках Rovunet выберите **Install TUN service**, подтвердите запрос администратора, включите TUN и подключитесь заново. CI обеих архитектур пройден; физический Intel Mac не проверен.

У каждой платформы свои теги, файлы, контрольные суммы и подпись. «Latest» на GitHub относится ко всему репозиторию и не является каналом конкретной платформы, поэтому скачивайте из выпуска, в названии которого указана ваша платформа. Правила тегов и обновлений: [Платформы и каналы выпусков](docs/PLATFORMS.md). Пока выпуск прямо не сообщает об обратном, ничто в этой таблице не означает поддержку протоколов или проверенную установку на десктопе.

## Что делает Rovunet

Ниже описаны главным образом функции Android; возможности и ограничения настольных клиентов указаны в руководствах и примечаниях к выпускам.

- **Группы**: связанные пути объединяются по серверу и учётной записи; явный выбор и завершённые измерения запоминаются.
- **Прямое подключение**: первое нажатие выбирает путь, второе подключает. Обязательного пинга или сканирования перед подключением нет.
- **Настоящие тесты HTTPS**: реальный запрос HTTPS/204 через туннель с проверкой сертификата, долей успехов и разбросом задержки. Неудачное прежнее измерение не мешает ручному подключению.
- **Много протоколов**: SSH, DNS-туннели (DNSTT, NoizDNS, VayDNS, Slipstream, Soar), NaiveProxy, SOCKS5, DoH, VLESS WebSocket, REALITY, XHTTP, Hysteria2, WireGuard и Tor.
- **Подписки и обмен**: HTTPS-подписки, ссылки `rovunet://`, QR-коды, файлы и резервные копии с паролем.
- **Четыре языка**: персидский, английский, русский и упрощённый китайский.

Полные списки, ограничения и оговорки — на [странице Android](docs/android/README.ru.md). Для собственного сервера нужны действующие учётные данные. Rovunet Free V2 доступен в поддерживаемых выпусках при наличии каталога; ни один протокол не гарантирует доступ через любую сеть.

## Быстрый старт на Android

1. **Скачайте** Full APK со [страницы выпуска](https://github.com/msVPNco/rovunet-app/releases/download/v0.3.0-alpha23.9-code71/Rovunet-v0.3.0-alpha23.9-full-release-universal.apk) и установите. Обновление с кода 70 проверено на эмуляторе; сохраняйте приложение и данные.
2. **Откройте** Rovunet, выберите язык и тему и дайте разрешение Android VPN.
3. **Импорт**: Подписки → вставьте HTTPS-ссылку подписки → **Импорт**, либо **+ → Импорт** для ссылки, QR-кода или файла.
4. **Подключение**: раскройте группу, нажмите путь для выбора и нажмите ещё раз для подключения.

## Руководства

| | |
|---|---|
| 📘 Полное руководство (PDF) | [English](docs/guides/Rovunet-App-Guide-EN.pdf) · [فارسی](docs/guides/Rovunet-App-Guide-FA.pdf) · [Русский](docs/guides/Rovunet-App-Guide-RU.pdf) · [简体中文](docs/guides/Rovunet-App-Guide-ZH.pdf) |
| [Руководство пользователя](docs/USER_GUIDE.ru.md) | Установка, импорт, подключение, проверки, Soar, учётные данные и диагностика |
| [Страница Android](docs/android/README.ru.md) | Состояние выпуска, возможности, протоколы и ограничения |
| [Платформы](docs/PLATFORMS.md) · [Текущее состояние](docs/STATUS.md) · [Обновление](docs/UPGRADE.md) | Каналы выпусков, состояние выпуска, подпись и миграция |

PDF сохраняют оформление и редакцию alpha15.4; новые статус, меню и режим простоя описаны в текущем руководстве и [заметках alpha19](docs/releases/alpha20.md).

## Исходники и поддержка

[Сборка](docs/BUILDING.md) · [Выпуск](docs/RELEASING.md) · [Безопасность](SECURITY.md).

Для обращения укажите версии приложения и системы, протокол, шаги воспроизведения и локальный безопасный отчёт. Не публикуйте ссылки конфигураций, пароли, закрытые ключи и идентификаторы устройства. Сообщество: [t.me/RovunetVPN](https://t.me/RovunetVPN).

## Добровольная поддержка

Если хотите помочь развитию, пожертвование добровольно и не требуется для использования. **USDT, только Tron/TRC20:**

`TG3Mhou3pdq9KaFgJSHjDiDx2ahhJuHvbJ`

## Лицензия и авторство

AGPL-3.0: [LICENSE](LICENSE), [NOTICE](NOTICE.md). Xray-core — MPL-2.0; версии и уведомления сохранены.

На основе [SlipNet](https://github.com/anonvector/SlipNet) 2.5.6 Full автора Anonvector. Rovunet — независимый проект, не связанный официально со SlipNet.

