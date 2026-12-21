namespace NexusBridge.Abstractions;

public enum LogLevel { Info, Warning, Error }

public sealed record LogEntry(DateTimeOffset Timestamp, LogLevel Level, string Source,
    string Event, string Message, int? ExitCode);

public interface IEventLog
{
    IReadOnlyList<LogEntry> Snapshot();
    void Write(LogLevel level, string source, string eventName, string message, int? exitCode = null);
}
