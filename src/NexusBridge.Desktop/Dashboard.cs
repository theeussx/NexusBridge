using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using NexusBridge.Abstractions;
using NexusBridge.Core;

namespace NexusBridge.Desktop;

internal sealed class Dashboard(string logPath) : INotifyPropertyChanged
{
    private ConnectionSnapshot? _snapshot;
    private DeviceItem? _selection;
    private bool _busy;

    public event PropertyChangedEventHandler? PropertyChanged;
    public string LogPath { get; } = logPath;
    public IReadOnlyList<DeviceItem> Devices { get; private set; } = [];
    public IReadOnlyList<string> LogEntries { get; private set; } = [];
    public EngineItem? Display { get; private set; }
    public EngineItem? Camera { get; private set; }
    public EngineItem? Audio { get; private set; }
    public string Detail => _snapshot?.Detail ?? "Preparando o dashboard.";
    public string Status => _snapshot?.State switch
    {
        ConnectionState.Discovering => "Buscando dispositivos",
        ConnectionState.Connecting => "Conectando",
        ConnectionState.Connected => "Conectado",
        ConnectionState.Streaming => "Transmitindo",
        ConnectionState.Degraded => "Conexão parcial",
        ConnectionState.Disconnecting => "Desconectando",
        ConnectionState.Error => "Erro",
        _ => "Desconectado"
    };

    public Brush Accent => BrushFor(_snapshot?.State switch
    {
        ConnectionState.Error => "Error",
        ConnectionState.Degraded => "Warning",
        ConnectionState.Connected or ConnectionState.Streaming => "Accent",
        _ => "Muted"
    });

    public DeviceItem? SelectedDevice
    {
        get => _selection;
        set
        {
            if (Equals(_selection, value))
                return;
            _selection = value;
            Changed();
        }
    }

    public string DeviceDetail => _snapshot?.Device is { } device
        ? device.Name + " · " + device.Serial + " · USB confirmado"
        : SelectedDevice?.Device.Reason ?? "";
    public bool CanDiscover => !_busy;
    public bool CanChoose => !_busy && _snapshot?.Device is null && Devices.Count != 0;
    public bool CanConnect => CanChoose && SelectedDevice?.Device.CanSelect == true;
    public bool CanDisconnect => !_busy && _snapshot is { } snapshot &&
        (snapshot.Device is not null || snapshot.Engines.Any(engine => engine.ProcessId is not null));

    public void SetBusy(bool value)
    {
        _busy = value;
        Changed();
    }

    public bool Update(ConnectionSnapshot snapshot, IReadOnlyList<LogEntry> logs)
    {
        var old = _snapshot;
        _snapshot = snapshot;
        var devicesChanged = !snapshot.Devices.SequenceEqual(old?.Devices ?? []);
        if (devicesChanged)
        {
            var selectedSerial = _selection?.Device.Serial;
            Devices = snapshot.Devices.Select(device => new DeviceItem(device)).ToArray();
            _selection = Devices.FirstOrDefault(item => item.Device.Serial == selectedSerial)
                ?? (Devices.Count == 1 ? Devices[0] : null);
        }

        Display = ToItem(snapshot.Engines.Single(e => e.Id == EngineId.Display), "Display Engine");
        Camera = ToItem(snapshot.Engines.Single(e => e.Id == EngineId.Camera), "Camera Engine");
        Audio = ToItem(snapshot.Engines.Single(e => e.Id == EngineId.Audio), "Audio Engine");

        var entries = logs.Select(entry =>
            $"{entry.Timestamp.ToLocalTime():HH:mm:ss}  {entry.Level,-7}  {entry.Source}  {entry.Message}").ToArray();
        var changedLogs = !entries.SequenceEqual(LogEntries);
        if (changedLogs)
            LogEntries = entries;

        // Refresh bindings as one snapshot, preserving the picker's identity between polls.
        if (devicesChanged)
        {
            var selection = _selection;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Devices)));
            _selection = selection;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDevice)));
        }

        foreach (var property in new[] { nameof(Status), nameof(Detail), nameof(Accent), nameof(Display), nameof(Camera), nameof(Audio) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        if (changedLogs)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LogEntries)));
        Changed();
        return changedLogs;
    }

    private EngineItem ToItem(EngineStatus engine, string name) => new(engine.Id, name, engine.State switch
    {
        EngineState.Unavailable => "Indisponível",
        EngineState.Starting => "Iniciando",
        EngineState.Running => "Em execução",
        EngineState.Verified => "Binário verificado",
        EngineState.Ready => "Pronto",
        EngineState.Streaming => "Transmitindo",
        EngineState.Stopping => "Encerrando",
        EngineState.Failed => "Falha",
        _ => "Parado"
    }, engine.ExitCode is int code ? engine.Detail + " Código de saída " + code + "." : engine.Detail,
        BrushFor(engine.State switch
        {
            EngineState.Failed => "Error",
            EngineState.Unavailable => "Warning",
            EngineState.Ready or EngineState.Streaming or EngineState.Verified => "Accent",
            _ => "Muted"
        }), !_busy && _snapshot?.Device is not null && engine.State is EngineState.Failed or EngineState.Stopped);

    private void Changed()
    {
        foreach (var property in new[] { nameof(SelectedDevice), nameof(DeviceDetail), nameof(CanDiscover),
                     nameof(CanChoose), nameof(CanConnect), nameof(CanDisconnect) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }

    private static Brush BrushFor(string key) => (Brush)Application.Current.FindResource(key);

    public sealed record DeviceItem(AndroidDevice Device)
    {
        public string Label => Device.Name + " · " + (Device.Serial.Length == 0 ? "sem serial" : Device.Serial) +
            (Device.CanSelect ? "" : " · " + Device.Reason);
    }

    public sealed record EngineItem(EngineId Id, string Name, string Status, string Detail, Brush Accent, bool CanRetry)
    {
        public string RetryLabel => "Tentar " + Name + " novamente";
    }
}
