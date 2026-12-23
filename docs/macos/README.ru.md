[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 34 · TUN fix

**Предварительный выпуск · сборка 0.1.7.34 · macOS 15 и новее**

| Mac | Установщик и контрольная сумма |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |

## Установка приложения и службы TUN

1. Перед обновлением отключитесь и закройте Rovunet. Загрузите PKG для вашего Mac и сверьте контрольную сумму.
2. Установите PKG и откройте Rovunet.
3. В **Настройках** выберите **Install TUN service** и подтвердите запрос администратора macOS. При обновлении с предыдущей сборки Beta 34 установите службу заново для совместимости с новым приложением.
4. Включите TUN и подключитесь.

### Открытие пакета без подписи Apple

В этой версии используется локальная подпись ad hoc; Apple Developer ID и нотариальное заверение отсутствуют. Поэтому macOS может показать «Apple could not verify…» или «Not Opened».

1. Скачайте PKG для своего процессора только из [официального выпуска Rovunet](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) и сверьте хеш с `SHA256SUMS.txt` этого выпуска.
2. Откройте PKG. При предупреждении о проверке Apple нажмите **Done (Готово)**.
3. Откройте **меню Apple → System Settings (Системные настройки) → Privacy & Security (Конфиденциальность и безопасность)** и прокрутите до **Security (Безопасность)**.
4. У сообщения о блокировке **именно этого файла Rovunet** нажмите **Open Anyway (Всё равно открыть)**.
5. Прочитайте предупреждение. Только если доверяете источнику файла, **самостоятельно нажмите Open и подтвердите действие через Touch ID или пароль Mac**.
6. Продолжите установку. При обновлении сохраните данные приложения и Keychain. Если после установки заблокировано само приложение Rovunet, повторите эти действия для него.

Если Open Anyway отсутствует, ещё раз попробуйте открыть тот же файл и вернитесь в настройки; на управляемом Mac действие может запрещаться администратором. Не отключайте Gatekeeper глобально, не удаляйте quarantine через Terminal и не включайте «Anywhere». Инструкция относится к непроверенному разработчику; при явном сообщении об опасном или повреждённом файле остановитесь и проверьте файл/хеш.

[Официальная инструкция Apple](https://support.apple.com/en-us/102445)

CI для обеих архитектур проверил установку пакета, передачу HTTPS через TUN и восстановление маршрута. Пакет Apple Silicon также проверен на физическом Mac.

[Примечания к выпуску](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [Коммит исходников](https://github.com/msVPNco/rovunet-app/commit/960bbbf79849925feaa89318a2c0e769037080f8) · [Результаты CI](https://github.com/msVPNco/rovunet-app/actions/runs/51080369358) · [Архив 0.1.8 Beta](releases/0.1.8-beta.md)
