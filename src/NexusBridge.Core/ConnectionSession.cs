using NexusBridge.Abstractions;

namespace NexusBridge.Core;

public sealed record ConnectionSnapshot(ConnectionState State, string Detail, AndroidDevice? Device,
    IReadOnlyList<AndroidDevice> Devices, IReadOnlyList<EngineStatus> Engines, DisplaySessionStatus? Display = null,
    CaptureSnapshot? Capture = null);

public sealed class ConnectionSession(IAdbManager adb, IEngineController engines, IEventLog log,
    IDisplaySession? display = null, ICaptureSession? capture = null)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly EngineId[] _ids = Enum.GetValues<EngineId>();
    private volatile IReadOnlyList<AndroidDevice> _devices = [];
    private volatile bool _monitor;
    private volatile ConnectionState _state = ConnectionState.Disconnected;
    private volatile string _detail = "Selecione Detectar USB para iniciar a busca.";

    public ConnectionSnapshot Snapshot()
    {
        var state = _state;
        var detail = _detail;
        var device = adb.ActiveDevice;
        var displayStatus = display?.Status;
        var captureStatus = capture?.Status;
        var statuses = _ids.Select(id => id switch
        {
            EngineId.Display when displayStatus is not null => displayStatus.Engine,
            EngineId.Camera when captureStatus is not null => captureStatus.Camera.Engine,
            EngineId.Audio when captureStatus is not null => captureStatus.Microphone.Engine,
            _ => engines.GetStatus(id)
        }).ToArray();
        if (state == ConnectionState.Connecting && device is not null)
        {
            (state, detail) = displayStatus is null
                ? ResolveEngineState(statuses)
                : ResolveDisplayState(displayStatus);
            if (captureStatus is not null)
                (state, detail) = ResolveCaptureState(state, detail, captureStatus);
        }

        return new ConnectionSnapshot(state, detail, device, _devices, statuses, displayStatus, captureStatus);
    }

    public Task DiscoverAsync(CancellationToken cancellationToken = default) => ExecuteAsync(async () =>
    {
        if (adb.ActiveDevice is null)
            SetState(ConnectionState.Discovering, "Verificando o servidor ADB e os dispositivos USB.");
        await adb.InitializeAsync(cancellationToken);
        _monitor = true;
        await RefreshCoreAsync(cancellationToken);
    }, cancellationToken);

    public Task ConnectAsync(string serial, CancellationToken cancellationToken = default) => ExecuteAsync(async () =>
    {
        if (adb.ActiveDevice is not null)
            throw new InvalidOperationException("Desconecte a sessão atual antes de trocar de dispositivo.");
        if (HasLiveEngines())
            throw new InvalidOperationException("Finalize os processos da sessão anterior antes de conectar.");
        SetState(ConnectionState.Connecting, "Confirmando o transporte selecionado.");
        var device = await adb.SelectAsync(serial, cancellationToken);
        if (display is null && capture is null)
            foreach (var id in _ids)
                engines.Start(id, device);
    }, cancellationToken);

    public Task StartDisplayAsync(bool audio, CancellationToken cancellationToken = default,
        DisplayCodec codec = DisplayCodec.Automatic, bool matchVirtualResolution = false,
        bool manageVirtualMonitor = false) => ExecuteAsync(async () =>
    {
        if (display is null || adb.ActiveDevice is not { } selected)
            throw new InvalidOperationException("Selecione e conecte um Android por USB.");
        if (display.Status.Engine.State is not (EngineState.Stopped or EngineState.Failed))
            return;
        await RefreshCoreAsync(cancellationToken);
        if (adb.ActiveDevice is { } current && current.Serial == selected.Serial && current.TransportId == selected.TransportId)
            display.Start(current, audio, codec, matchVirtualResolution, manageVirtualMonitor);
    }, cancellationToken);

    public Task StopDisplayAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync(() => display?.StopAsync() ?? Task.CompletedTask, cancellationToken);

    public bool UsesSavedIdleMonitorConfiguration => display?.UsesSavedIdleMonitorConfiguration == true;

    public async Task ConfigureIdleVirtualMonitorAsync(bool detach, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (display is null)
                throw new InvalidOperationException("Motor de tela indisponível.");
            await display.ConfigureIdleVirtualMonitorAsync(detach, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task ChangeCaptureAsync(EngineId engine, bool start, CameraFacing facing, int gain,
        CancellationToken token = default) => ExecuteAsync(async () =>
    {
        if (capture is null || adb.ActiveDevice is not { } selected)
            return;
        if (start)
            await RefreshCoreAsync(token);
        if (adb.ActiveDevice is not { } current || current.TransportId != selected.TransportId || current.Serial != selected.Serial)
            return;
        try { await capture.ChangeAsync(current, engine, start, facing, gain, token); }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            log.Write(LogLevel.Error, engine.ToString(), "capture_command_failed", error.Message);
        }
    }, token);

    public Task SetMicrophoneGainAsync(int gain, CancellationToken token = default) =>
        capture?.SetGainAsync(gain, token) ?? Task.CompletedTask;

    public Task ConfirmPairingAsync(string code, bool matches, CancellationToken cancellationToken = default) =>
        display?.ConfirmPairingAsync(code, matches, cancellationToken) ?? Task.CompletedTask;

    public async Task MonitorAsync(CancellationToken cancellationToken = default)
    {
        if (!_monitor || !await _gate.WaitAsync(0, cancellationToken))
            return;

        try
        {
            if (_monitor)
                await RefreshCoreAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await FailAsync(exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RetryAsync(EngineId id, CancellationToken cancellationToken = default)
    {
        if (display is not null)
        {
            if (id == EngineId.Display)
            {
                var options = display.Status;
                await StartDisplayAsync(options.AudioRequested, cancellationToken, options.Codec,
                    options.MatchVirtualResolution, options.ManageVirtualMonitor);
            }
            return;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var device = adb.ActiveDevice;
            if (device is null || engines.GetStatus(id).State is not (EngineState.Failed or EngineState.Stopped))
                return;
            try
            {
                engines.Start(id, device);
            }
            catch (Exception exception)
            {
                log.Write(LogLevel.Error, id.ToString(), "retry_failed", exception.Message);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default) => ExecuteAsync(async () =>
    {
        SetState(ConnectionState.Disconnecting, "Encerrando os processos da sessão.");
        await StopEnginesAsync();
        adb.Release();
        if (HasLiveEngines())
        {
            SetState(ConnectionState.Error, "A seleção foi liberada, mas um motor ainda não encerrou.");
        }
        else if (display?.Status.VirtualMonitorCleanupPending == true)
        {
            SetState(ConnectionState.Error, "Processo encerrado. A limpeza do monitor virtual ainda está pendente.");
        }
        else if (display?.Status.CleanupPending == true || capture?.Status.CleanupPending == true)
        {
            SetState(ConnectionState.Error, "Processo encerrado. A limpeza do encaminhamento USB ainda está pendente.");
        }
        else
        {
            SetState(ConnectionState.Disconnected, "Sessão encerrada.");
            log.Write(LogLevel.Info, "Sessão", "disconnected", _detail);
        }
    }, cancellationToken);

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var hadDevice = adb.ActiveDevice is not null;
        _devices = await adb.DiscoverAsync(cancellationToken);
        if (hadDevice && adb.ActiveDevice is null)
        {
            SetState(ConnectionState.Disconnecting, "O transporte USB foi perdido.");
            await StopEnginesAsync();
            if (HasLiveEngines() || display?.Status is { CleanupPending: true } or { VirtualMonitorCleanupPending: true }
                || capture?.Status.CleanupPending == true)
                SetState(ConnectionState.Error, "O USB foi perdido e a limpeza da sessão ainda está pendente.");
            else
                SetState(ConnectionState.Disconnected, "Dispositivo desconectado. Selecione um transporte USB para reconectar.");
        }
        else if (_state is ConnectionState.Discovering or ConnectionState.Error)
        {
            SetState(ConnectionState.Disconnected, _devices.Count == 0
                ? "Nenhum dispositivo USB identificado pelo ADB."
                : "Selecione um dispositivo USB autorizado.");
        }
        else if (_state == ConnectionState.Disconnected && _devices.Count > 0 &&
            _detail == "Nenhum dispositivo USB identificado pelo ADB.")
        {
            SetState(ConnectionState.Disconnected, "Selecione um dispositivo USB autorizado.");
        }
    }

    public static (ConnectionState State, string Detail) ResolveEngineState(IReadOnlyList<EngineStatus> statuses)
    {
        if (statuses.Any(s => s.State is EngineState.Unavailable or EngineState.Failed))
            return (ConnectionState.Degraded, "USB confirmado. Há motores indisponíveis ou limitados à verificação.");

        if (statuses.Count > 0 && statuses.All(s => s.State is EngineState.Ready or EngineState.Streaming))
            return statuses.Any(s => s.State == EngineState.Streaming)
                ? (ConnectionState.Streaming, "Os motores confirmaram uma transmissão.")
                : (ConnectionState.Connected, "Os motores confirmaram prontidão.");

        return statuses.Any(s => s.State is EngineState.Starting or EngineState.Running or EngineState.Stopping)
            ? (ConnectionState.Connecting, "Aguardando confirmação dos motores.")
            : (ConnectionState.Degraded, "USB confirmado. Os motores ainda não confirmaram prontidão.");
    }

    private static (ConnectionState State, string Detail) ResolveDisplayState(DisplaySessionStatus status) =>
        status.Engine.State switch
        {
            EngineState.Streaming => (ConnectionState.Streaming, "USB confirmado. O motor configurou a transmissão de tela."),
            EngineState.Failed => (ConnectionState.Degraded, status.Engine.Detail),
            EngineState.Stopping => (ConnectionState.Disconnecting, status.Engine.Detail),
            EngineState.Starting or EngineState.Connecting => (ConnectionState.Connecting, status.Engine.Detail),
            _ => (ConnectionState.Connected, "USB confirmado. Abra o cliente Android e inicie a tela.")
        };

    private static (ConnectionState State, string Detail) ResolveCaptureState(ConnectionState state, string detail,
        CaptureSnapshot capture)
    {
        var peripherals = new[] { capture.Camera, capture.Microphone };
        if (capture.CleanupPending || peripherals.Any(p => p.Requested && p.Engine.State is EngineState.Failed or EngineState.Unavailable))
            return (ConnectionState.Degraded, "USB confirmado. Consulte o diagnóstico dos motores.");
        if (state is ConnectionState.Connected or ConnectionState.Connecting or ConnectionState.Disconnecting &&
            peripherals.Any(p => p.Engine.State == EngineState.Streaming))
            return (ConnectionState.Streaming, "USB confirmado. Um periférico publicou mídia no Windows.");
        if (state == ConnectionState.Connected && peripherals.Any(p => p.Engine.State is EngineState.Starting or EngineState.Ready))
            return (ConnectionState.Connecting, "USB confirmado. Aguardando mídia da captura Android.");
        return (state, detail);
    }

    private async Task ExecuteAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await FailAsync(exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task FailAsync(Exception exception)
    {
        _monitor = false;
        _devices = [];
        adb.Release();
        SetState(ConnectionState.Error, exception.Message);
        log.Write(LogLevel.Error, "Sessão", "operation_failed", exception.Message);
        await StopEnginesAsync();
    }

    private Task StopEnginesAsync() => capture is not null
        ? Task.WhenAll(display?.StopAsync() ?? Task.CompletedTask, capture.StopAsync())
        : display?.StopAsync() ?? Task.WhenAll(_ids.Select(engines.StopAsync));
    private bool HasLiveEngines() => display is not null || capture is not null
        ? display?.Status.Engine.ProcessId is not null || capture?.Status.Camera.Engine.ProcessId is not null ||
          capture?.Status.Microphone.Engine.ProcessId is not null
        : _ids.Any(id => engines.GetStatus(id).ProcessId is not null);

    private void SetState(ConnectionState state, string detail)
    {
        _detail = detail;
        _state = state;
    }
}
