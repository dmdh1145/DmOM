using System.Diagnostics;
using DmOM.Core.Models;

namespace DmOM.Core.Abstractions;

public sealed record ProcessSpec(
    string ExecutablePath,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string>? Environment = null);

/// <summary>A child process DmOM itself started. Only handles obtained here may be terminated.</summary>
public interface IProcessHandle : IAsyncDisposable
{
    int Id { get; }
    bool HasExited { get; }
    int? ExitCode { get; }
    DateTimeOffset StartedAt { get; }
    string ExecutablePath { get; }
    string StandardOutputTail { get; }
    string StandardErrorTail { get; }
    Task WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken);
    Task TerminateAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Launches and tracks child processes. DmOM only ever touches processes it created;
/// killing by image name or PID of foreign processes is intentionally absent.
/// </summary>
public interface IProcessLauncher
{
    IReadOnlyList<IProcessHandle> Owned { get; }
    IProcessHandle Start(ProcessSpec spec, Action<string>? onStdout = null, Action<string>? onStderr = null);
    bool TryGetOwned(int processId, out IProcessHandle? handle);
}

public interface IPortChecker
{
    PortCheckResult Check(int port);
}

public interface IIdentityVerifier
{
    /// <summary>Reads and cryptographically verifies an on-disk v3 identity without exposing key bytes.</summary>
    IdentityInfo Verify(string identityDirectory);
}

public interface ISettingsStore
{
    string SettingsPath { get; }
    AppSettings Load();
    void Save(AppSettings settings);
}

public interface ITorManager
{
    TorStatus Status { get; }
    event EventHandler<TorStatus>? StatusChanged;
    Task StartAsync(string torExecutablePath, string torrcPath, string workingDirectory, int controlPort,
        TimeSpan bootstrapTimeout, IProgress<(int Percent, string Summary)>? progress, CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
    string? ReadHostname(string identityDirectory);
}

public interface IWebServerManager
{
    WebServerStatus Status { get; }
    event EventHandler<WebServerStatus>? StatusChanged;
    Task StartAsync(string caddyExecutablePath, string caddyfilePath, string workingDirectory, Uri healthUri,
        TimeSpan healthTimeout, CancellationToken cancellationToken);
    Task<bool> ProbeHealthAsync(Uri healthUri, TimeSpan timeout, CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
