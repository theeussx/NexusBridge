using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed class StructuredLog(string? path) : IEventLog
{
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Lock _sync = new();
    private readonly Queue<LogEntry> _entries = new();
    private bool _fileFailureReported;

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_sync)
            return _entries.ToArray();
    }

    public void Write(LogLevel level, string source, string eventName, string message, int? exitCode = null)
    {
        var entry = new LogEntry(DateTimeOffset.UtcNow, level, source, eventName,
            message.Length > 4096 ? message[..4096] + "…" : message, exitCode);

        lock (_sync)
        {
            _entries.Enqueue(entry);
            if (_entries.Count > 250)
                _entries.Dequeue();

            if (path is null)
                return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length >= 2 * 1024 * 1024)
                    File.Move(path, path + ".1", overwrite: true);
                File.AppendAllText(path, JsonSerializer.Serialize(entry, Format) + System.Environment.NewLine);
                _fileFailureReported = false;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (!_fileFailureReported)
                {
                    _fileFailureReported = true;
                    _entries.Enqueue(new LogEntry(DateTimeOffset.UtcNow, LogLevel.Error, "Logs", "file_unavailable",
                        "Gravação do log indisponível: " + exception.Message, null));
                }
            }
        }
    }
}
