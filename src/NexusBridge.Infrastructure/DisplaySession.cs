using System.Text.Json;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed class DisplaySession(ProcessSupervisor supervisor, AdbForwardBroker forwards, IEventLog log,
    string? executable, string sessionStore) : IDisplaySession
{
    private const string Engine = "Display";
    private const string MonitorProbe = "Display monitores";
    private const string DriverProbe = "Display pacote VDD";
    private const string VirtualCleanup = "Display limpeza VDD";
    private readonly object _sync = new();
    private Run? _run;
    private Guid? _pendingSession;
    private Guid? _pendingVirtualSession;
    private DisplaySessionStatus _last = new(new EngineStatus(EngineId.Display, EngineState.Stopped,
        string.IsNullOrWhiteSpace(executable) ? "Configure NEXUSBRIDGE_DISPLAY_CLI." : "Tela parada."),
        AndroidClientState.AwaitingApp);

    private sealed class Run(bool audio, DisplayCodec codec, bool matchVirtualResolution, bool manageVirtualMonitor)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public CancellationTokenSource Cancellation { get; } = new();
        public Task Completion { get; set; } = Task.CompletedTask;
        public bool Audio { get; } = audio;
        public DisplayCodec Codec { get; } = codec;
        public bool MatchVirtualResolution { get; } = matchVirtualResolution;
        public bool ManageVirtualMonitor { get; } = manageVirtualMonitor;
        public bool VirtualLeaseRequested { get; set; }
        public bool? HasVirtualMonitor { get; set; }
        public bool? HasDriver { get; set; }
        public AdbForwardLease? Lease { get; set; }
        public DisplayProcessProtocol? Protocol { get; set; }
        public bool Cleaning { get; set; }
    }

    public DisplaySessionStatus Status
    {
        get
        {
            lock (_sync)
            {
                if (_run is not { } run)
                    return _last;

                var process = run.Protocol is null ? null : supervisor.GetStatus(Engine);
                var (client, stream, code) = run.Protocol?.Snapshot() ?? (AndroidClientState.AwaitingApp, null, null);
                var stopping = run.Cleaning || run.Cancellation.IsCancellationRequested ||
                    process?.State is EngineState.Stopping or EngineState.Failed or EngineState.Stopped;
                var state = stopping ? EngineState.Stopping : process?.State ?? EngineState.Starting;
                return new DisplaySessionStatus(new EngineStatus(EngineId.Display, state,
                    stopping ? "Finalizando o processo e o encaminhamento USB." :
                        process?.Detail ?? "Verificando a CLI e criando o encaminhamento.", process?.ExitCode, process?.Pid),
                    client, run.Lease is not null, VirtualMonitorEnumerated: run.HasVirtualMonitor,
                    AudioRequested: run.Audio, Stream: stopping ? null : stream, PairingCode: stopping ? null : code,
                    VirtualDriverInstalled: run.HasDriver, Codec: run.Codec, MatchVirtualResolution: run.MatchVirtualResolution,
                    ManageVirtualMonitor: run.ManageVirtualMonitor);
            }
        }
    }

    public bool UsesSavedIdleMonitorConfiguration
    {
        get
        {
            try
            {
                using var file = File.OpenRead(Path.Combine(Path.GetDirectoryName(sessionStore)!, "vdd-session.json"));
                using var state = JsonDocument.Parse(file);
                return state.RootElement.ValueKind == JsonValueKind.Object &&
                    state.RootElement.TryGetProperty("keep_detached", out var saved) && saved.ValueKind == JsonValueKind.True;
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    public async Task ConfigureIdleVirtualMonitorAsync(bool detach, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (_run is not null || _pendingVirtualSession is not null || supervisor.GetStatus(Engine).Pid is not null)
                throw new InvalidOperationException("Pare a sessão de tela e conclua a limpeza antes de salvar a configuração.");
        }
        if (string.IsNullOrWhiteSpace(executable) || !Path.IsPathFullyQualified(executable) || !File.Exists(executable))
            throw new InvalidOperationException("Instale a versão atual do motor de tela.");

        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(sessionStore)!);
        const string operation = "Display configuração MttVDD";
        var result = await supervisor.Start(operation, MakeIdleVirtualMonitorPlan(executable, sessionStore, detach));
        if (result.State != EngineState.Verified)
            throw new InvalidOperationException(result.Detail);

        lock (_sync)
            _last = _last with { VirtualMonitorEnumerated = !detach, VirtualDriverInstalled = true };
        log.Write(LogLevel.Info, Engine, "vdd_idle_saved", detach
            ? "MttVDD dedicado desligado entre sessões, inclusive após reiniciar."
            : "MttVDD restaurado à topologia salva do Windows.");
    }

    public void Start(AndroidDevice device, bool audio, DisplayCodec codec = DisplayCodec.Automatic,
        bool matchVirtualResolution = false, bool manageVirtualMonitor = false)
    {
        lock (_sync)
        {
            if (_run is not null || supervisor.GetStatus(Engine).Pid is not null)
                throw new InvalidOperationException("Finalize o processo de tela anterior antes de iniciar.");
            var run = new Run(audio, codec, matchVirtualResolution, manageVirtualMonitor);
            _run = run;
            run.Completion = Task.Run(() => ExecuteAsync(run, device));
        }
    }

    public async Task StopAsync()
    {
        Task? completion;
        Guid? pending;
        Guid? pendingVirtual;
        lock (_sync)
        {
            _run?.Cancellation.Cancel();
            completion = _run?.Completion;
            pending = _pendingSession;
            pendingVirtual = _pendingVirtualSession;
        }

        if (completion is not null)
        {
            await completion;
            return;
        }

        await supervisor.StopAsync(Engine);
        var cleaned = pending is { } sessionId && await forwards.ReleaseAsync(sessionId);
        var process = supervisor.GetStatus(Engine);
        var virtualCleaned = pendingVirtual is { } owner && process.Pid is null && await ReleaseVirtualAsync(owner);
        lock (_sync)
        {
            if (_run is null && _last.Engine.ProcessId is not null)
                _last = _last with { Engine = ToEngineStatus(process) };
            if (_run is null && cleaned && _pendingSession == pending)
            {
                _pendingSession = null;
                _last = _last with { CleanupPending = false };
            }
            if (_run is null && virtualCleaned && _pendingVirtualSession == pendingVirtual)
            {
                _pendingVirtualSession = null;
                _last = _last with { VirtualMonitorCleanupPending = false, VirtualMonitorEnumerated = null };
            }
        }
    }

    public Task ConfirmPairingAsync(string code, bool matches, CancellationToken cancellationToken) =>
        supervisor.ConfirmDisplayPairingAsync(Engine, code, matches, cancellationToken);

    private async Task ExecuteAsync(Run run, AndroidDevice device)
    {
        var token = run.Cancellation.Token;
        var outcome = new ProcessStatus(EngineState.Stopped, "Sessão de tela encerrada.");
        try
        {
            if (string.IsNullOrWhiteSpace(executable) || !Path.IsPathFullyQualified(executable) || !File.Exists(executable))
                throw new FileNotFoundException("Executável de tela ausente. Configure NEXUSBRIDGE_DISPLAY_CLI com um caminho absoluto.");

            var virtualMonitor = false;
            var canMatchResolution = false;
            var canManageVirtualMonitor = false;
            var probe = supervisor.Start(MonitorProbe, new ProcessPlan(executable, ["nexus-monitors"], ProcessKind.Probe,
                TimeSpan.FromSeconds(8), TimeSpan.Zero, ExpectedOutput: "nexus-display-control=1", ExactOutput: true,
                ProbeOutput: line =>
                {
                    virtualMonitor |= line == "nexus-monitor virtual=true";
                    canMatchResolution |= line == "nexus-display-auto-mode=1";
                    canManageVirtualMonitor |= line == "nexus-display-vdd-lease=1";
                }));
            var capability = await probe.WaitAsync(token);
            if (capability.State != EngineState.Verified)
                throw new InvalidOperationException("A CLI precisa da adaptação Nexus para preservar o modo do monitor. Consulte a configuração do Display Engine.");
            lock (_sync)
                run.HasVirtualMonitor = virtualMonitor;
            if ((virtualMonitor || run.ManageVirtualMonitor) && run.MatchVirtualResolution && !canMatchResolution)
                throw new InvalidOperationException("Atualize o motor de tela para ajustar a resolução do monitor virtual.");
            if (run.ManageVirtualMonitor && !canManageVirtualMonitor)
                throw new InvalidOperationException("Atualize o motor de tela para desconectar o monitor virtual ao parar.");
            Guid? pendingVirtual;
            lock (_sync)
                pendingVirtual = _pendingVirtualSession;
            if (pendingVirtual is { } owner)
            {
                if (!await ReleaseVirtualAsync(owner))
                    throw new InvalidOperationException("A limpeza do monitor virtual anterior ainda está pendente.");
                lock (_sync)
                    _pendingVirtualSession = null;
            }
            var driver = await ReadDriverPackageAsync(token);
            lock (_sync)
                run.HasDriver = driver;

            Directory.CreateDirectory(Path.GetDirectoryName(sessionStore)!);
            var lease = await forwards.CreateAsync(run.Id, device, token);
            lock (_sync)
                run.Lease = lease;

            token.ThrowIfCancellationRequested();
            var protocol = new DisplayProcessProtocol(lease.Endpoint);
            var plan = MakePlan(executable, lease.Endpoint, run.Audio, sessionStore, protocol, run.Codec,
                (virtualMonitor || run.ManageVirtualMonitor) && run.MatchVirtualResolution,
                run.ManageVirtualMonitor ? run.Id : null);
            Task<ProcessStatus> session;
            lock (_sync)
            {
                token.ThrowIfCancellationRequested();
                session = supervisor.Start(Engine, plan);
                run.Protocol = protocol;
                run.VirtualLeaseRequested = run.ManageVirtualMonitor;
            }
            outcome = await session.WaitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            log.Write(LogLevel.Info, Engine, "display_stop_requested", "Parada da sessão de tela solicitada.");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or TimeoutException
                                           or UnauthorizedAccessException or ArgumentException
                                           or System.Net.Sockets.SocketException or System.ComponentModel.Win32Exception)
        {
            outcome = new ProcessStatus(EngineState.Failed, exception.Message);
            log.Write(LogLevel.Error, Engine, "display_start_failed", exception.Message);
        }
        finally
        {
            lock (_sync)
                run.Cleaning = true;
            await supervisor.StopAsync(MonitorProbe);
            await supervisor.StopAsync(DriverProbe);
            await supervisor.StopAsync(Engine);
            var virtualCleaned = !run.VirtualLeaseRequested ||
                (supervisor.GetStatus(Engine).Pid is null && await ReleaseVirtualAsync(run.Id));
            var cleaned = await forwards.ReleaseAsync(run.Id);
            if (run.Protocol is not null && supervisor.GetStatus(Engine) is { } process &&
                (process.Pid is not null || token.IsCancellationRequested))
                outcome = process;
            if (!cleaned)
                outcome = outcome with { State = EngineState.Failed,
                    Detail = outcome.Detail + " Não foi possível confirmar a remoção do encaminhamento USB." };
            if (!virtualCleaned)
                outcome = outcome with { State = EngineState.Failed,
                    Detail = outcome.Detail + " Não foi possível confirmar a limpeza do monitor virtual." };

            lock (_sync)
            {
                var client = run.Protocol?.Snapshot().Client ?? AndroidClientState.AwaitingApp;
                _last = new DisplaySessionStatus(ToEngineStatus(outcome),
                    outcome.State == EngineState.Stopped || client == AndroidClientState.Confirmed
                        ? AndroidClientState.AwaitingApp : client,
                    CleanupPending: !cleaned, VirtualMonitorEnumerated: run.VirtualLeaseRequested ? null : run.HasVirtualMonitor,
                    AudioRequested: run.Audio, VirtualDriverInstalled: run.HasDriver, Codec: run.Codec,
                    MatchVirtualResolution: run.MatchVirtualResolution, ManageVirtualMonitor: run.ManageVirtualMonitor);
                if (!virtualCleaned)
                    _pendingVirtualSession = run.Id;
                if (_pendingVirtualSession is not null)
                    _last = _last with { VirtualMonitorCleanupPending = true };
                if (!cleaned)
                    _pendingSession = run.Id;
                else if (run.Lease is not null)
                    _pendingSession = null;
                if (_pendingSession is not null)
                    _last = _last with { CleanupPending = true };
                _run = null;
                run.Cancellation.Dispose();
            }
        }
    }

    private static EngineStatus ToEngineStatus(ProcessStatus process) =>
        new(EngineId.Display, process.State, process.Detail, process.ExitCode, process.Pid);

    private async Task<bool> ReleaseVirtualAsync(Guid owner)
    {
        if (executable is null)
            return false;
        var result = await supervisor.Start(VirtualCleanup, MakeVirtualCleanupPlan(executable, sessionStore, owner));
        return result.State == EngineState.Verified;
    }

    internal static ProcessPlan MakeVirtualCleanupPlan(string executable, string store, Guid owner) =>
        new(executable, ["nexus-vdd-release"], ProcessKind.Probe, TimeSpan.FromSeconds(10), TimeSpan.Zero,
            ExpectedOutput: "nexus-vdd release complete", ExactOutput: true,
            Environment: DisplayEnvironment(store, false, owner));

    internal static ProcessPlan MakeIdleVirtualMonitorPlan(string executable, string store, bool detach) =>
        new(executable, ["nexus-vdd-idle", detach ? "detach" : "restore"], ProcessKind.Probe,
            TimeSpan.FromSeconds(12), TimeSpan.Zero, ExpectedOutput: "nexus-vdd idle configuration saved", ExactOutput: true,
            Environment: DisplayEnvironment(store, false, null));

    private static Dictionary<string, string> DisplayEnvironment(string store, bool matchResolution, Guid? owner) => new()
    {
        ["USETHATSCREEN_NEXUS"] = "1",
        ["USETHATSCREEN_NEXUS_MATCH_RESOLUTION"] = matchResolution ? "1" : "0",
        ["USETHATSCREEN_NEXUS_VDD_SESSION"] = owner?.ToString("N") ?? "",
        ["USETHATSCREEN_STORE"] = store
    };

    private async Task<bool?> ReadDriverPackageAsync(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        var found = false;
        var executable = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        var result = await supervisor.Start(DriverProbe, new ProcessPlan(executable, ["/enum-drivers"],
            ProcessKind.Probe, TimeSpan.FromSeconds(5), TimeSpan.Zero, ProbeOutput: line =>
                found |= line.TrimEnd().EndsWith(" MttVDD.inf", StringComparison.OrdinalIgnoreCase),
            LogProbeOutput: false)).WaitAsync(token);
        bool? installed = result.State == EngineState.Verified ? found : null;
        log.Write(LogLevel.Info, Engine, "vdd_inventory", installed switch
        {
            true => "Pacote MttVDD registrado no Windows.",
            false => "Pacote MttVDD ausente no inventário do Windows.",
            _ => "Inventário do pacote MttVDD indisponível."
        });
        return installed;
    }

    internal static ProcessPlan MakePlan(string executable, string endpoint, bool audio, string store,
        DisplayProcessProtocol protocol, DisplayCodec codec = DisplayCodec.Automatic, bool matchVirtualResolution = false,
        Guid? virtualOwner = null)
    {
        List<string> args = ["connect", endpoint, "--no-clipboard"];
        if (!audio)
            args.Add("--no-audio");
        if (codec != DisplayCodec.Automatic)
        {
            args.Add("--codec");
            args.Add(codec == DisplayCodec.H264 ? "h264" : "hevc");
        }
        return new ProcessPlan(executable, args, ProcessKind.DisplaySession, TimeSpan.FromSeconds(90),
            TimeSpan.FromSeconds(4), Environment: DisplayEnvironment(store, matchVirtualResolution, virtualOwner),
            DisplayProtocol: protocol);
    }
}
