namespace DmOM.Core.Models;

/// <summary>Snapshot of the Tor process plus its control port state.</summary>
public sealed class TorStatus
{
    public ServiceState State { get; init; } = ServiceState.Stopped;
    public int BootstrapPercent { get; init; }
    public string BootstrapSummary { get; init; } = string.Empty;
    public bool ControlAuthenticated { get; init; }
    public string? Hostname { get; init; }
    public string? LastError { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public TimeSpan Uptime => State == ServiceState.Running ? DateTimeOffset.UtcNow - StartedAt : TimeSpan.Zero;
}

/// <summary>Snapshot of the Caddy process plus an HTTP health probe.</summary>
public sealed class WebServerStatus
{
    public ServiceState State { get; init; } = ServiceState.Stopped;
    public bool Healthy { get; init; }
    public int Port { get; init; }
    public string? LastError { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public TimeSpan Uptime => State == ServiceState.Running ? DateTimeOffset.UtcNow - StartedAt : TimeSpan.Zero;
}

/// <summary>One step of the start/stop pipeline, surfaced to the UI.</summary>
public sealed record StartupStep(string Name, bool Ok, string? Detail);

/// <summary>Full report of a start (or stop) attempt.</summary>
public sealed class StartupReport
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public List<StartupStep> Steps { get; init; } = new();
    public bool WasRolledBack { get; init; }
}

public sealed class PortCheckResult
{
    public required int Port { get; init; }
    public required bool Available { get; init; }
    public string? Detail { get; init; }
}
