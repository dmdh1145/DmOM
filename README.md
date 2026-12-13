# DmOM · DmDh Onion Manager

Windows 上的 Tor v3 洋葱服务管理器。一个窗口里完成：生成 onion 地址、托管静态网站、启动 Tor 与 Caddy、把本站发布到 Tor 网络。

装完即用：安装包内置 Tor、Caddy、mkp224o，自带首次运行向导，免管理员、免装 .NET。界面中文 / English 自动跟随系统，Tor 的上游代理自动读取 Windows 系统代理。

- 项目主页：https://github.com/dmdh1145/DmOM
- 下载安装包：https://github.com/dmdh1145/DmOM/releases
- 目标身份（本机部署）：`dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd.onion`
- 技术栈：C# / .NET 10 / WPF / MVVM / `System.Text.Json` / 结构化 JSONL 日志

![仪表盘](docs/shot-dashboard.png)

## 它解决什么问题

自己跑一个 onion 站点，通常要手动处理：Tor 配置、隐藏服务目录、ControlPort 认证、反向代理、端口占用、进程退出后的残留、身份密钥校验。任何一步出错，站点就静默不可达。

DmOM 把这些收进一个编排流程：按顺序检查配置、校验身份、生成 torrc 与 Caddyfile、拉起站点进程、启动 Caddy、等待 Tor bootstrap、校验发布地址；任一步失败按逆序回滚，并把每一步结果列在界面上。

## 主要功能

### 一键启动与停止

- 启动顺序：检查配置 → 校验身份 → 检查端口 → 生成配置 → 启动站点服务 → 启动 Caddy → 启动 Tor → 等待 bootstrap 100% → 校验隐藏服务地址
- 停止顺序：`SIGNAL SHUTDOWN` 优雅关闭 Tor → 停止 Caddy → 停止站点进程 → 确认无残留子进程
- 失败自动回滚，界面逐条显示每一步的成功/失败原因
- 启动中可点「停止」取消并回滚；运行中「启动」按钮禁用，避免重复启动
- 启动前回收上次异常退出留下的 tor / caddy 进程，避免「端口已被占用」

### 首次运行向导

安装后第一次打开自动出现，覆盖在主界面上，共四步，可整体跳过：

1. 选择语言（默认跟随系统，其他系统回退英文）
2. 软件介绍与数据位置说明
3. 生成 onion 地址（内置 mkp224o，默认前缀 `dmdh`，实时进度）
4. 选择静态站点目录（校验 `index.html`，可留空使用内置测试页）

### 静态网站托管

- 支持任意外部静态站点目录，Caddy 直接以该目录为站点根，改文件立即生效
- 未配置目录时使用内置测试页，中英文随软件语言
- 可选反向代理模式：把站点交给本地动态服务（如 Next.js），DmOM 负责拉起与守护该进程

### 代理自动适配

- 默认读取 Windows 系统代理（`ProxyEnable` / `ProxyServer`）
- 自动探测代理协议：SOCKS5 直接写 `Socks5Proxy`；HTTP 代理写 `HTTPProxy` / `HTTPSProxy`
- 也支持手动指定 SOCKS5 地址，或直连
- 无需用户理解 Tor 的代理参数

![设置](docs/shot-settings.png)

### 地址挖掘与管理

- 内置 mkp224o，按前缀生成 v3 地址，实时显示速度、已尝试、命中、完成概率、ETA
- 前缀限制小写 base32（a-z、2-7），向导内限制 6 字符
- 生成结果自动校验（hostname、checksum、密钥配对），可一键设为当前身份
- 密钥只落在本机目录，界面不展示私钥

![地址](docs/shot-vanity.png)

### Onion 身份

- 导入已有 v3 身份，独立做密码学校验：hostname、公钥、私钥、校验和、ACL
- 显示公钥指纹、目录路径、文件检查结果
- 备份身份目录；**从不生成新身份，从不覆盖已有密钥**
- 新安装的导入位置默认为空，由向导写入，不绑定任何开发机路径

![Onion 身份](docs/shot-identity.png)

### 其它

| 模块 | 能力 |
|---|---|
| 单实例 | 重复启动直接唤出已有窗口 |
| 托盘 | 左键打开窗口；右键启动/停止/复制地址/打开日志/退出；关窗最小化 |
| 开机自启 | 安装器可选；启动后自动开启服务、最小化到托盘 |
| 界面 | 深色 / 浅色主题、6 种强调色、细滚动条与边缘渐隐、125%/150% DPI 适配 |
| 日志 | JSONL 结构化日志，路径与密钥脱敏，可在界面查看与打开目录 |
| 站点进程 | 可选托管本地站点进程（可执行文件 / 参数 / 工作目录 / 启动超时），随服务一起启停 |

## 安装

从 [Releases](https://github.com/dmdh1145/DmOM/releases) 下载 `DmOM-Setup-x.y.z.exe`，双击安装：

- 默认装到 `%LOCALAPPDATA%\Programs\DmOM`，全程不需要管理员
- 勾选项：创建桌面快捷方式（默认不勾）、开机自动启动（默认不勾）、安装后启动（默认勾）
- 卸载保留 `%LOCALAPPDATA%\DmOM` 下的设置与身份，避免误删 onion 密钥
- 目标系统：Windows 10 1607+ / Windows 11 x64；不需要预装 .NET

首次启动走完向导即可。若目标网络必须经过代理，确认系统代理可用即可，DmOM 会自动识别。

## 快速开始（源码）

```powershell
# 编译与测试
dotnet build DmOM.slnx -c Release
dotnet test tests/DmOM.Tests -c Release

# 运行
dotnet run --project src/DmOM.App -c Release

# 自包含发布
dotnet publish src/DmOM.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=false -o dist\DmOM-win-x64
```

打包安装器：

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\DmOM.iss
```

## 目录结构

```
DmOM.slnx
src\DmOM.Core\              Crypto / Identity / Onion / Tor / Web / Orchestration / Localization
src\DmOM.Infrastructure\    Processes / TorControl / Caddy / IdentityStore / Config / Logging / ACL / Vanity
src\DmOM.App\               WPF + MVVM：窗口、7 个页面、托盘、主题、控件
tests\DmOM.Tests\           xUnit 测试（58 项）
tools\DmOM.E2E\             真实 tor.exe + caddy.exe 端到端工具
installer\DmOM.iss          Inno Setup 安装脚本
docs\                       构建 / 使用 / 配置 / 测试报告 / 截图
```

## 数据与安全

- 配置：`%LOCALAPPDATA%\DmOM\settings.json`
- 运行目录：`%LOCALAPPDATA%\DmOM\work`（torrc、Caddyfile、站点）
- 身份：默认 `%LOCALAPPDATA%\DmOM\keys`，可在设置中改为任意目录
- 监听端口只有回环：Caddy `127.0.0.1:18080`，Tor ControlPort `127.0.0.1:19051`，站点 `127.0.0.1:3111`
- Tor 强制 Cookie 认证；日志对密钥与路径做脱敏
- 密钥目录默认 ACL 仅当前账户与 SYSTEM

## 已知限制

- 不解析 PAC 脚本（`AutoConfigURL`）；此类环境请手动填写代理
- 不支持需要用户名密码认证的代理
- 动态站点需自行准备站点程序，DmOM 只负责拉起与反代
- 安装包未做代码签名，首次运行会有 SmartScreen 提示

## 许可

MIT。第三方组件许可见 [THIRD-PARTY-LICENSES.md](THIRD-PARTY-LICENSES.md)。
