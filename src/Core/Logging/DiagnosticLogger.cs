namespace ForagerCraftingAccelerator.Core.Logging;

public enum LogSeverity
{
    Trace = 0,
    Debug = 1,
    Info = 2,
    Warning = 3,
    Error = 4
}

public sealed record LogEntry(
    DateTimeOffset TimestampUtc,
    LogSeverity Severity,
    string Source,
    string Message);

/// <summary>
/// Thread-safe structured logger with bounded in-memory ring buffer for UI display
/// and optional file logging.
/// </summary>
public sealed class DiagnosticLogger : IDisposable
{
    private readonly object _sync = new();
    private readonly Queue<LogEntry> _ringBuffer;
    private readonly int _maxEntries;
    private StreamWriter? _fileWriter;

    public event Action<LogEntry>? EntryAdded;

    public DiagnosticLogger(int maxEntries = 2000)
    {
        _maxEntries = Math.Max(100, maxEntries);
        _ringBuffer = new Queue<LogEntry>(Math.Min(256, _maxEntries));
    }

    public void EnableFileSink(string filePath)
    {
        lock (_sync)
        {
            DisableFileSinkLocked();
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            _fileWriter = new StreamWriter(stream) { AutoFlush = true };
        }
    }

    public void DisableFileSink()
    {
        lock (_sync)
        {
            DisableFileSinkLocked();
        }
    }

    public void Log(LogSeverity severity, string source, string message)
    {
        var entry = new LogEntry(DateTimeOffset.UtcNow, severity, source, message);
        lock (_sync)
        {
            if (_ringBuffer.Count >= _maxEntries)
            {
                _ringBuffer.Dequeue();
            }
            _ringBuffer.Enqueue(entry);

            if (_fileWriter is not null)
            {
                try
                {
                    _fileWriter.WriteLine($"[{entry.TimestampUtc:O}] [{entry.Severity}] [{entry.Source}] {entry.Message}");
                }
                catch (IOException)
                {
                    // Avoid crashing app on file log failure.
                }
            }
        }

        EntryAdded?.Invoke(entry);
    }

    public void Info(string source, string message) => Log(LogSeverity.Info, source, message);
    public void Warning(string source, string message) => Log(LogSeverity.Warning, source, message);
    public void Error(string source, string message) => Log(LogSeverity.Error, source, message);
    public void Debug(string source, string message) => Log(LogSeverity.Debug, source, message);

    public IReadOnlyList<LogEntry> GetSnapshot()
    {
        lock (_sync)
        {
            return _ringBuffer.ToArray();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _ringBuffer.Clear();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            DisableFileSinkLocked();
        }
    }

    private void DisableFileSinkLocked()
    {
        if (_fileWriter is not null)
        {
            try { _fileWriter.Dispose(); } catch { }
            _fileWriter = null;
        }
    }
}
