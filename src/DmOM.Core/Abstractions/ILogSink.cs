namespace DmOM.Core.Abstractions;

/// <summary>Structured log sink. Implementations must redact secrets before persisting.</summary>
public interface ILogSink
{
    IReadOnlyList<Models.LogEntry> Recent { get; }
    event EventHandler<Models.LogEntry>? EntryWritten;
    void Write(string level, string category, string message, Exception? exception = null);
}

public static class LogSinkExtensions
{
    public static void Info(this ILogSink sink, string category, string message) => sink.Write("INFO", category, message);
    public static void Warn(this ILogSink sink, string category, string message) => sink.Write("WARN", category, message);
    public static void Error(this ILogSink sink, string category, string message, Exception? ex = null) => sink.Write("ERROR", category, message, ex);
}
