using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public enum ProcessKind { Probe, Worker, Service, DisplaySession }

public sealed record ProcessPlan(string Executable, IReadOnlyList<string> Arguments, ProcessKind Kind,
    TimeSpan StartupTimeout, TimeSpan StopTimeout, string? ExpectedOutput = null, string? StartMessage = null,
    IReadOnlyDictionary<string, string>? Environment = null, bool ExactOutput = false,
    Func<CancellationToken, Task<AndroidDevice?>>? ReadDevice = null, DisplayProcessProtocol? DisplayProtocol = null,
    Action<string>? ProbeOutput = null, bool LogProbeOutput = true, Func<string, bool>? WorkerOutput = null);

public sealed record ProcessStatus(EngineState State, string Detail, int? Pid = null, int? ExitCode = null);

public sealed class ProcessSupervisor(IEventLog log) : IAsyncDisposable
{
    private sealed class Run(Process process, ProcessPlan plan)
    {
        public Process Process { get; } = process;
        public ProcessPlan Plan { get; } = plan;
        public TaskCompletionSource<bool> Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<ProcessStatus> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public SemaphoreSlim Input { get; } = new(1, 1);
        public Task? StopTask { get; set; }
        public bool MatchedOutput { get; set; }
        public string? Failure { get; set; }
        public string? LastError { get; set; }
    }

    private readonly object _sync = new();
    private readonly Dictionary<string, Run> _runs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProcessStatus> _statuses = new(StringComparer.Ordinal);
    private bool _disposed;

    public ProcessStatus GetStatus(string id)
    {
        lock (_sync)
            return _statuses.GetValueOrDefault(id) ?? new ProcessStatus(EngineState.Stopped, "Parado.");
    }

    public Task<ProcessStatus> Start(string id, ProcessPlan plan)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_runs.TryGetValue(id, out var existing))
                return existing.Completion.Task;

            var process = new Process();
            try
            {
                if (!Path.IsPathFullyQualified(plan.Executable) || !File.Exists(plan.Executable))
                    throw new FileNotFoundException("Executável configurado não encontrado.", plan.Executable);

                var info = new ProcessStartInfo(plan.Executable)
                {
                    WorkingDirectory = Path.GetDirectoryName(plan.Executable)!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                foreach (var argument in plan.Arguments)
                    info.ArgumentList.Add(argument);
                foreach (var name in new[] { "ADB_SERVER_SOCKET", "ANDROID_ADB_SERVER_ADDRESS",
                             "ANDROID_ADB_SERVER_PORT", "ANDROID_SERIAL", "USETHATSCREEN_ADB", "PLUGCAM_ADB",
                             "NEXUSBRIDGE_ADB", "NEXUSBRIDGE_ADB_VERSION", "NEXUSBRIDGE_DISPLAY_CLI" })
                    info.Environment.Remove(name);
                if (plan.Environment is not null)
                    foreach (var (name, value) in plan.Environment)
                        info.Environment[name] = value;

                process.StartInfo = info;
                if (!process.Start())
                    throw new InvalidOperationException("A criação do processo falhou.");

                var run = new Run(process, plan);
                _runs.Add(id, run);
                _statuses[id] = new ProcessStatus(plan.Kind == ProcessKind.Service ? EngineState.Running : EngineState.Starting,
                    "Processo iniciado, PID " + process.Id + ".", process.Id);
                log.Write(LogLevel.Info, id, "process_started", _statuses[id].Detail);
                _ = ObserveAsync(id, run);
                if (plan.Kind != ProcessKind.Service)
                    _ = WatchStartupAsync(id, run);
                return run.Completion.Task;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or Win32Exception or ArgumentException)
            {
                process.Dispose();
                var status = new ProcessStatus(EngineState.Failed, exception.Message);
                _statuses[id] = status;
                log.Write(LogLevel.Error, id, "start_failed", exception.Message);
                return Task.FromResult(status);
            }
        }
    }

    public Task StopAsync(string id)
    {
        lock (_sync)
        {
            if (!_runs.TryGetValue(id, out var run))
                return Task.CompletedTask;

            if (run.StopTask is null)
            {
                _statuses[id] = _statuses[id] with { State = EngineState.Stopping, Detail = "Encerrando processo." };
                run.StopTask = Task.Run(() => StopCoreAsync(id, run));
            }

            return run.StopTask;
        }
    }

    public async Task ConfirmDisplayPairingAsync(string id, string code, bool matches, CancellationToken cancellationToken)
    {
        Run run;
        lock (_sync)
        {
            if (!_runs.TryGetValue(id, out var current) || _statuses[id].State != EngineState.Connecting ||
                current.Plan.DisplayProtocol?.TakePairingCode(code) != true)
                throw new InvalidOperationException("O pedido de pareamento expirou.");
            run = current;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            await SendAsync(run, matches ? "confirm" : "reject", deadline.Token);
            log.Write(LogLevel.Info, id, "pairing_answered",
                matches ? "Usuário confirmou que os códigos coincidem." : "Usuário recusou o pareamento.");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
        {
            FailAndStop(id, run, "Não foi possível enviar a resposta de pareamento.");
            throw;
        }
    }

    public async Task SetCaptureGainAsync(string id, int gain, CancellationToken token)
    {
        Run? run;
        lock (_sync)
            _runs.TryGetValue(id, out run);
        if (run?.Plan.WorkerOutput is null || gain is < 0 or > 200)
            return;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        await SendAsync(run, JsonSerializer.Serialize(new { protocol = 1, command = "gain", value = gain }), deadline.Token);
    }

    public async ValueTask DisposeAsync()
    {
        string[] ids;
        lock (_sync)
        {
            _disposed = true;
            ids = _runs.Keys.ToArray();
        }
        await Task.WhenAll(ids.Select(StopAsync));
    }

    private async Task ObserveAsync(string id, Run run)
    {
        using var drain = new CancellationTokenSource();
        var stdout = PumpAsync(id, run, run.Process.StandardOutput, false, drain.Token);
        var stderr = PumpAsync(id, run, run.Process.StandardError, true, drain.Token);
        if (run.Plan.StartMessage is { } startMessage)
        {
            try
            {
                using var timeout = new CancellationTokenSource(run.Plan.StartupTimeout);
                await SendAsync(run, startMessage, timeout.Token);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
            {
                FailAndStop(id, run, "Falha ao enviar a abertura da sessão: " + exception.Message);
            }
        }

        await run.Process.WaitForExitAsync();
        drain.CancelAfter(TimeSpan.FromSeconds(2));
        await Task.WhenAll(stdout, stderr);
        var code = run.Process.ExitCode;

        lock (_sync)
        {
            var requested = _statuses[id].State == EngineState.Stopping;
            var status = ClassifyExit(run, code, requested);
            _statuses[id] = status;
            _runs.Remove(id);
            log.Write(status.State == EngineState.Failed ? LogLevel.Error : LogLevel.Info,
                id, "process_exit", status.Detail, code);
            run.Process.Dispose();
            run.Completion.TrySetResult(status);
        }
    }

    private static ProcessStatus ClassifyExit(Run run, int code, bool requested)
    {
        if (run.Failure is { } failure)
            return new ProcessStatus(EngineState.Failed, failure, ExitCode: code);
        if (requested)
            return new ProcessStatus(EngineState.Stopped, "Processo encerrado.", ExitCode: code);

        if (run.Plan.Kind == ProcessKind.Probe && code == 0)
        {
            return run.MatchedOutput || run.Plan.ExpectedOutput is null
                ? new ProcessStatus(EngineState.Verified, "Binário verificado. Nenhuma sessão de mídia iniciada.", ExitCode: code)
                : new ProcessStatus(EngineState.Failed, "A saída do executável não corresponde à versão ou interface esperada.", ExitCode: code);
        }

        var detail = "Processo saiu inesperadamente (código " + code + ").";
        if (run.Plan.DisplayProtocol is { } display)
            detail += " " + DisplayProcessProtocol.FailureHint(display.Snapshot().Client);
        if (run.LastError is { } stderr)
            detail += " " + stderr;
        return new ProcessStatus(EngineState.Failed, detail, ExitCode: code);
    }

    private async Task WatchStartupAsync(string id, Run run)
    {
        try
        {
            await Task.WhenAny(run.Completion.Task, run.Ready.Task).WaitAsync(run.Plan.StartupTimeout);
        }
        catch (TimeoutException)
        {
            FailAndStop(id, run, "Tempo limite atingido antes da confirmação do processo." +
                (run.Plan.DisplayProtocol is { } display ? " " + DisplayProcessProtocol.FailureHint(display.Snapshot().Client) : ""));
        }
    }

    private void FailAndStop(string id, Run run, string message)
    {
        lock (_sync)
        {
            if (!_runs.TryGetValue(id, out var current) || current != run || _statuses[id].State == EngineState.Stopping)
                return;
            run.Failure = message;
            log.Write(LogLevel.Error, id, "process_failure", message);
            _ = StopAsync(id);
        }
    }

    private async Task PumpAsync(string id, Run run, StreamReader reader, bool error, CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } rawLine)
            {
                string? line = rawLine;
                var level = error ? LogLevel.Warning : LogLevel.Info;
                var eventName = error ? "stderr" : "stdout";
                if (run.Plan.DisplayProtocol is { } display && error)
                {
                    lock (_sync)
                    {
                        if (_statuses[id].State != EngineState.Stopping)
                        {
                            var (state, sanitized) = display.Observe(line);
                            if (state is { } progress)
                            {
                                _statuses[id] = _statuses[id] with { State = progress, Detail = sanitized! };
                                level = LogLevel.Info;
                                eventName = progress == EngineState.Streaming ? "display_config" : "display_progress";
                                if (progress == EngineState.Streaming)
                                    run.Ready.TrySetResult(true);
                            }
                            line = sanitized;
                        }
                        else
                        {
                            // Once stopped, ignore late progress and keep only sanitized diagnostics.
                            line = null;
                        }
                    }
                    if (line is null)
                        continue;
                }

                if (error && !string.IsNullOrWhiteSpace(line))
                {
                    lock (_sync)
                        if (run.Plan.DisplayProtocol is null || line.Contains(" WARN  ", StringComparison.Ordinal))
                            run.LastError = line.Length <= 250 ? line : line[..250] + "…";
                }

                if (!error && run.Plan.ExpectedOutput is { } expected && (run.Plan.ExactOutput
                    ? line.Trim().Equals(expected, StringComparison.Ordinal)
                    : line.Contains(expected, StringComparison.Ordinal)))
                {
                    lock (_sync)
                        run.MatchedOutput = true;
                }

                if (!error)
                {
                    run.Plan.ProbeOutput?.Invoke(line);
                    if (run.Plan.Kind == ProcessKind.Probe && !run.Plan.LogProbeOutput)
                        continue;
                    if (run.Plan.Kind == ProcessKind.Worker && run.Plan.WorkerOutput?.Invoke(line) == true)
                        continue;
                }

                if (!error && run.Plan.Kind == ProcessKind.Worker &&
                    await ReadWorkerMessageAsync(id, run, line, cancellationToken))
                    continue;

                log.Write(level, id, eventName, line);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            log.Write(LogLevel.Warning, id, "output_timeout", "O canal de saída não fechou após o processo terminar.");
        }
        catch (IOException exception)
        {
            log.Write(LogLevel.Warning, id, "output_error", exception.Message);
        }
    }

    private async Task<bool> ReadWorkerMessageAsync(string id, Run run, string line, CancellationToken cancellationToken)
    {
        if (line.Length is 0 or > 4096 || line[0] != '{')
            return false;

        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (!root.TryGetProperty("protocol", out var protocol) || protocol.ValueKind != JsonValueKind.Number ||
                !protocol.TryGetInt32(out var version) || version != 1)
                return false;

            if (root.TryGetProperty("request", out var request) && request.ValueKind == JsonValueKind.String &&
                root.TryGetProperty("id", out var requestId) && requestId.ValueKind == JsonValueKind.String &&
                requestId.GetString() is { Length: > 0 and <= 80 } key)
            {
                await AnswerWorkerAsync(id, run, key, request.GetString(), cancellationToken);
                return true;
            }

            if (!root.TryGetProperty("state", out var state) || state.ValueKind != JsonValueKind.String)
                return false;

            lock (_sync)
            {
                var current = _statuses[id];
                if (current.State is EngineState.Stopping or EngineState.Failed)
                    return false;
                switch (state.GetString())
                {
                    case "ready":
                        _statuses[id] = current with { State = EngineState.Ready, Detail = "Motor confirmou prontidão." };
                        _runs[id].Ready.TrySetResult(true);
                        break;
                    case "streaming" when current.State == EngineState.Ready:
                        _statuses[id] = current with { State = EngineState.Streaming, Detail = "O motor confirmou transmissão." };
                        break;
                    case "failed":
                        FailAndStop(id, _runs[id], "O motor informou falha. Consulte a saída capturada.");
                        break;
                }
            }
        }
        catch (JsonException)
        {
            // Unstructured stdout remains available in the process log.
        }
        return false;
    }

    private async Task AnswerWorkerAsync(string id, Run run, string key, string? operation,
        CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(4));
        var allowed = operation == "device-status" && run.Plan.ReadDevice is not null;
        AndroidDevice? device = null;
        if (allowed)
        {
            try
            {
                device = await run.Plan.ReadDevice!(deadline.Token);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or
                                               TimeoutException or Win32Exception or OperationCanceledException)
            {
                log.Write(LogLevel.Warning, id, "adb_query_failed", exception.Message);
            }
        }
        else
        {
            log.Write(LogLevel.Warning, id, "adb_operation_denied", "Operação fora do contrato do motor.");
        }

        var response = JsonSerializer.Serialize(new
        {
            protocol = 1, id = key, ok = device is not null, status = device?.State.ToString(),
            error = device is not null ? null : allowed ? "device_unavailable" : "operation_not_allowed"
        });
        try
        {
            await SendAsync(run, response, deadline.Token);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
        {
            log.Write(LogLevel.Warning, id, "adb_reply_failed", exception.Message);
        }
    }

    private async Task StopCoreAsync(string id, Run run)
    {
        if (run.Plan.Kind is ProcessKind.Worker or ProcessKind.DisplaySession)
        {
            try
            {
                using var deadline = new CancellationTokenSource(run.Plan.StopTimeout);
                var command = run.Plan.Kind == ProcessKind.DisplaySession ? "stop" : """{"protocol":1,"command":"stop"}""";
                await SendAsync(run, command, deadline.Token);
                await run.Completion.Task.WaitAsync(deadline.Token);
                return;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
            {
                log.Write(LogLevel.Warning, id, "stop_fallback", "Parada cooperativa indisponível: " + exception.Message);
            }
        }

        if (run.Completion.Task.IsCompleted)
            return;

        try
        {
            run.Process.Kill(entireProcessTree: true);
            await run.Completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or TimeoutException)
        {
            if (!run.Completion.Task.IsCompleted)
            {
                lock (_sync)
                {
                    if (!run.Completion.Task.IsCompleted)
                    {
                        run.Failure ??= "Falha ao encerrar o processo: " + exception.Message;
                        _statuses[id] = _statuses[id] with { State = EngineState.Failed, Detail = run.Failure };
                        run.StopTask = null;
                    }
                }
                log.Write(LogLevel.Error, id, "stop_failed", exception.Message);
            }
        }
    }

    private static async Task SendAsync(Run run, string line, CancellationToken cancellationToken)
    {
        await run.Input.WaitAsync(cancellationToken);
        try
        {
            await run.Process.StandardInput.WriteLineAsync(line.AsMemory(), cancellationToken);
            await run.Process.StandardInput.FlushAsync(cancellationToken);
        }
        finally
        {
            run.Input.Release();
        }
    }
}
