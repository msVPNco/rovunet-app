[English](README.md) · [فارسی](README.fa.md) · [Русский](README.ru.md) · [简体中文](README.zh-CN.md)

# Rovunet macOS 0.2.1 Beta 35

**预发行版 · 构建 0.1.7.38 · macOS 15 或更高版本**

| Mac | 安装包与校验和 |
| --- | --- |
| Apple Silicon | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.35/Rovunet-macOS-0.2.1-beta.35-AppleSilicon-arm64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.35/SHA256SUMS.txt) |
| Intel | [PKG](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.35/Rovunet-macOS-0.2.1-beta.35-Intel-x64.pkg) · [SHA-256](https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.35/SHA256SUMS.txt) |

## 安装应用和 TUN 服务

1. 在苹果菜单中打开 **关于本机**。M 系列芯片请选择 **Apple Silicon**，Intel 处理器请选择 **Intel**。请对照表格中的 SHA-256 文件校验安装包。
2. 断开连接并按 **Command-Q** 退出 Rovunet。安装 PKG 后，从“应用程序”打开 Rovunet。请保留配置文件和钥匙串条目。
3. 如需全局 VPN，请打开 **设置 → 安装 / 更新 TUN 服务**，按 macOS 提示完成管理员验证。升级到 Beta 35 后也请执行此步骤，以确保服务与应用版本匹配。
4. 启用 **系统级 VPN（TUN）** 并连接。如果只使用本地代理，可以保持 TUN 关闭。切换网络路由时，正在进行的通话或聊天可能会短暂中断。

## OpenVPN TCP 与状态栏

如果账户支持该协议，请更新私人订阅并选择 **OpenVPN TCP**。应用已内置客户端。启用 Kill Switch 后，应用会先验证服务器，再在保护生效后重新连接同一服务器。这一步可能需要几秒钟。请使用 HTTPS 测试确认实际传输。

添加和连接按钮现在位于底部状态栏中。点击盾牌图标可查看连接详情。还可按国家或地区筛选线路，并在有用量报告时查看 Rovunet Free 的共享流量。

### 打开未使用 Apple 签名的安装包

此预览版使用本地 ad hoc 签名，没有 Apple Developer ID 签名或公证，因此 macOS 可能显示“Apple could not verify…”或“Not Opened”。

1. 仅从 [Rovunet 官方发布页](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.2.1-beta.35)下载符合处理器的 PKG，并与该版本的 `SHA256SUMS.txt` 核对哈希。
2. 打开 PKG；出现 Apple 无法验证的提示时，点按 **Done（完成）**。
3. 打开 **Apple 菜单 → System Settings（系统设置）→ Privacy & Security（隐私与安全性）**，向下滚动至 **Security（安全性）**。
4. 找到针对**这个 Rovunet 文件**的阻止提示，点按 **Open Anyway（仍要打开）**。
5. 阅读后续警告。只有信任文件来源时，才**亲自点按 Open（打开），并自行完成 Touch ID 或 Mac 密码确认**。
6. 继续安装；升级时保留应用数据及 Keychain 项目。如果安装后的 Rovunet 应用也被阻止，可针对该应用重复这些步骤。

如果没有 Open Anyway，请再次尝试打开同一文件，然后返回隐私与安全性；受管理的 Mac 可能受到管理员策略限制。不要全局关闭 Gatekeeper、通过终端移除 quarantine 或启用“Anywhere”。此说明适用于开发者未验证的提示；若 macOS 明确提示文件会损害电脑或已损坏，请停止安装并检查文件及哈希。

[Apple 官方说明](https://support.apple.com/en-us/102445)

Apple Silicon 和 Intel 安装包均在 GitHub Actions 中通过了安装、经 TUN 传输 128 KiB HTTPS 数据和恢复路由测试。用户还在 Apple Silicon 实机上使用同一提交的本地构建验证了 OpenVPN TCP 与 TUN。Intel 实机尚未验证。

[发行说明](https://github.com/msVPNco/rovunet-app/releases/tag/macos-v0.2.1-beta.35) · [源码提交](https://github.com/msVPNco/rovunet-app/commit/dd1bc5ebf3eb763957985c11bcf3ff968c050ab8) · [CI 结果](https://github.com/msVPNco/rovunet-app/actions/runs/52594203047) · [0.1.8 Beta 历史记录](releases/0.1.8-beta.md)
