using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Onion;
using DmOM.Core.Security;
using DmOM.Core.Tor;
using DmOM.Core.Web;

namespace DmOM.Core.Orchestration;

/// <summary>
/// Drives the documented start/stop pipeline. Every step is reported to the UI,
/// and any failure triggers a rollback of exactly the components this call started.
/// </summary>
public sealed class ServiceOrchestrator
{
    private readonly IIdentityVerifier _identityVerifier;
    private readonly ITorManager _tor;
    private readonly IWebServerManager _web;
    private readonly IPortChecker _ports;
    private readonly IProcessLauncher _processes;
    private readonly ILogSink _log;
    private IProcessHandle? _site;

    public ServiceOrchestrator(
        IIdentityVerifier identityVerifier,
        ITorManager tor,
        IWebServerManager web,
        IPortChecker ports,
        IProcessLauncher processes,
        ILogSink log)
    {
        _identityVerifier = identityVerifier;
        _tor = tor;
        _web = web;
        _ports = ports;
        _processes = processes;
        _log = log;
    }

    public string ResolveSiteRoot(AppSettings settings, string workDirectory)
    {
        if (string.Equals(settings.WebsiteMode, "external", StringComparison.OrdinalIgnoreCase))
        {
            return PathGuard.RequireExistingDirectory(settings.ExternalWebsiteRoot, DmOM.Core.Localization.L.T("外部网站目录"));
        }
        string builtin = Path.Combine(workDirectory, "site");
        Directory.CreateDirectory(builtin);
        return builtin;
    }

    public async Task<StartupReport> StartAsync(
        AppSettings settings,
        string workDirectory,
        string identityDirectory,
        IProgress<(int Percent, string Summary)>? bootstrapProgress,
        CancellationToken cancellationToken)
    {
        var report = new StartupReportBuilder();
        bool caddyStarted = false;
        bool torStarted = false;
        bool siteStarted = false;

        try
        {
            // ---------- 1. configuration ----------
            string torExe = PathGuard.RequireExistingFile(settings.TorExecutablePath, DmOM.Core.Localization.L.T("Tor 可执行文件"));
            string caddyExe = PathGuard.RequireExistingFile(settings.CaddyExecutablePath, DmOM.Core.Localization.L.T("Caddy 可执行文件"));
            string identityDir = PathGuard.RequireExistingDirectory(identityDirectory, DmOM.Core.Localization.L.T("身份目录"));
            string siteRoot = ResolveSiteRoot(settings, workDirectory);
            string workDir = PathGuard.EnsureDirectory(workDirectory, DmOM.Core.Localization.L.T("工作目录"));
            report.Step(DmOM.Core.Localization.L.T("检查配置文件"), true, $"{workDir}");

            // ---------- 2. identity ----------
            IdentityInfo identity = _identityVerifier.Verify(identityDir);
            if (!identity.IsValid)
            {
                report.Step(DmOM.Core.Localization.L.T("验证 Onion 身份"), false, identity.Problem ?? DmOM.Core.Localization.L.T("身份无效"));
                return report.Fail(identity.Problem ?? DmOM.Core.Localization.L.T("身份无效"));
            }
            report.Step(DmOM.Core.Localization.L.T("验证 Onion 身份"), true, identity.OnionAddress);
            report.OnionAddress = identity.OnionAddress + OnionAddress.Suffix;

            // ---------- 2b. reclaim orphaned children from a previous run ----------
            ReclaimOrphans(torExe, caddyExe, siteExe: settings.SiteExecutablePath);

            // ---------- 3. ports ----------
            PortCheckResult webPort = _ports.Check(settings.WebPort);
            if (!webPort.Available)
            {
                report.Step(DmOM.Core.Localization.L.T("检查端口"), false, webPort.Detail ?? DmOM.Core.Localization.L.T("端口 已被占用"));
                return report.Fail(webPort.Detail ?? DmOM.Core.Localization.L.T("端口 已被占用"));
            }
            PortCheckResult controlPort = _ports.Check(settings.ControlPort);
            if (!controlPort.Available)
            {
                report.Step(DmOM.Core.Localization.L.T("检查端口"), false, controlPort.Detail ?? DmOM.Core.Localization.L.T("控制端口 已被占用"));
                return report.Fail(controlPort.Detail ?? DmOM.Core.Localization.L.T("控制端口 已被占用"));
            }
            report.Step(DmOM.Core.Localization.L.T("检查端口"), true, $"web={settings.WebPort}, control={settings.ControlPort}");

            // ---------- 4. config files ----------
            string torrcPath = Path.Combine(workDir, "torrc");
            string caddyfilePath = Path.Combine(workDir, "Caddyfile");
            string caddyLog = Path.Combine(workDir, "logs", "caddy-access.log");
            Directory.CreateDirectory(Path.GetDirectoryName(caddyLog)!);

            var extraTorLines = new List<string>();
            string effectiveSocks = string.IsNullOrWhiteSpace(settings.EffectiveSocksProxy)
                ? settings.TorSocksProxy
                : settings.EffectiveSocksProxy;
            if (!string.IsNullOrWhiteSpace(settings.EffectiveHttpProxy))
            {
                string httpProxy = settings.EffectiveHttpProxy.Trim();
                extraTorLines.Add("HTTPProxy " + httpProxy);
                extraTorLines.Add("HTTPSProxy " + httpProxy);
            }
            if (!string.IsNullOrWhiteSpace(effectiveSocks))
            {
                string proxy = effectiveSocks.Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(proxy,
                        @"^(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d):\d{1,5}$"))
                {
                    report.Step(DmOM.Core.Localization.L.T("检查配置文件"), false, DmOM.Core.Localization.L.T("TorSocksProxy 必须为 IPv4:端口"));
                    return report.Fail(DmOM.Core.Localization.L.T("TorSocksProxy 格式无效，应为 IPv4:端口"));
                }
                extraTorLines.Add("Socks5Proxy " + proxy);
            }

            string torrc = TorrcBuilder.Build(new TorConfigOptions
            {
                DataDirectory = Path.Combine(workDir, "tor-data"),
                HiddenServiceDirectory = identityDir,
                ControlPort = settings.ControlPort,
                LocalWebPort = settings.WebPort,
                HiddenServiceVirtualPort = settings.HiddenServiceVirtualPort,
                CookieAuthFilePath = Path.Combine(workDir, "tor-data", "control_auth_cookie"),
                ExtraLines = extraTorLines
            });
            Directory.CreateDirectory(Path.Combine(workDir, "tor-data"));
            File.WriteAllText(torrcPath, torrc);

            string caddyfile = CaddyfileBuilder.Build(new CaddyConfigOptions
            {
                ListenPort = settings.WebPort,
                SiteRoot = siteRoot,
                AccessLogPath = caddyLog,
                ProxyTarget = string.IsNullOrWhiteSpace(settings.WebProxyTarget) ? null : settings.WebProxyTarget.Trim()
            });
            File.WriteAllText(caddyfilePath, caddyfile);
            report.Step(DmOM.Core.Localization.L.T("生成 Tor / Caddy 配置"), true, Path.GetFileName(torrcPath) + ", " + Path.GetFileName(caddyfilePath));

            // ---------- 4b. optional site server (reverse-proxy target) ----------
            if (!string.IsNullOrWhiteSpace(settings.WebProxyTarget) &&
                !string.IsNullOrWhiteSpace(settings.SiteExecutablePath))
            {
                string siteExe = PathGuard.RequireExistingFile(settings.SiteExecutablePath, DmOM.Core.Localization.L.T("站点服务可执行文件"));
                string siteDir = string.IsNullOrWhiteSpace(settings.SiteWorkingDirectory)
                    ? workDir
                    : PathGuard.RequireExistingDirectory(settings.SiteWorkingDirectory, DmOM.Core.Localization.L.T("站点工作目录"));
                IReadOnlyList<string> siteArgs = DmOM.Core.Processes.CommandLine.Split(settings.SiteArguments);

                if (await WaitForEndpointAsync(settings.WebProxyTarget, 1, cancellationToken).ConfigureAwait(false))
                {
                    report.Step(DmOM.Core.Localization.L.T("启动站点服务"), true, DmOM.Core.Localization.L.T("已复用运行中的站点服务"));
                }
                else
                {
                _site = _processes.Start(
                    new ProcessSpec(siteExe, siteArgs, siteDir),
                    line => _log.Info("site.out", line),
                    line => _log.Warn("site.err", line));
                siteStarted = true;

                bool ready = await WaitForEndpointAsync(
                    settings.WebProxyTarget,
                    Math.Clamp(settings.SiteStartupTimeoutSeconds, 5, 300),
                    cancellationToken).ConfigureAwait(false);
                if (!ready)
                {
                    report.Step(DmOM.Core.Localization.L.T("启动站点服务"), false, DmOM.Core.Localization.L.T("在超时时间内未监听"));
                    return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("站点服务启动超时")).ConfigureAwait(false);
                }
                report.Step(DmOM.Core.Localization.L.T("启动站点服务"), true, $"{Path.GetFileName(siteExe)} → {settings.WebProxyTarget}");
            }
            }
            // ---------- 5. caddy ----------
            var healthUri = new Uri($"http://127.0.0.1:{settings.WebPort}/");
            await _web.StartAsync(caddyExe, caddyfilePath, workDir, healthUri, settings.HealthTimeout, cancellationToken)
                .ConfigureAwait(false);
            caddyStarted = true;
            if (!_web.Status.Healthy)
            {
                report.Step(DmOM.Core.Localization.L.T("启动本地 HTTP 服务"), false, _web.Status.LastError ?? DmOM.Core.Localization.L.T("Caddy 未通过健康检查"));
                return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("Caddy 健康检查失败")).ConfigureAwait(false);
            }
            report.Step(DmOM.Core.Localization.L.T("启动本地 HTTP 服务 (Caddy)"), true, healthUri.ToString());

            // ---------- 6. tor ----------
            await _tor.StartAsync(torExe, torrcPath, workDir, settings.ControlPort, settings.BootstrapTimeout, bootstrapProgress, cancellationToken)
                .ConfigureAwait(false);
            torStarted = true;
            if (_tor.Status.State != ServiceState.Running)
            {
                report.Step(DmOM.Core.Localization.L.T("启动 Tor"), false, _tor.Status.LastError ?? DmOM.Core.Localization.L.T("Tor 未能进入运行状态"));
                return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("Tor 启动失败")).ConfigureAwait(false);
            }
            report.Step(DmOM.Core.Localization.L.T("启动 Tor"), true, $"bootstrap {_tor.Status.BootstrapPercent}%");

            // ---------- 7. hidden service ----------
            string? hostname = _tor.ReadHostname(identityDir);
            if (string.IsNullOrWhiteSpace(hostname))
            {
                report.Step(DmOM.Core.Localization.L.T("读取 Onion hostname"), false, DmOM.Core.Localization.L.T("未找到 hostname 文件"));
                return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("缺少 hostname")).ConfigureAwait(false);
            }
            string published = OnionAddress.Normalize(hostname.Trim());
            if (!OnionAddress.IsValidV3(published) || published != identity.OnionAddress)
            {
                report.Step(DmOM.Core.Localization.L.T("验证 Onion Service"), false, DmOM.Core.Localization.L.T("Tor 发布的地址与身份不匹配"));
                return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("地址不匹配")).ConfigureAwait(false);
            }
            report.Step(DmOM.Core.Localization.L.T("验证 Onion Service"), true, published);

            report.Step(DmOM.Core.Localization.L.T("服务已就绪"), true, DmOM.Core.Localization.L.T("Tor + Caddy 均在运行"));
            return report.Ok();
        }
        catch (OperationCanceledException)
        {
            await RollbackAsync(report, caddyStarted, torStarted, siteStarted, DmOM.Core.Localization.L.T("操作已取消")).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            _log.Error("Startup", DmOM.Core.Localization.L.T("启动流程失败"), ex);
            report.Step(DmOM.Core.Localization.L.T("启动失败"), false, SecretRedactor.Redact(ex.Message));
            return await RollbackAsync(report, caddyStarted, torStarted, siteStarted, SecretRedactor.Redact(ex.Message)).ConfigureAwait(false);
        }
    }

    public async Task<StartupReport> StopAsync(CancellationToken cancellationToken)
    {
        var report = new StartupReportBuilder();
        try
        {
            await StopSiteAsync(cancellationToken).ConfigureAwait(false);
            await _tor.StopAsync(cancellationToken).ConfigureAwait(false);
            report.Step(DmOM.Core.Localization.L.T("优雅关闭 Tor"), _tor.Status.State == ServiceState.Stopped,
                _tor.Status.LastError ?? DmOM.Core.Localization.L.T("SIGNAL SHUTDOWN 已发送"));

            await _web.StopAsync(cancellationToken).ConfigureAwait(false);
            report.Step(DmOM.Core.Localization.L.T("停止 Caddy"), _web.Status.State == ServiceState.Stopped,
                _web.Status.LastError ?? DmOM.Core.Localization.L.T("进程已退出"));

            bool allExited = _processes.Owned.All(p => p.HasExited);
            report.Step(DmOM.Core.Localization.L.T("确认进程均已退出"), allExited, allExited ? DmOM.Core.Localization.L.T("无残留 DmOM 子进程") : DmOM.Core.Localization.L.T("仍有子进程存活"));
            return allExited ? report.Ok() : report.Fail(DmOM.Core.Localization.L.T("仍有子进程存活"));
        }
        catch (Exception ex)
        {
            _log.Error("Shutdown", DmOM.Core.Localization.L.T("关闭流程失败"), ex);
            return report.Fail(SecretRedactor.Redact(ex.Message));
        }
    }

    private void ReclaimOrphans(string torExe, string caddyExe, string? siteExe)
    {
        int killed = 0;
        foreach (string path in new[] { torExe, caddyExe })
        {
            string name = Path.GetFileNameWithoutExtension(path);
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName(name))
            {
                try
                {
                    if (p.Id == Environment.ProcessId) continue;
                    string? file = p.MainModule?.FileName;
                    if (file is null) continue;
                    if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) continue;
                    p.Kill(entireProcessTree: true);
                    p.WaitForExit(3000);
                    killed++;
                }
                catch
                {
                    // Another user's process or already exiting: ignore.
                }
            }
        }
        if (killed > 0)
        {
            _log.Info("startup", $"已结束 {killed} 个残留进程");
        }
    }
    private async Task<bool> WaitForEndpointAsync(string endpoint, int timeoutSeconds, CancellationToken cancellationToken)
    {
        int colon = endpoint.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(endpoint[(colon + 1)..], out int port)) return false;
        string host = endpoint[..colon];

        DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var client = new System.Net.Sockets.TcpClient();
                await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch
            {
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }
        }
        return false;
    }

    private async Task StopSiteAsync(CancellationToken cancellationToken)
    {
        IProcessHandle? process = _site;
        _site = null;
        if (process is null) return;

        try
        {
            if (!process.HasExited)
            {
                await process.TerminateAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            await process.DisposeAsync().ConfigureAwait(false);
        }
    }
    private async Task<StartupReport> RollbackAsync(StartupReportBuilder report, bool caddyStarted, bool torStarted, bool siteStarted, string error)
    {
        if (siteStarted)
        {
            try
            {
                await StopSiteAsync(CancellationToken.None).ConfigureAwait(false);
                report.Step(DmOM.Core.Localization.L.T("鍥炴粴: 鍋滄鍓嶇彔鏈嶅姟"), true, null);
            }
            catch (Exception ex)
            {
                report.Step(DmOM.Core.Localization.L.T("鍥炴粴: 鍋滄鍓嶇彔鏈嶅姟"), false, SecretRedactor.Redact(ex.Message));
            }
        }
        if (torStarted)
        {
            try
            {
                await _tor.StopAsync(CancellationToken.None).ConfigureAwait(false);
                report.Step(DmOM.Core.Localization.L.T("回滚: 停止 Tor"), true, null);
            }
            catch (Exception ex)
            {
                report.Step(DmOM.Core.Localization.L.T("回滚: 停止 Tor"), false, SecretRedactor.Redact(ex.Message));
            }
        }
        if (caddyStarted)
        {
            try
            {
                await _web.StopAsync(CancellationToken.None).ConfigureAwait(false);
                report.Step(DmOM.Core.Localization.L.T("回滚: 停止 Caddy"), true, null);
            }
            catch (Exception ex)
            {
                report.Step(DmOM.Core.Localization.L.T("回滚: 停止 Caddy"), false, SecretRedactor.Redact(ex.Message));
            }
        }
        return report.Fail(error, rolledBack: torStarted || caddyStarted);
    }
}

/// <summary>Mutable builder that turns step results into an immutable report.</summary>
internal sealed class StartupReportBuilder
{
    private readonly List<StartupStep> _steps = new();

    public string? OnionAddress { get; set; }

    public void Step(string name, bool ok, string? detail) => _steps.Add(new StartupStep(name, ok, detail));

    public StartupReport Ok() => new()
    {
        Success = true,
        Steps = _steps
    };

    public StartupReport Fail(string error, bool rolledBack = false) => new()
    {
        Success = false,
        Error = error,
        Steps = _steps,
        WasRolledBack = rolledBack
    };
}
