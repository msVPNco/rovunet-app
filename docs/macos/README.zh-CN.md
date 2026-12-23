[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 34 · TUN fix

**预发行版 · 构建 0.1.7.34 · macOS 15 或更高版本**

| Mac | 安装包与校验和 |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-beta34-tun-fix/SHA256SUMS.txt) |

## 安装应用和 TUN 服务

1. 升级前断开连接并退出 Rovunet。下载与 Mac 架构匹配的 PKG 并核对校验和。
2. 安装 PKG 并打开 Rovunet。
3. 在**设置**中选择 **Install TUN service** 并批准 macOS 管理员提示。从较早的 Beta 34 构建升级时，请重新安装服务，使其与新应用匹配。
4. 启用 TUN 并连接。

### 打开未使用 Apple 签名的安装包

此预览版使用本地 ad hoc 签名，没有 Apple Developer ID 签名或公证，因此 macOS 可能显示“Apple could not verify…”或“Not Opened”。

1. 仅从 [Rovunet 官方发布页](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix)下载符合处理器的 PKG，并与该版本的 `SHA256SUMS.txt` 核对哈希。
2. 打开 PKG；出现 Apple 无法验证的提示时，点按 **Done（完成）**。
3. 打开 **Apple 菜单 → System Settings（系统设置）→ Privacy & Security（隐私与安全性）**，向下滚动至 **Security（安全性）**。
4. 找到针对**这个 Rovunet 文件**的阻止提示，点按 **Open Anyway（仍要打开）**。
5. 阅读后续警告。只有信任文件来源时，才**亲自点按 Open（打开），并自行完成 Touch ID 或 Mac 密码确认**。
6. 继续安装；升级时保留应用数据及 Keychain 项目。如果安装后的 Rovunet 应用也被阻止，可针对该应用重复这些步骤。

如果没有 Open Anyway，请再次尝试打开同一文件，然后返回隐私与安全性；受管理的 Mac 可能受到管理员策略限制。不要全局关闭 Gatekeeper、通过终端移除 quarantine 或启用“Anywhere”。此说明适用于开发者未验证的提示；若 macOS 明确提示文件会损害电脑或已损坏，请停止安装并检查文件及哈希。

[Apple 官方说明](https://support.apple.com/en-us/102445)

两种架构的 CI 都验证了安装、通过 TUN 传输 HTTPS 以及断开后恢复路由。Apple Silicon 安装包也在实体 Mac 上通过了测试。

[发行说明](https://github.com/msVPNco/rovunet-app/releases/tag/macos-beta34-tun-fix) · [源码提交](https://github.com/msVPNco/rovunet-app/commit/960bbbf79849925feaa89318a2c0e769037080f8) · [CI 结果](https://github.com/msVPNco/rovunet-app/actions/runs/51080369358) · [0.1.8 Beta 历史记录](releases/0.1.8-beta.md)
