using System.Text.Json;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed class CaptureSession(ProcessSupervisor supervisor, IScrcpySessionBroker broker, IEventLog log,
    string? executable, string cameraDll, Func<string, bool> cameraRegistered) : ICaptureSession
{
    private const string Worker = "Captura Android";
    private readonly object _sync = new();
    private readonly SemaphoreSlim _operations = new(1, 1);
    private CaptureSnapshot _status = new(new(),
        Idle(EngineId.Camera, executable), Idle(EngineId.Audio, executable));
    private Run? _run;

    private sealed class Run(CaptureSelection selection)
    {
        public CaptureSelection Selection { get; } = selection;
        public CancellationTokenSource Cancel { get; } = new();
        public Task Done { get; set; } = Task.CompletedTask;
    }

    public CaptureSnapshot Status { get { lock (_sync) return _status; } }

    public async Task ChangeAsync(AndroidDevice device, EngineId engine, bool start, CameraFacing facing, int gain,
        CancellationToken token)
    {
        if (engine is not (EngineId.Camera or EngineId.Audio) || gain is < 0 or > 200 ||
            facing is not (CameraFacing.Back or CameraFacing.Front))
            throw new ArgumentOutOfRangeException(nameof(engine));
        await _operations.WaitAsync(token);
        try
        {
            if (start && await CheckStartAsync(device, engine, token) is { } unavailable)
            {
                lock (_sync)
                    Set(engine, new PeripheralStatus(new EngineStatus(engine, EngineState.Unavailable, unavailable), Requested: true));
                log.Write(LogLevel.Warning, engine.ToString(), "capture_endpoint_unavailable", unavailable);
                return;
            }
            var old = Status.Selection;
            var next = engine == EngineId.Camera
                ? old with { Camera = start ? facing : null, Gain = gain }
                : old with { Microphone = start, Gain = gain };
            if (next == old)
            {
                if (!start)
                    lock (_sync) Set(engine, Idle(engine, executable));
                return;
            }
            await StopCoreAsync();
            token.ThrowIfCancellationRequested();
            if (!next.Any) return;
            if (supervisor.GetStatus(Worker).Pid is not null)
            {
                lock (_sync)
                    Set(engine, new PeripheralStatus(new EngineStatus(engine, EngineState.Failed,
                        "O processo de captura anterior ainda está encerrando."), Requested: true));
                return;
            }
            lock (_sync)
            {
                var run = new Run(next);
                _run = run;
                _status = new CaptureSnapshot(next, Opening(EngineId.Camera, next), Opening(EngineId.Audio, next),
                    CleanupPending: _status.CleanupPending);
                run.Done = Task.Run(() => RunAsync(run, device));
            }
        }
        finally { _operations.Release(); }
    }

    public async Task SetGainAsync(int gain, CancellationToken token)
    {
        if (gain is < 0 or > 200) return;
        lock (_sync) _status = _status with { Selection = _status.Selection with { Gain = gain } };
        try { await supervisor.SetCaptureGainAsync(Worker, gain, token); }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
        {
            log.Write(LogLevel.Warning, "Audio", "mic_gain_pending", "O ganho será aplicado ao iniciar o próximo fluxo.");
        }
    }

    public async Task StopAsync()
    {
        await _operations.WaitAsync();
        try { await StopCoreAsync(); }
        finally { _operations.Release(); }
    }

    private async Task StopCoreAsync()
    {
        Run? run;
        lock (_sync)
        {
            run = _run;
            if (run is not null)
            {
                run.Cancel.Cancel();
                foreach (var engine in Sensors)
                    if (run.Selection.Includes(engine))
                        Set(engine, Get(engine) with { Engine = new EngineStatus(engine, EngineState.Stopping, "Encerrando captura Android.") });
            }
        }
        if (run is not null)
            await run.Done;
        else
            await supervisor.StopAsync(Worker);

        var clean = await broker.ReleaseAsync(null);
        var process = supervisor.GetStatus(Worker);
        lock (_sync)
        {
            if (process.Pid is null)
                _status = new CaptureSnapshot(new CaptureSelection(Gain: _status.Selection.Gain), Idle(EngineId.Camera, executable),
                    Idle(EngineId.Audio, executable), CleanupPending: !clean);
            else
                _status = _status with { CleanupPending = true };
        }
    }

    private async Task RunAsync(Run run, AndroidDevice device)
    {
        var token = run.Cancel.Token;
        ScrcpySessionLease? lease = null;
        var detail = "O processo de captura encerrou inesperadamente.";
        try
        {
            lease = await broker.OpenAsync(device, run.Selection, token);
            token.ThrowIfCancellationRequested();
            var gain = Status.Selection.Gain;
            var completion = supervisor.Start(Worker, new ProcessPlan(executable!,
                ["run", lease.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    run.Selection.Camera is null ? "off" : "camera", run.Selection.Microphone ? "microphone" : "off",
                    cameraDll, gain.ToString(System.Globalization.CultureInfo.InvariantCulture)],
                ProcessKind.Worker, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(4),
                WorkerOutput: line => OnWorkerEvent(run, line)));
            var ended = await Task.WhenAny(completion, lease.Process.Exit).WaitAsync(token);
            detail = ended == completion ? (await completion).Detail :
                $"O servidor scrcpy no Android encerrou (código {await lease.Process.Exit}).";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (OperationCanceledException) { detail = "O ADB excedeu o prazo ao preparar a sessão scrcpy."; }
        catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException or
                                      UnauthorizedAccessException or System.Net.Sockets.SocketException or System.ComponentModel.Win32Exception)
        {
            detail = error.Message;
        }
        finally
        {
            await supervisor.StopAsync(Worker);
            var clean = await broker.ReleaseAsync(lease);
            var child = supervisor.GetStatus(Worker);
            if (!token.IsCancellationRequested)
                log.Write(LogLevel.Warning, Worker, "capture_ended", detail);
            lock (_sync)
            {
                foreach (var engine in Sensors)
                {
                    if (!run.Selection.Includes(engine)) continue;
                    var old = Get(engine);
                    Set(engine, token.IsCancellationRequested && child.Pid is null ? Idle(engine, executable) :
                        new PeripheralStatus(new EngineStatus(engine, EngineState.Failed,
                            child.Pid is not null ? child.Detail :
                                old.Engine.State == EngineState.Failed ? old.Engine.Detail : detail,
                            child.ExitCode, child.Pid), Requested: true));
                }
                _status = _status with
                {
                    ScrcpyAttached = false, CleanupPending = !clean || child.Pid is not null,
                    Selection = new CaptureSelection(Gain: _status.Selection.Gain)
                };
                _run = null;
                run.Cancel.Dispose();
            }
        }
    }

    private async Task<string?> CheckEndpointAsync(EngineId engine, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(executable) || !Path.IsPathFullyQualified(executable) || !File.Exists(executable))
            return "Configure NEXUSBRIDGE_CAPTURE_WORKER com o worker Rust.";
        if (engine == EngineId.Camera)
        {
            try { return cameraRegistered(cameraDll) ? null : "Registre explicitamente o filtro x64 Nexus Bridge Camera."; }
            catch (Exception error) when (error is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                return "O registro DirectShow do filtro Nexus não pôde ser consultado.";
            }
        }
        var available = false;
        var result = await supervisor.Start("Inventário VB-CABLE", new ProcessPlan(executable, ["probe"], ProcessKind.Probe,
            TimeSpan.FromSeconds(6), TimeSpan.Zero, LogProbeOutput: false,
            ProbeOutput: line => available |= line == "{\"event\":\"inventory\",\"microphone\":true}")).WaitAsync(token);
        return result.State == EngineState.Verified && available ? null :
            "VB-CABLE indisponível. Verifique CABLE Input (reprodução) e CABLE Output (gravação).";
    }

    private async Task<string?> CheckStartAsync(AndroidDevice device, EngineId engine, CancellationToken token)
    {
        if (await CheckEndpointAsync(engine, token) is { } reason)
            return reason;
        try
        {
            await broker.VerifySupportAsync(device, engine, token);
            return null;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return "O ADB não confirmou a API Android a tempo.";
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException or
                                      System.Net.Sockets.SocketException or System.ComponentModel.Win32Exception)
        {
            return error.Message;
        }
    }

    private bool OnWorkerEvent(Run run, string line)
    {
        if (line.Length is 0 or > 1024 || line[0] != '{') return false;
        try
        {
            using var json = JsonDocument.Parse(line);
            var row = json.RootElement;
            if (row.ValueKind != JsonValueKind.Object) return true;
            lock (_sync)
            {
                if (_run != run || run.Cancel.IsCancellationRequested) return true;
                if (Text(row, "state") == "ready")
                {
                    _status = _status with { ScrcpyAttached = true };
                    return false; // Let the process supervisor satisfy its startup deadline.
                }
                var engine = Text(row, "engine") switch { "camera" => EngineId.Camera, "audio" => EngineId.Audio, _ => EngineId.Display };
                var kind = Text(row, "event");
                if (!run.Selection.Includes(engine))
                {
                    if (kind == "capture-error") log.Write(LogLevel.Warning, Worker, "scrcpy_connect_failed", Text(row, "detail"));
                    return true;
                }
                var current = Get(engine);
                switch (kind)
                {
                    case "capturing":
                        Set(engine, current with { Capturing = true, Engine = new EngineStatus(engine, EngineState.Starting, "O Android abriu o fluxo de captura.") });
                        break;
                    case "endpoint":
                        Set(engine, current with { EndpointReady = true, Engine = new EngineStatus(engine, EngineState.Ready, "Endpoint aberto. Aguardando mídia.") });
                        break;
                    case "published" when current.Capturing && current.EndpointReady:
                        Set(engine, current with
                        {
                            Engine = new EngineStatus(engine, EngineState.Streaming, engine == EngineId.Camera
                                ? "Quadros publicados no filtro DirectShow." : "PCM enviado a CABLE Input."),
                            Width = Integer(row, "width"), Height = Integer(row, "height"), Fps = Number(row, "fps"),
                            ConsumerAttached = Bool(row, "consumer"), Level = Math.Clamp(Number(row, "level") ?? 0, 0, 1),
                            Limiting = Bool(row, "limiting") == true
                        });
                        break;
                    case "failed":
                    case "endpoint-failed":
                        var detail = Text(row, "detail");
                        Set(engine, new PeripheralStatus(new EngineStatus(engine, EngineState.Failed, detail), Requested: true,
                            Capturing: kind == "endpoint-failed" && current.Capturing));
                        log.Write(LogLevel.Warning, engine.ToString(), "capture_sink_failed", detail);
                        break;
                }
            }
            return true;
        }
        catch (JsonException) { return true; }
    }

    private static readonly EngineId[] Sensors = [EngineId.Camera, EngineId.Audio];
    private PeripheralStatus Get(EngineId id) => id == EngineId.Camera ? _status.Camera : _status.Microphone;
    private void Set(EngineId id, PeripheralStatus entry) => _status = id == EngineId.Camera
        ? _status with { Camera = entry } : _status with { Microphone = entry };
    private PeripheralStatus Opening(EngineId id, CaptureSelection selection) => selection.Includes(id)
        ? new(new EngineStatus(id, EngineState.Starting, "Preparando a sessão scrcpy por USB."), Requested: true)
        : Idle(id, executable);
    private static PeripheralStatus Idle(EngineId id, string? executable) => string.IsNullOrWhiteSpace(executable)
        ? new(new EngineStatus(id, EngineState.Unavailable, "Configure NEXUSBRIDGE_CAPTURE_WORKER."))
        : new(new EngineStatus(id, EngineState.Stopped, "Captura desativada."));

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        ? value.GetString() ?? "" : "";
    private static int? Integer(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number) ? number : null;
    private static double? Number(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;
    private static bool? Bool(JsonElement row, string name) => row.TryGetProperty(name, out var value) &&
        value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
}
