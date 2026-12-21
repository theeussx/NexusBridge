using NexusBridge.Abstractions;

namespace NexusBridge.Core;

public sealed record ConnectionSnapshot(ConnectionState State, string Detail, AndroidDevice? Device,
    IReadOnlyList<AndroidDevice> Devices, IReadOnlyList<EngineStatus> Engines);

public sealed class ConnectionSession(IAdbManager adb, IEngineController engines, IEventLog log)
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
        var statuses = _ids.Select(engines.GetStatus).ToArray();
        if (state == ConnectionState.Connecting && device is not null)
        {
            (state, detail) = ResolveEngineState(statuses);
        }

        return new ConnectionSnapshot(state, detail, device, _devices, statuses);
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
        foreach (var id in _ids)
            engines.Start(id, device);
    }, cancellationToken);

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
        adb.Release();
        await StopEnginesAsync();
        if (HasLiveEngines())
        {
            SetState(ConnectionState.Error, "A seleção foi liberada, mas um motor ainda não encerrou.");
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
            if (HasLiveEngines())
                SetState(ConnectionState.Error, "O transporte USB foi perdido e um motor ainda não encerrou.");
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

    private Task StopEnginesAsync() => Task.WhenAll(_ids.Select(engines.StopAsync));
    private bool HasLiveEngines() => _ids.Any(id => engines.GetStatus(id).ProcessId is not null);

    private void SetState(ConnectionState state, string detail)
    {
        _detail = detail;
        _state = state;
    }
}
