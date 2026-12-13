using System.Net.Http;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Security;

namespace DmOM.Infrastructure.Web;

/// <summary>Owns exactly one Caddy child process. Admin API is disabled in the generated Caddyfile.</summary>
public sealed class CaddyManager : IWebServerManager, IAsyncDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private readonly IProcessLauncher _launcher;
    private readonly ILogSink _log;
    private IProcessHandle? _process;
    private WebServerStatus _status = new();

    public CaddyManager(IProcessLauncher launcher, ILogSink log)
    {
        _launcher = launcher;
        _log = log;
    }

    public WebServerStatus Status => _status;

    public event EventHandler<WebServerStatus>? StatusChanged;

    public async Task StartAsync(string caddyExecutablePath, string caddyfilePath, string workingDirectory, Uri healthUri,
        TimeSpan healthTimeout, CancellationToken cancellationToken)
    {
        if (_process is { HasExited: false })
        {
            throw new ProcessStartException(DmOM.Core.Localization.L.T("Caddy 已在运行。"));
        }

        Update(new WebServerStatus { State = ServiceState.Starting, Port = healthUri.Port });

        var spec = new ProcessSpec(
            caddyExecutablePath,
            new[] { "run", "--config", caddyfilePath, "--adapter", "caddyfile" },
            workingDirectory);

        _process = _launcher.Start(spec,
            line => { if (!string.IsNullOrWhiteSpace(line)) _log.Info("caddy.out", line); },
            line => { if (!string.IsNullOrWhiteSpace(line)) _log.Warn("caddy.err", line); });
        _log.Info("caddy", DmOM.Core.Localization.L.T("Caddy 启动, PID"));

        DateTimeOffset started = DateTimeOffset.Now;
        while (DateTimeOffset.Now - started < healthTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_process.HasExited)
            {
                string tail = SecretRedactor.Redact(_process.StandardErrorTail);
                Update(new WebServerStatus { State = ServiceState.Faulted, LastError = DmOM.Core.Localization.L.T("Caddy 提前退出 (code ).") });
                throw new ProcessStartException(DmOM.Core.Localization.L.T("Caddy 启动后退出 (code )."));
            }

            if (await ProbeHealthAsync(healthUri, TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false))
            {
                Update(new WebServerStatus
                {
                    State = ServiceState.Running,
                    Healthy = true,
                    Port = healthUri.Port,
                    StartedAt = started
                });
                _log.Info("caddy", DmOM.Core.Localization.L.T("本地 HTTP 健康检查通过"));
                return;
            }

            await Task.Delay(300, cancellationToken).ConfigureAwait(false);
        }

        Update(new WebServerStatus { State = ServiceState.Faulted, LastError = DmOM.Core.Localization.L.T("Caddy 健康检查超时。"), Port = healthUri.Port });
        throw new ProcessStartException(DmOM.Core.Localization.L.T("Caddy 健康检查超时。"));
    }

    public async Task<bool> ProbeHealthAsync(Uri healthUri, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            using var response = await Http.GetAsync(healthUri, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                .ConfigureAwait(false);
            return (int)response.StatusCode is >= 200 and < 500;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Update(new WebServerStatus { State = ServiceState.Stopping, Port = _status.Port, Healthy = false });
        try
        {
            if (_process is not null && !_process.HasExited)
            {
                // Caddy admin API is disabled, so terminating our own child is the supported stop.
                await _process.TerminateAsync(cancellationToken).ConfigureAwait(false);
            }
            Update(new WebServerStatus { State = ServiceState.Stopped, Port = _status.Port });
        }
        finally
        {
            if (_process is not null)
            {
                await _process.DisposeAsync().ConfigureAwait(false);
                _process = null;
            }
        }
    }

    private void Update(WebServerStatus status)
    {
        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    public async ValueTask DisposeAsync()
    {
        if (_process is not null)
        {
            await _process.DisposeAsync().ConfigureAwait(false);
            _process = null;
        }
    }
}
