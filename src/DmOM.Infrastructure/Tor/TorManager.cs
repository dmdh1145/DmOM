using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Tor;

namespace DmOM.Infrastructure.Tor;

/// <summary>Owns exactly one Tor child process and its control connection.</summary>
public sealed class TorManager : ITorManager, IAsyncDisposable
{
    private readonly IProcessLauncher _launcher;
    private readonly ILogSink _log;
    private readonly string _controlHost = "127.0.0.1";
    private IProcessHandle? _process;
    private TorControlClient? _control;
    private TorStatus _status = new();
    private CancellationTokenSource? _lifetime;

    public TorManager(IProcessLauncher launcher, ILogSink log)
    {
        _launcher = launcher;
        _log = log;
    }

    public TorStatus Status => _status;

    public event EventHandler<TorStatus>? StatusChanged;

    public async Task StartAsync(string torExecutablePath, string torrcPath, string workingDirectory, int controlPort,
        TimeSpan bootstrapTimeout, IProgress<(int Percent, string Summary)>? progress, CancellationToken cancellationToken)
    {
        if (_process is { HasExited: false })
        {
            throw new TorControlException(DmOM.Core.Localization.L.T("Tor 已在运行。"));
        }

        Update(new TorStatus { State = ServiceState.Starting });
        _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            var spec = new ProcessSpec(
                torExecutablePath,
                new[] { "-f", torrcPath },
                workingDirectory);

            _process = _launcher.Start(spec,
                line => { if (!string.IsNullOrWhiteSpace(line)) _log.Info("tor.out", line); },
                line => { if (!string.IsNullOrWhiteSpace(line)) _log.Warn("tor.err", line); });
            _log.Info("tor", DmOM.Core.Localization.L.T("Tor 启动, PID"));

            TorControlClient control = await ConnectWithRetryAsync(controlPort, TimeSpan.FromSeconds(60), cancellationToken)
                .ConfigureAwait(false);

            string protocolInfo = await control.ProtocolInfoAsync(cancellationToken).ConfigureAwait(false);
            string? cookieFile = TorControlProtocol.ParseCookieFile(protocolInfo);
            if (string.IsNullOrEmpty(cookieFile))
            {
                throw new TorControlException(DmOM.Core.Localization.L.T("Tor 未返回 Cookie 文件路径，拒绝无认证连接。"));
            }
            if (!File.Exists(cookieFile))
            {
                throw new TorControlException(DmOM.Core.Localization.L.T("控制端口 Cookie 文件不存在。"));
            }

            string authResponse = await control.AuthenticateWithCookieAsync(cookieFile, cancellationToken).ConfigureAwait(false);
            if (!TorControlProtocol.IsSuccess(authResponse))
            {
                throw new TorControlException(DmOM.Core.Localization.L.T("ControlPort Cookie 认证失败。"));
            }
            _control = control;

            DateTimeOffset started = DateTimeOffset.Now;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_process.HasExited)
                {
                    throw new TorControlException(DmOM.Core.Localization.L.T("Tor 进程提前退出 (code )."));
                }

                (int percent, string summary) = await _control.BootstrapPhaseAsync(cancellationToken).ConfigureAwait(false);
                progress?.Report((percent, summary));

                if (percent >= 100)
                {
                    Update(new TorStatus
                    {
                        State = ServiceState.Running,
                        BootstrapPercent = percent,
                        BootstrapSummary = summary,
                        ControlAuthenticated = true,
                        StartedAt = started
                    });
                    _log.Info("tor", DmOM.Core.Localization.L.T("Bootstrap 完成"));
                    return;
                }

                if (DateTimeOffset.Now - started > bootstrapTimeout)
                {
                    throw new TorControlException(DmOM.Core.Localization.L.T("Bootstrap 超时，最后进度 % 。"));
                }

                await Task.Delay(500, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _log.Error("tor", DmOM.Core.Localization.L.T("Tor 启动失败"), ex);
            await CleanupProcessAsync(CancellationToken.None).ConfigureAwait(false);
            Update(new TorStatus { State = ServiceState.Faulted, LastError = ex.Message, BootstrapPercent = _status.BootstrapPercent });
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Update(new TorStatus { State = ServiceState.Stopping, BootstrapPercent = _status.BootstrapPercent });
        try
        {
            if (_control is not null)
            {
                await _control.SignalShutdownAsync(cancellationToken).ConfigureAwait(false);
                _log.Info("tor", DmOM.Core.Localization.L.T("已发送 SIGNAL SHUTDOWN。"));
            }

            if (_process is not null && !_process.HasExited)
            {
                try
                {
                    await _process.WaitForExitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    _log.Warn("tor", DmOM.Core.Localization.L.T("Tor 未在 30 秒内退出，终止自有进程。"));
                    await _process.TerminateAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            Update(new TorStatus { State = ServiceState.Stopped, BootstrapPercent = _status.BootstrapPercent });
        }
        finally
        {
            await CleanupProcessAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public string? ReadHostname(string identityDirectory)
    {
        string path = Path.Combine(identityDirectory, "hostname");
        if (!File.Exists(path)) return null;
        return File.ReadAllText(path).Trim();
    }

    private async Task<TorControlClient> ConnectWithRetryAsync(int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.Now + timeout;
        Exception? last = null;
        while (DateTimeOffset.Now < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_process is { HasExited: true })
            {
                throw new TorControlException(DmOM.Core.Localization.L.T("Tor 进程已退出 (code )."));
            }
            try
            {
                return await TorControlClient.ConnectAsync(_controlHost, port, TimeSpan.FromSeconds(3), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                last = ex;
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }
        }
        throw new TorControlException(DmOM.Core.Localization.L.T("无法连接控制端口 "));
    }

    private async Task CleanupProcessAsync(CancellationToken cancellationToken)
    {
        if (_control is not null)
        {
            await _control.DisposeAsync().ConfigureAwait(false);
            _control = null;
        }
        if (_process is not null)
        {
            if (!_process.HasExited)
            {
                await _process.TerminateAsync(cancellationToken).ConfigureAwait(false);
            }
            await _process.DisposeAsync().ConfigureAwait(false);
            _process = null;
        }
        _lifetime?.Dispose();
        _lifetime = null;
    }

    private void Update(TorStatus status)
    {
        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    private static string TailOf(string text) =>
        Core.Security.SecretRedactor.Redact(text.Length > 600 ? text[^600..] : text).Trim();

    public async ValueTask DisposeAsync()
    {
        await CleanupProcessAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
