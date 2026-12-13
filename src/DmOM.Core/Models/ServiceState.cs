namespace DmOM.Core.Models;

/// <summary>Lifecycle state of a managed component (Tor or Caddy).</summary>
public enum ServiceState
{
    Stopped = 0,
    Starting = 1,
    Running = 2,
    Stopping = 3,
    Faulted = 4
}
