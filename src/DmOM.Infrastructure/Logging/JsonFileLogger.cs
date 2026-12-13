using System.Text;
using System.Text.Json;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Security;

namespace DmOM.Infrastructure.Logging;

/// <summary>Structured JSONL logger with redaction, daily rotation and a bounded in-memory tail.</summary>
public sealed class JsonFileLogger : ILogSink
{
    private readonly string _directory;
    private readonly object _gate = new();
    private readonly Queue<LogEntry> _recent = new();
    private const int RecentLimit = 300;

    public JsonFileLogger(string logDirectory)
    {
        _directory = logDirectory;
        Directory.CreateDirectory(_directory);
    }

    public IReadOnlyList<LogEntry> Recent
    {
        get
        {
            lock (_gate)
            {
                return _recent.ToArray().Reverse().ToArray();
            }
        }
    }

    public event EventHandler<LogEntry>? EntryWritten;

    public string CurrentLogFile => Path.Combine(_directory, $"dmom-{DateTime.Now:yyyyMMdd}.jsonl");

    public void Write(string level, string category, string message, Exception? exception = null)
    {
        string safeMessage = SecretRedactor.Redact(message);
        if (exception is not null)
        {
            safeMessage += " | " + SecretRedactor.Redact(exception.GetType().Name + ": " + exception.Message);
        }

        var entry = new LogEntry(DateTimeOffset.Now, level, category, safeMessage);

        lock (_gate)
        {
            _recent.Enqueue(entry);
            while (_recent.Count > RecentLimit)
            {
                _recent.Dequeue();
            }

            try
            {
                var payload = new
                {
                    ts = entry.Timestamp.ToString("O"),
                    level = entry.Level,
                    category = entry.Category,
                    message = entry.Message
                };
                string line = JsonSerializer.Serialize(payload) + Environment.NewLine;
                File.AppendAllText(CurrentLogFile, line, Encoding.UTF8);
            }
            catch (Exception)
            {
                // Logging must never take the app down.
            }
        }

        EntryWritten?.Invoke(this, entry);
    }
}
