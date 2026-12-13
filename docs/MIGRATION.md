# 迁移记录：D: → I:（2026-12-12）

## 目标

把 DmOM 项目、身份密钥、离线备份、Tor/Caddy 运行时全部迁到 `I:`，D: 只保留系统盘自身内容。

## 迁移后布局

| 内容 | 新位置 | 大小 | 校验 |
|---|---|---|---|
| 源码 / 测试 / 工具 / dist / docs | `I:\DmOM\` | 340 文件 | `dist\DmOM-win-x64.zip` SHA-256 与源一致 |
| Tor 运行时 | `I:\DmOM\runtime\tor\tor\tor.exe` | 10.3 MB | 版本 0.4.9.18 |
| Caddy 运行时 | `I:\DmOM\runtime\caddy\caddy.exe` | 53.1 MB | 版本 2.11.9 |
| Onion 身份 | `I:\DmOM-Keys\<address>.onion\` | 3 文件 224 B | 三个文件 SHA-256 逐字节一致 |
| 加密备份 | `I:\DmOM-Backup\` | .enc + 口令 + 脚本 | 从 I: 回读解密，三文件哈希一致 |
| 文档人肉拷贝包 | `C:\Users\Administrator\Documents\DmOM-Backup\`、`F:\文档\DmOM-Backup\` | .enc + 口令 + 脚本 + README | SHA-256 `CC0EE0C3…` |

D: 上的 `DmOM`、`DmOM-Keys`、`DmOM-Backup` 已删除（删除前逐项校验通过）。

## 身份密钥哈希（迁移前后一致）

```
hostname               64 B  F5DF4895BAC0D8CD…
hs_ed25519_public_key  64 B  7DEE46DA17E7CB8F…
hs_ed25519_secret_key  96 B  2CA7618104CDDF42…
```

ACL（迁移后重新收紧）：

```
I:\DmOM-Keys\...\hs_ed25519_secret_key
  NT AUTHORITY\SYSTEM:(F)
  DESKTOP-SUKBS2N\Administrator:(F)
I:\DmOM-Backup
  NT AUTHORITY\SYSTEM:(OI)(CI)(F)
  DESKTOP-SUKBS2N\Administrator:(OI)(CI)(F)
```

## 代码与配置同步修改

| 位置 | 修改 |
|---|---|
| `DmOM.Infrastructure/DmOMEnvironment.cs` | `DefaultIdentityRoot` → `I:\DmOM-Keys`；Tor/Caddy 候选路径加 `I:\DmOM\runtime\...`（保留 C:/D: 兼容项） |
| `tests/DmOM.Tests/IdentityVerifierTests.cs` | 真实身份测试优先 `I:\DmOM-Keys`，回退 `D:\DmOM-Keys` |
| `tools/DmOM.E2E/Program.cs` | 改为 `DmOMEnvironment.DetectTor()/DetectCaddy()`，不再硬编码路径 |
| `%LOCALAPPDATA%\DmOM\settings.json` | Tor/Caddy/Identity 三路径改为 I: |
| `README.md`、`docs/*.md` | 全部路径与启动命令改为 I: / `DmOM.slnx` |

## 未迁移项（有意保留）

`%LOCALAPPDATA%\DmOM\` 下的 `settings.json`、`logs\`、`work\`、`backups\` 属于 Windows 标准应用数据目录，保留原地；DmOM 的「打开日志目录」「设置」仍指向这里。若需要把这些也放到 I:，改 `AppHost` 传入 `DmOMEnvironment(appDataRoot)` 即可。

## 编译与运行验证

- `dotnet build DmOM.slnx -c Release`：0 错误
- `dotnet test`：42/42 通过
- 发布版 `I:\DmOM\dist\DmOM-win-x64\DmOM.exe` 启动、身份校验通过（日志 23:26:42）
- E2E 从 I: 运行，见 `docs/TEST-REPORT.md` 最新一次记录

## U 盘状态（未完成项）

用户插入的 U 盘在 USB 描述符阶段枚举失败：

```
USB\VID_0000&PID_0002\5&297258BB&0&2   CM_PROB_FAILED_POST_START
未知 USB 设备(设备描述符请求失败)   端口 Port_#0002.Hub_#0003（xHCI 根集线器）
```

已尝试且无效的软件修复：`pnputil /remove-device` + 重新扫描、重启该 USB 设备、重启 xHCI 根集线器（端口断电重枚举）、重启 xHCI 控制器、关闭 USB 选择性挂起并再次重枚举。全程键鼠无异常。

结论：属硬件/接触/供电层面问题，需要换机箱后面板 USB 2.0 口、换线或更换 U 盘。插上能识别后运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File I:\DmOM-Backup\prepare-usb.ps1
```

脚本会自动找可移动卷、复制 .enc 与口令、比对 SHA-256、并从介质回读解密校验（可加 `-CheckDisk` 先跑 chkdsk /f）。
