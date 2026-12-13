# 配置说明

配置文件：`%LOCALAPPDATA%\DmOM\settings.json`（JSON，UTF-8，不含任何密钥内容）。

## 字段

| 字段 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `TorExecutablePath` | string | 自动检测 | `tor.exe` 完整路径 |
| `CaddyExecutablePath` | string | 自动检测 | `caddy.exe` 完整路径 |
| `IdentityDirectory` | string | `I:\DmOM-Keys` 下最新 `.onion` | 身份目录（含三个密钥文件） |
| `TorDataDirectory` | string | `work\tor-data` | Tor DataDirectory |
| `WorkDirectory` | string | `%LOCALAPPDATA%\DmOM\work` | torrc / Caddyfile / 站点 / 日志的生成位置 |
| `SiteExecutablePath` | string | 空 | 站点服务可执行文件（如 node.exe），设置后随 DmOM 启停 |
| `SiteArguments` | string | 空 | 站点启动参数（支持双引号） |
| `SiteWorkingDirectory` | string | 空 | 站点工作目录 |
| `SiteStartupTimeoutSeconds` | int | 60 | 等待站点端口就绪的超时 |
| `WebProxyTarget` | string | 空 | 设置后 Caddy 反向代理到该本地服务（如 `127.0.0.1:3111`），留空为静态站 |
| `WebPort` | int | 18080 | Caddy 监听端口（固定绑定 127.0.0.1） |
| `ControlPort` | int | 19051 | Tor 控制端口（固定绑定 127.0.0.1） |
| `HiddenServiceVirtualPort` | int | 80 | Onion 服务发布端口 |
| `WebsiteMode` | string | `builtin` | `builtin` 或 `external` |
| `ExternalWebsiteRoot` | string | 空 | 外部站点根目录 |
| `Theme` | string | `dark` | `dark` 或 `light` |
| `Accent` | string | `blue` | 强调色：`green`/`blue`/`purple`/`amber`/`red`/`cyan` |
| `CloseBehaviorAsked` | bool | false | 是否已回答过首次关闭对话框 |
| `CloseToTray` | bool | true | 关闭窗口最小化到托盘 |
| `MinimizeToTray` | bool | false | 最小化到托盘（保留字段） |
| `MinerExecutablePath` | string | 自动检测 | mkp224o.exe 路径 |
| `VanityDirectory` | string | `I:\DmOM-Keys\vanity` | 挖掘输出目录 |
| `VanityPrefix` | string | `dmdh` | 默认前缀 |
| `VanityCount` | int | 1 | 每次目标任务数 |
| `VanityThreads` | int | 3 | 挖掘线程数 |
| `TorSocksProxy` | string | 空 | 可选：Tor 自身出站走本机 SOCKS5，形如 `127.0.0.1:7897`；留空为直连 |
| `BootstrapTimeoutSeconds` | int | 300 | Tor Bootstrap 超时（钳制 10–1800） |
| `HealthTimeoutSeconds` | int | 30 | Caddy 健康检查超时（钳制 3–300） |
| `StopTimeoutSeconds` | int | 45 | 关闭超时（钳制 5–600） |

## 校验规则

- `WebPort` 与 `ControlPort` 不能相同。
- 端口范围 1–65535。
- 保存采用「临时文件 + 替换」，避免半截 JSON。
- 读取失败时回退到默认设置并在日志中告警。

## 生成的 Tor 配置

每次启动重写 `work\torrc`：

```
SocksPort 0
ControlPort 127.0.0.1:19051
CookieAuthentication 1
CookieAuthFile "...\tor-data\control_auth_cookie"
CookieAuthFileGroupReadable 0
DataDirectory "...\tor-data"
Log notice file "...\logs\tor.log"
HiddenServiceDir "I:\DmOM-Keys\<address>.onion"
HiddenServiceVersion 3
HiddenServicePort 80 127.0.0.1:18080
```

## 生成的 Caddy 配置

每次启动重写 `work\Caddyfile`：

```
{
	admin off
	auto_https off
	persist_config off
}

:18080 {
	bind 127.0.0.1
	root * "<站点根>"
	encode gzip zstd
	file_server
	header { X-Content-Type-Options "nosniff" ... }
	log { output file "<work>\logs\caddy-access.log" { roll_size 5MiB ... } format json }
}
```

## 日志

`%LOCALAPPDATA%\DmOM\logs\dmom-YYYYMMDD.jsonl`，每行一个 JSON 对象：

```json
{"ts":"2026-12-12T22:55:34.8747742+08:00","level":"INFO","category":"identity","message":"身份验证通过: dmdh....onion"}
```

写入前统一脱敏：64 位以上十六进制、43 字符以上 base64 串、`secret/token/password/cookie=...` 全部替换为 `[redacted-*]`；onion 地址保留。
