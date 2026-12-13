# 构建说明

## 环境

| 项 | 本机实测值 |
|---|---|
| OS | Windows 10 Pro for Workstations 19045 x64 |
| CPU | Intel Core i5-4430 4C/4T |
| .NET SDK | 10.0.405（LTS） |
| 运行时 | Microsoft.NETCore.App 10.0.16 / Microsoft.WindowsDesktop.App 10.0.16 |
| WPF | 随 WindowsDesktop 运行时提供，Windows 10 19045 原生支持 |

.NET 10 是当前 LTS 版本，支持周期至 2028-11；WPF 仍是 Windows 桌面受支持的技术栈。

## 安装 SDK

```powershell
# 官方脚本（本机已验证）
curl.exe -L -o dotnet-install.ps1 https://dot.net/v1/dotnet-install.ps1
powershell -File dotnet-install.ps1 -Channel 10.0 -InstallDir "C:\Program Files\dotnet" -NoPath
```

## 编译

```powershell
$env:PATH = "C:\Program Files\dotnet;" + $env:PATH
cd I:\DmOM
dotnet restore DmOM.slnx
dotnet build DmOM.slnx -c Release
```

## 测试

```powershell
dotnet test tests\DmOM.Tests\DmOM.Tests.csproj -c Release
```

## 端到端测试（真实 Tor + Caddy）

```powershell
# 依赖：I:\DmOM\runtime\tor\tor\tor.exe 与 I:\DmOM\runtime\caddy\caddy.exe
# 本机网络需要 SOCKS5 出口时：
$env:DMOM_TOR_SOCKS = "127.0.0.1:7897"
dotnet run --project tools\DmOM.E2E -c Release
```

退出码：`0` 全链路成功，`1` 启动失败（Tor bootstrap 等），`2` 身份无效，`3` 超时。

## 发布

```powershell
# 自包含（目标机不需要安装 .NET）
dotnet publish src\DmOM.App\DmOM.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishReadyToRun=false -o dist\DmOM-win-x64

# 框架依赖（体积小，要求目标机装 .NET 10 Desktop Runtime）
dotnet publish src\DmOM.App\DmOM.App.csproj -c Release -r win-x64 --self-contained false `
  -o dist\DmOM-win-x64-fd
```

产物：`dist\DmOM-win-x64\DmOM.exe`。

## 运行时依赖

| 组件 | 版本 | 说明 |
|---|---|---|
| Tor Expert Bundle | 0.4.9.18（16.0.4 包） | `runtime\tor\tor\tor.exe`，官方二进制 |
| Caddy | 2.11.9 | 单文件 `runtime\caddy\caddy.exe` |
| libsodium 等 | — | 应用本身无第三方 NuGet 运行时依赖 |

Tor 与 Caddy 由用户自行放入 `runtime` 目录，DmOM 只检测与启动，不自动下载。
