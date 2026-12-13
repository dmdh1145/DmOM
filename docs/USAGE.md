# 使用说明

## 启动方式

| 方式 | 说明 |
|---|---|
| 开始菜单 | 搜索 DmOM，或「所有应用」→ D 组 → DmOM |
| 开始屏幕磁贴 | 已固定，点绿色 D 磁贴直接启动 |
| 快捷方式文件 | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\DmOM.lnk` |
| 直接运行 | `I:\DmOM\dist\DmOM-win-x64\DmOM.exe` |

快捷方式属性：目标 `I:\DmOM\dist\DmOM-win-x64\DmOM.exe`，起始位置同目录，图标取自 exe 内嵌的 `Assets\DmOM.ico`。
## 地址（Vanity）

侧栏「地址」页负责批量生成与管理 dmdh 前缀的 v3 地址，底层调用本地 mkp224o：

| 项 | 说明 |
|---|---|
| 工具 | `I:\DmOM\tools\mkp224o\mkp224o.exe`（随附 DLL，自动检测） |
| 前缀 | 仅小写 base32（a-z、2-7），长度每 +1，期望候选 ×32 |
| 数量 / 线程 | 目标地址数；线程数默认 3 |
| 输出目录 | 默认 `I:\DmOM-Keys\vanity`，每次命中生成一个 `<地址>.onion` 目录 |
| 动态站点 | 设置页「反向代理目标」填 `127.0.0.1:端口` 后，Caddy 用 reverse_proxy 转发到本地站点服务（静态站留空） |
| 外观 | 深色/浅色与强调色点选后立即预览，点「保存」持久化（无需重启） |
| 进度 | 完成概率、速度、已尝试、命中数、用时与 ETA；完成后平滑到 100% 并转绿 |
| 列表 | 扫描输出目录并逐条做 hostname/checksum/密钥配对验证 |
| 操作 | 复制地址、打开密钥目录、设为当前身份（需重启服务生效） |
## 外观

设置 → 外观（标题栏随主题变化）：

| 项 | 说明 |
|---|---|
| 主题 | 深色 / 浅色 |
| 强调色 | 青绿、蓝、紫、琥珀、红、青，共 6 种 |

保存后立即生效（窗口重建，状态保留）。

## 关闭与最小化

- 最小化按钮：最小化到任务栏，不隐藏。
- 首次点击关闭：弹出与主界面同风格的自定义对话框（完全退出 / 最小化到托盘 / 取消），选择后记住。
- 之后可在 设置 → 关闭行为 中修改。

## 单实例

同时只运行一个 DmOM 进程；再次启动会把已有窗口唤到前台。

## 打开 Onion 地址

「在 Tor 浏览器中打开」优先使用本机已安装的 Tor Browser；未检测到时用默认浏览器打开 https://www.torproject.org/download/ 。
## 首次启动

1. 把 Tor Expert Bundle 解压到 `%LOCALAPPDATA%\DmOM\runtime\tor\`，得到 `tor\tor.exe`。
2. 把 `caddy.exe` 放到 `%LOCALAPPDATA%\DmOM\runtime\caddy\caddy.exe`。
3. 启动 `DmOM.exe`。设置页应自动填入三个路径；若为空，手动指定。
4. 「Onion 身份」页确认状态为 **已验证**，并检查 `IdentityChecks` 全为 OK。

## 启动服务

点「启动服务」。仪表盘的启动步骤会按顺序出现：

```
检查配置文件 → 验证 Onion 身份 → 检查端口 → 生成 Tor/Caddy 配置
→ 启动本地 HTTP 服务 → 启动 Tor → 读取 Onion hostname → 验证 Onion Service → 服务已就绪
```

任一步失败会显示原因并回滚已启动的组件，失败步骤标红。

## 网站

- **内置网站**：`%LOCALAPPDATA%\DmOM\work\site\index.html`，用于验证整条 Onion 链路。
- **外部目录**：「本地 Web」页选「外部静态网站目录」并指定任意含 `index.html` 的目录。
- 切换后需重启服务（停止 → 启动）才会重写 Caddyfile。

## 托盘

| 操作 | 行为 |
|---|---|
| 左键单击 / 双击 | 显示主窗口 |
| 右键 → 启动服务 / 停止服务 | 与主界面按钮相同 |
| 右键 → 打开 Onion 地址 | 用默认浏览器打开 `http://<address>.onion`（需要 Tor 浏览器或本地 Tor 代理才能解析） |
| 右键 → 复制 Onion 地址 | 复制完整 56 字符地址 + `.onion` |
| 右键 → 打开日志目录 | 打开 JSONL 日志所在目录 |
| 右键 → 退出 DmOM | 若服务在运行，询问：是=关闭服务后退出，否=保持服务退出，取消=留在程序 |

关闭窗口默认最小化到托盘（可在设置中关闭该行为）。

## 身份

- 「导入身份…」选择包含 `hostname`、`hs_ed25519_public_key`、`hs_ed25519_secret_key` 的目录，DmOM 会先完整校验再复制到导入根目录（默认 `I:\DmOM-Keys`）。
- 目标地址同名目录已存在时直接拒绝，不会覆盖。
- 「备份身份」复制到 `%LOCALAPPDATA%\DmOM\backups\<address>-<timestamp>`，并收紧 ACL。
- 「查看 ACL」显示 `icacls` 输出，确认只有当前账户与 SYSTEM。

## 主题

左下角「切换主题」在深色/浅色之间切换。切换会重建主窗口（状态保留）。

## 排错

| 现象 | 处理 |
|---|---|
| 启动报「端口已被占用」 | 改「设置 → WEB 端口 / CONTROL 端口」，或用 `netstat -ano \| findstr :18080` 找出占用者 |
| Tor 一直停在 bootstrap 0-14% | 检查网络是否允许 Tor 直连；DmOM 不代理 Tor 流量 |
| Caddy 启动即退出 | 看「日志」页 `caddy.err`，常见为网站目录不存在或 Caddyfile 路径含非法字符 |
| 身份显示「私钥推导出的公钥与公钥文件不一致」 | 密钥文件被改动，停止使用并从离线备份恢复 |
