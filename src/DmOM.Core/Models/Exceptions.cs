namespace DmOM.Core.Models;

public sealed record LogEntry(DateTimeOffset Timestamp, string Level, string Category, string Message);

/// <summary>Thrown for configuration or environment problems with an operator-facing message.</summary>
public class DmOMException : Exception
{
    public DmOMException(string message) : base(message) { }
    public DmOMException(string message, Exception inner) : base(message, inner) { }
}

public sealed class ConfigurationException : DmOMException
{
    public ConfigurationException(string message) : base(message) { }
    public ConfigurationException(string message, Exception inner) : base(message, inner) { }
}

public sealed class IdentityValidationException : DmOMException
{
    public IdentityValidationException(string message) : base(message) { }
}

public sealed class ProcessStartException : DmOMException
{
    public ProcessStartException(string message) : base(message) { }
    public ProcessStartException(string message, Exception inner) : base(message, inner) { }
}

public sealed class PortInUseException : DmOMException
{
    public PortInUseException(int port) : base(DmOM.Core.Localization.L.T("端口 已被占用。")) { }
}

public sealed class TorControlException : DmOMException
{
    public TorControlException(string message) : base(message) { }
    public TorControlException(string message, Exception inner) : base(message, inner) { }
}
