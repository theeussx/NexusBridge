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
    public bool AudioEnabled { get; set; } = true;
    public int Gain { get; set; } = 100;
    public bool CanStartCamera => CanStart(EngineId.Camera);
    public bool CanStartMicrophone => CanStart(EngineId.Audio);
    public bool CanStopCamera => !_busy && _snapshot?.Capture?.Camera.Requested == true && _snapshot.Device is not null;
    public bool CanStopMicrophone => !_busy && _snapshot?.Capture?.Microphone.Requested == true && _snapshot.Device is not null;
    public string ScrcpyStatus => _snapshot?.Capture switch
    {
        { CleanupPending: true } => "Limpeza da sessão scrcpy pendente",
        { ScrcpyAttached: true } => "Sockets scrcpy conectados",
        { Selection.Any: true } => "Preparando sessão scrcpy",
        _ => "Sessão scrcpy parada"
    };
    public string CameraDetail
    {
        get
        {
            if (_snapshot?.Capture?.Camera is not { } camera) return "";
            var sink = camera.EndpointReady ? "Filtro DirectShow aberto" : "Filtro DirectShow sem saída ativa";
            var format = camera.Width is int w && camera.Height is int h
                ? $" · {w} × {h}" + (camera.Fps is double fps ? $" · {fps:F1} FPS" : "") : "";
            var receiving = camera.ConsumerAttached == true ? " · Consumidor DirectShow detectado" : "";
            return $"{CaptureLabel(camera)} · {sink}{format}{receiving}";
        }
    }
    public string MicrophoneDetail => _snapshot?.Capture?.Microphone is { } mic
        ? CaptureLabel(mic) + (mic.EndpointReady ? " · CABLE Input aberto" : " · CABLE Input sem saída ativa") +
            (mic.Limiting ? " · Limitador ativo" : "")
        : "";
    public double MicrophoneLevel => _snapshot?.Capture?.Microphone.Level ?? 0;
    public string? PairingCode => _snapshot?.Display?.PairingCode;
    public Visibility PairingVisibility => PairingCode is null ? Visibility.Collapsed : Visibility.Visible;
    public bool CanAnswerPairing => !_busy && PairingCode is not null;
    public bool CanStartDisplay => !_busy && _snapshot?.Device is not null &&
        _snapshot.Display?.Engine is { State: EngineState.Stopped, ProcessId: null };
    public bool CanRetryDisplay => !_busy && _snapshot?.Device is not null &&
        _snapshot.Display?.Engine is { State: EngineState.Failed, ProcessId: null };
    public bool CanStopDisplay => !_busy && _snapshot?.Display is { } display &&
        (display.Engine.ProcessId is not null || display.CleanupPending || display.VirtualMonitorCleanupPending ||
         display.Engine.State is EngineState.Starting or EngineState.Connecting or EngineState.Streaming);
    public bool CanSetAudio => CanStartDisplay || CanRetryDisplay || (!_busy && _snapshot?.Device is null);
    public string ClientStatus => _snapshot?.Display?.Client switch
    {
        AndroidClientState.Connecting => "Conectando ao serviço na porta 47820.",
        AndroidClientState.Pairing => "Aguardando comparação do código de pareamento.",
        AndroidClientState.Negotiating => "Socket conectado. Aguardando confirmação do cliente.",
        AndroidClientState.Responding => "Cliente Android respondeu. Aguardando configuração do vídeo.",
        AndroidClientState.Confirmed => "Cliente Android respondeu. O motor configurou o vídeo.",
        _ => "Abra o Nexus Bridge ou o Use That Screen no Android."
    };
    public string ForwardStatus => _snapshot?.Display switch
    {
        { CleanupPending: true } => "Limpeza pendente",
        { ForwardActive: true } => "Encaminhamento USB ativo",
        _ => "Sem encaminhamento USB"
    };
    public string ViewStatus => _snapshot?.Display switch
    {
        { VirtualMonitorCleanupPending: true } => "Limpeza do monitor virtual pendente. Use Parar tela para tentar novamente.",
        { Stream: { } stream } => (stream.Mode switch
        {
            DisplayMode.Mirroring => "Espelhamento",
            DisplayMode.VirtualMonitor => "Monitor virtual",
            _ => "Modo não confirmado"
        }) + $" · {stream.Width} × {stream.Height} · {stream.RefreshRate} Hz configurados" +
            (stream.AudioNegotiated ? " · Áudio negociado" : " · Áudio fora do fluxo"),
        { VirtualMonitorEnumerated: true } => "Monitor virtual reconhecido pelo motor. Aguardando transmissão.",
        { ManageVirtualMonitor: true, VirtualMonitorEnumerated: false, VirtualDriverInstalled: true } =>
            "O Nexus reativa a saída virtual dedicada ao iniciar a próxima sessão com a opção marcada.",
        { VirtualMonitorEnumerated: false, VirtualDriverInstalled: true } =>
            "Pacote VDD presente. O motor não encontrou um monitor virtual ativo.",
        { VirtualMonitorEnumerated: false } => "Sem monitor virtual reconhecido pelo motor.",
        _ => "Modo de tela a confirmar."
    };
    public string Detail => _snapshot?.Detail ?? "Preparando o dashboard.";
    public string Status => _snapshot?.State switch
    {
        ConnectionState.Discovering => "Buscando dispositivos",
        ConnectionState.Connecting => "Conectando",
        ConnectionState.Connected => "Android USB conectado",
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
        (snapshot.Device is not null || snapshot.Display?.CleanupPending == true || snapshot.Capture?.CleanupPending == true ||
         snapshot.Engines.Any(engine => engine.ProcessId is not null));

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
        Audio = ToItem(snapshot.Engines.Single(e => e.Id == EngineId.Audio), "Microfone Android");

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

    private static EngineItem ToItem(EngineStatus engine, string name) => new(name, engine.State switch
    {
        EngineState.Unavailable => "Indisponível",
        EngineState.Starting => "Iniciando",
        EngineState.Connecting => "Conectando",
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
        }));

    private void Changed()
    {
        foreach (var property in new[] { nameof(SelectedDevice), nameof(DeviceDetail), nameof(CanDiscover),
                     nameof(CanChoose), nameof(CanConnect), nameof(CanDisconnect), nameof(CanStartDisplay),
                     nameof(CanStopDisplay), nameof(CanRetryDisplay), nameof(CanSetAudio), nameof(ClientStatus),
                     nameof(ForwardStatus), nameof(ViewStatus), nameof(PairingCode), nameof(PairingVisibility),
                     nameof(CanAnswerPairing), nameof(CanStartCamera), nameof(CanStartMicrophone), nameof(CanStopCamera),
                     nameof(CanStopMicrophone), nameof(ScrcpyStatus), nameof(CameraDetail), nameof(MicrophoneDetail),
                     nameof(MicrophoneLevel) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }

    private static Brush BrushFor(string key) => (Brush)Application.Current.FindResource(key);

    private bool CanStart(EngineId id) => !_busy && _snapshot?.Device is not null &&
        _snapshot.Capture is { } capture && !capture.Selection.Includes(id);

    private static string CaptureLabel(PeripheralStatus status) => status.Engine.State == EngineState.Streaming
        ? "Captura Android confirmada"
        : status.Capturing ? "Fluxo Android aberto" : "Captura Android sem confirmação";

    public sealed record DeviceItem(AndroidDevice Device)
    {
        public string Label => Device.Name + " · " + (Device.Serial.Length == 0 ? "sem serial" : Device.Serial) +
            (Device.CanSelect ? "" : " · " + Device.Reason);
    }

    public sealed record EngineItem(string Name, string Status, string Detail, Brush Accent);
}
