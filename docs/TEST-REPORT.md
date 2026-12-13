# 测试报告

日期：2026-12-12
被测版本：DmOM 1.0.0（.NET 10.0.405 / WPF，win-x64）
测试机器：Windows 10 Pro for Workstations 19045 · i5-4430 4C/4T · 16 GB

## 1. 单元测试

命令：`dotnet test tests\DmOM.Tests\DmOM.Tests.csproj -c Debug`

```
已通过! - 失败: 0，通过: 42，已跳过: 0，总计: 42，持续时间: 665 ms
```

| 测试类 | 覆盖点 | 数量 |
|---|---|---|
| `Ed25519Tests` | RFC 8032 向量 1/2（seed→pubkey）、标量乘确定性 | 3 |
| `OnionAddressTests` | 由已知公钥重算 `dmdh…` 地址、56 字符校验、校验和拒绝、字母表/长度拒绝、前缀大小写 | 6 |
| `IdentityVerifierTests` | 合法身份、hostname 与公钥不匹配、私钥截断、私钥标量被改、缺失目录、真实机器身份只读校验 | 6 |
| `ConfigBuilderTests` | torrc 监听/认证/隐藏服务端口、原生路径不带引号、含空格路径转引号、非法端口、非法引号、Caddyfile 回环 + admin off + auto_https off | 8 |
| `PortAndProcessTests` | 端口占用检测、越界端口、缺失可执行文件抛错、自有进程启动与终止 | 4 |
| `SettingsAndRedactionTests` | JSON 往返、端口冲突拒绝、脱敏（hex/base64/键值）、普通文本保留、公共 onion 地址保留、路径穿越、日志落盘脱敏 | 7 |
| `OrchestratorTests` | 全流程成功并生成配置、Tor 失败回滚 Caddy、端口占用提前失败、身份无效提前失败、hostname 不匹配回滚 | 5 |
| `IdentityStoreTests` | 导入复制且不改源、拒绝覆盖、备份三个文件 | 3 |

## 2. 真实服务端到端测试

工具：`tools\DmOM.E2E`（直接驱动 `ServiceOrchestrator` + 真实 `tor.exe` / `caddy.exe`）

二进制：

- Tor Expert Bundle 16.0.4 → `tor 0.4.9.18`
- Caddy 2.11.9

### 2.1 直连（无代理）— 部分通过

```
step OK   检查配置文件
step OK   验证 Onion 身份 :: dmdhwbqv…
step OK   检查端口 :: web=18080, control=19051
step OK   生成 Tor / Caddy 配置
step OK   启动本地 HTTP 服务 (Caddy) :: http://127.0.0.1:18080/
step FAIL 启动失败 :: Bootstrap 超时，最后进度 5% (Connecting to a relay)
step OK   回滚: 停止 Caddy
stop.success = True; owned processes running = 0
RESULT: FAIL
```

结论：本机网络不允许 Tor 直连入口节点，Bootstrap 停在 5%。**控制端口 Cookie 认证、Bootstrap 轮询、失败回滚、进程清理全部验证通过**，唯一未达成的是 Tor 网络连通性。

### 2.2 经本机 SOCKS5（Clash 7897）— 全部通过

```
DMOM_TOR_SOCKS=127.0.0.1:7897 DMOM_BOOTSTRAP_TIMEOUT=240
...
step OK   启动 Tor :: bootstrap 100%
step OK   验证 Onion Service :: dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd
step OK   服务已就绪 :: Tor + Caddy 均在运行
start.success = True  rolledBack=False
http http://127.0.0.1:18080/ -> 200 OK, 1230 bytes
http.body.contains.marker = True
hostname file = dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd.onion
hostname.match = True
tor.bootstrap  = 100% Done
caddy.healthy  = True
stop OK   优雅关闭 Tor :: SIGNAL SHUTDOWN 已发送
stop OK   停止 Caddy :: 进程已退出
stop OK   确认进程均已退出 :: 无残留 DmOM 子进程
RESULT: PASS
```

覆盖：配置生成 → Caddy 启动 → 本地 HTTP 200 → Tor 启动 → ControlPort Cookie 认证 → Bootstrap 100% → hostname 校验 → 优雅关闭 → 无残留进程。

## 3. UI 冒烟测试

| 项 | 结果 |
|---|---|
| 窗口与主界面渲染（深色/浅色） | 通过，见 `docs/shot-dashboard-dark.png`、`docs/shot-dashboard-light.png` |
| 身份页（地址/校验/指纹/ACL 区） | 通过，`docs/shot-identity-dark.png` |
| Tor 页（路径自动检测、端口、超时、Bootstrap 条） | 通过，`docs/shot-tor-dark.png` |
| 日志页（JSONL 脱敏、onion 地址保留） | 通过，`docs/shot-logs-dark.png` |
| 设置页 | 通过，`docs/shot-settings-dark.png` |
| 首次运行自动检测 tor/caddy/identity 并落盘 settings.json | 通过 |
| 深色标题栏（DWM） | 通过 |
| 主题切换 | 通过（重建窗口，状态保留） |

## 4. 未完成 / 未验证项

| 项 | 说明 |
|---|---|
| 从外部 Tor 客户端访问该 onion | 本机无第二个 Tor 客户端与出口网络，未验证「外部浏览器经 Tor 网络打开该地址」；已在本机验证 HiddenService 发布且 hostname 与身份一致 |
| 托盘菜单点击自动化 | NotifyIcon 菜单以人工方式实现，未做自动化 UI 驱动测试；应用启动时图标已创建（`TrayService` 构造即 Visible） |
| 无代理直连 Tor | 受本机网络限制失败，属环境限制，非代码缺陷 |

## 5. 缺陷与修复记录

| 编号 | 现象 | 根因 | 修复 |
|---|---|---|---|
| D-01 | v3 地址计算抛 `PlatformNotSupportedException` | Windows 10 CNG 无 SHA3，.NET `SHA3_256.HashData` 不支持 19045 | 自研 FIPS 202 SHA3-256（`Crypto/Sha3.cs`），RFC 向量验证 |
| D-02 | Tor 启动即退出（code 1） | torrc 中 `Log notice file "D:/..."` 打开失败（Tor 对引号路径处理异常） | 移除 file 日志，改 `Log notice stdout`，由 DmOM 捕获并脱敏入库 |
| D-03 | Tor 报 `Invalid escape sequence` | 引号内 Windows 反斜杠被 Tor 当转义符 | 路径无空格时输出裸原生路径；含空格才加引号并转正斜杠 |
| D-04 | 日志把 onion 地址打成 `[redacted-b64]` | 43+ 位 base64 规则误伤 | 先提取 onion 地址占位，脱敏后还原 |
| D-05 | 身份页 TextBox 双向绑定只读属性抛异常 | `TextBox.Text` 默认 TwoWay | 显式 `Mode=OneWay` |
| D-06 | 状态栏/侧边栏字号与主题不生效 | 未应用保存的主题字典 | 启动时先 `ApplyTheme` 再建窗口 |
| D-07 | Tor/Caddy 路径未自动填充 | Expert Bundle 目录层级为 `runtime\tor\tor\tor.exe` | 候选路径补充该层级 |
| D-08 | 「BOOTSTRAP 超时」显示健康检查值 | 绑定了错误属性 | 新增 `BootstrapTimeout` 并绑定 |

## 6. 结论

- 代码：4 个项目全部编译通过（Release/Debug，0 错误）。
- 单元测试：42/42 通过。
- 端到端：在本机 SOCKS5 代理可用时**全链路 PASS**；无代理时按设计回滚，无残留进程。
- 交付：自包含 `dist\DmOM-win-x64\DmOM.exe` 可直接在 Windows 10 x64 运行。

## 7. 迁移后复测（D: → I:）

源码、身份、备份、Tor/Caddy 运行时迁到 I: 后重新执行：

- dotnet build DmOM.slnx -c Release：0 错误
- dotnet test：42/42 通过
- 发布版 I:\DmOM\dist\DmOM-win-x64\DmOM.exe：启动正常，身份校验通过
- tools\DmOM.E2E（真实 Tor 0.4.9.18 + Caddy 2.11.9，经本机 SOCKS5）：**RESULT: PASS**
  - I: 运行时路径生效：I:\DmOM\runtime\tor\tor\tor.exe、I:\DmOM\runtime\caddy\caddy.exe
  - 身份：I:\DmOM-Keys\...onion，hostname 校验一致
  - HTTP 200（1230 B）、Bootstrap 100%、优雅关闭、零残留进程

迁移细节见 docs/MIGRATION.md。