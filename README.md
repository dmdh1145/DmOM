# DmOM · DmDh Onion Manager

Windows 10 x64 上的轻量级 Tor v3 Onion Service 管理器。按需启动，按需关闭，托盘常驻，不写系统服务、不开机自启、不监听公网管理端口。

- 目标身份：`dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd.onion`
- 身份目录：`I:\DmOM-Keys\dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd.onion`
- 技术栈：C# / .NET 10 (LTS) / WPF / MVVM / `System.Text.Json` / 结构化 JSONL 日志

## 界面

暗灰蓝（`#16161D`）为主的深色界面 + 蓝色强调色；自绘标题栏与窗口一体化，窗口按钮为矢量图标；支持深浅主题与 6 种强调色（设置 → 外观）。

## 功能

| 模块 | 能力 |
|---|---|
| 单实例 | 同一时间只运行一个进程，重复启动会唤出已有窗口 |
| 地址挖掘 | 内置 mkp224o：按前缀批量生成 v3 地址，实时进度、结果列表、校验与设为当前身份 |
| 托盘 | 左键/双击打开主窗口；右键：启动、停止、打开地址、复制地址、打开日志、退出；关窗最小化到托盘；退出时询问是否关闭服务 |
| Onion 身份 | 导入已有 v3 身份、独立密码学校验、公钥指纹、ACL 查看、备份；**从不生成新身份，从不覆盖已有密钥** |
| Tor | 检测/启动/停止 Tor Expert Bundle，ControlPort 仅 `127.0.0.1`，强制 Cookie 认证，读取 Bootstrap 进度，管理 HiddenServiceDir |
| 本地 Web | 以 Caddy 提供静态站点，仅 `127.0.0.1:18080`，`admin off`、`auto_https off`，HTTP 健康探测 |
| 网站 | 内置实验站点 / 任意外部静态目录，可随时切换 |
| 仪表盘 | 地址、Tor 与 Caddy 状态、网站目录、运行时长、Bootstrap、启动步骤明细、最近错误 |

## 目录结构

```
I:\DmOM\
  DmOM.slnx
  README.md                        使用/构建/限制总览
  THIRD-PARTY-LICENSES.md
  src\DmOM.Core\                   Crypto / Identity / Onion / Tor / Web / Orchestration / Security
  src\DmOM.Infrastructure\         Processes / TorControl / Caddy / IdentityStore / Config / Logging / ACL
  src\DmOM.App\                    WPF+MVVM：App、MainWindow、6 个 View、7 个 VM、Tray、Themes(Dark/Light)
  tests\DmOM.Tests\                42 个 xUnit 测试
  tools\DmOM.E2E\                  真实 tor.exe + caddy.exe 端到端工具
  runtime\                         tor\ （Expert Bundle）与 caddy\（Caddy 可执行文件）
  docs\                            构建/使用/配置/测试报告 + 截图
  dist\DmOM-win-x64\               可运行版本（含 DmOM.exe）
  dist\DmOM-win-x64.zip            便携包
```

## 快速开始

```powershell
# 1. 编译
dotnet build DmOM.slnx -c Release

# 2. 测试
dotnet test tests/DmOM.Tests -c Release

# 3. 运行（框架依赖）
dotnet run --project src/DmOM.App -c Release

# 4. 发布自包含版（无需预装 .NET）
dotnet publish src/DmOM.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=false -o dist\DmOM-win-x64
```

首次启动会自动检测：

- Tor：`I:\DmOM\runtime\tor\tor\tor.exe`
- Caddy：`I:\DmOM\runtime\caddy\caddy.exe`
- 身份：`I:\DmOM-Keys\*.onion`

未检测到时在「设置」里手动指定。

## 安装与启动

已创建开始菜单快捷方式（`%APPDATA%\Microsoft\Windows\Start Menu\Programs\DmOM.lnk`）并固定到开始屏幕磁贴；也可直接运行 `I:\DmOM\dist\DmOM-win-x64\DmOM.exe`。

## 启动/关闭顺序

启动：检查配置 → 检查 Tor/Caddy → 校验身份与文件权限 → 检查端口 → 生成 torrc/Caddyfile → 启动 Caddy → 本地 HTTP 健康检查 → 启动 Tor → 等待 Bootstrap → 校验隐藏服务 hostname → Running。

任何一步失败：按已启动的组件逆序回滚（停止 Tor → 停止 Caddy），报告每一步结果。

关闭：控制协议 `SIGNAL SHUTDOWN` → 等待 Tor 退出（超时则终止自有进程）→ 停止 Caddy → 确认无残留自有子进程 → Stopped。

## 安全设计

- 私钥只在内存中读取，从不写入日志、配置、界面文本；日志统一经过 `SecretRedactor` 脱敏。
- 身份导入是**新增复制**：目标同名目录已存在即拒绝，源头只读。
- ACL 收紧：身份目录 `icacls /inheritance:r`，仅当前账户与 `SYSTEM`。
- `ControlPort 127.0.0.1`、`CookieAuthentication 1`、`SocksPort 0`；Caddy `admin off`、`auto_https off`、仅 `http://127.0.0.1:18080`。
- 进程管理只持有自己 `Process.Start` 的句柄，按 PID+句柄终止，不按镜像名杀进程。
- 不修改 Windows 全局代理、不改防火墙、不装服务、不设自启、不开远程管理端口。

## 已知限制

- SHA3-256 使用托管实现：Windows 10 的 CNG 不提供 SHA3，`SHA3_256.HashData` 在 19045 上抛 `PlatformNotSupportedException`。
- Caddy 管理接口关闭，停止方式为终止自有子进程，而非 HTTP 管理 API。
- 首版不含 PHP/数据库/动态后端。
- 本机网络直连 Tor 入口节点被阻断，需在设置页填 `TorSocksProxy`（如 `127.0.0.1:7897`）才能 Bootstrap 100%。

## 文档

- [构建说明](docs/BUILD.md)
- [使用说明](docs/USAGE.md)
- [配置说明](docs/CONFIG.md)
- [测试报告](docs/TEST-REPORT.md)
- [迁移记录](docs/MIGRATION.md)
- [依赖与许可证](THIRD-PARTY-LICENSES.md)

## 界面截图

| 深色 · 运行中 | 深色 · 身份 |
|---|---|
| ![运行中](docs/shot-v4-dashboard.png) | ![浅色](docs/shot-v3-light.png) |

| 浅色 · 仪表盘 | 日志 |
|---|---|
| ![开始菜单](docs/shot-v4-startmenu.png) | ![关闭对话框](docs/shot-v2-close-dialog.png) |
