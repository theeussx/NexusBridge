using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using NexusBridge.Abstractions;
using NexusBridge.Core;

namespace NexusBridge.Infrastructure;

public sealed partial class WindowsAdbHost(ProcessSupervisor supervisor, IEventLog log,
    string? configuredExecutable, string expectedRevision) : IAdbHost, IAdbForwardTransport, IScrcpyAdbTransport
{
    private const string ServerId = "ADB servidor";
    private const int Port = 5037;
    private readonly AdbSocket _socket = new(Port);
    private string? _executable;
    private volatile AdbServerIdentity? _confirmedServer;

    public AdbServerIdentity ConfirmedServer
    {
        get
        {
            var expected = _confirmedServer ?? throw new InvalidOperationException("Servidor ADB ainda não confirmado.");
            if (FindCompatibleListener(_executable!) != expected.Pid || ReadIdentity(expected.Pid) != expected)
                throw new InvalidOperationException("O servidor ADB mudou. Use Detectar USB para verificar novamente.");
            return expected;
        }
    }

    public async Task EnsureStartedAsync(CancellationToken cancellationToken)
    {
        var executable = ResolveExecutable(configuredExecutable);
        var revision = await supervisor.Start("ADB versão", new ProcessPlan(executable, ["version"],
            ProcessKind.Probe, TimeSpan.FromSeconds(4), TimeSpan.Zero,
            ExpectedOutput: "Version " + expectedRevision, ExactOutput: true)).WaitAsync(cancellationToken);
        if (revision.State != EngineState.Verified)
            throw new InvalidOperationException("ADB requerido: " + expectedRevision + ". " + revision.Detail);

        _executable = executable;
        var pid = FindCompatibleListener(executable);
        var launched = false;
        try
        {
            if (pid is null)
            {
                _ = supervisor.Start(ServerId, new ProcessPlan(executable,
                    ["-L", "tcp:5037", "server", "nodaemon"],
                    ProcessKind.Service, TimeSpan.Zero, TimeSpan.Zero,
                    Environment: new Dictionary<string, string> { ["ADB_MDNS"] = "0" }));
                launched = true;

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(8));
                try
                {
                    while (pid is null)
                    {
                        if (supervisor.GetStatus(ServerId) is { State: EngineState.Failed } failure)
                            throw new InvalidOperationException(failure.Detail);
                        await Task.Delay(TimeSpan.FromMilliseconds(125), timeout.Token);
                        pid = FindCompatibleListener(executable);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException("O ADB não abriu a porta 5037 dentro do prazo.");
                }
            }

            var identity = ReadIdentity(pid.Value)
                ?? throw new InvalidOperationException("O PID do servidor ADB deixou de estar disponível.");
            var version = await _socket.ReadVersionAsync(cancellationToken);
            if (version != "0029" || FindCompatibleListener(executable) != pid || ReadIdentity(pid.Value) != identity)
                throw new InvalidOperationException("A identidade ou versão de protocolo do servidor ADB mudou.");

            _confirmedServer = identity;
            log.Write(LogLevel.Info, "ADB", "server_verified",
                "Servidor em loopback confirmado. Platform-Tools " + expectedRevision + ", PID " + pid + ".");
        }
        catch
        {
            if (launched)
                await supervisor.StopAsync(ServerId);
            throw;
        }
    }

    public async Task<IReadOnlyList<AndroidDevice>> ReadDevicesAsync(CancellationToken cancellationToken)
    {
        var expected = ConfirmedServer;
        var response = await _socket.ReadDevicesAsync(cancellationToken);
        VerifyServer(expected);
        return response;
    }

    public Task<string> CreateDisplayForwardAsync(AdbServerIdentity server, ulong transportId, CancellationToken token)
    {
        VerifyServer(server);
        // Return the port before a second identity check so a successful mutation can be tracked.
        return _socket.CreateDisplayForwardAsync(transportId, token);
    }

    public async Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(AdbServerIdentity server, CancellationToken token)
    {
        VerifyServer(server);
        var rows = await _socket.ReadForwardsAsync(token);
        VerifyServer(server);
        return rows;
    }

    public Task RemoveDisplayForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.RemoveDisplayForwardAsync(transportId, localPort, token);
    }

    public void VerifyLoopbackListener(AdbServerIdentity server, ushort localPort)
    {
        VerifyServer(server);
        var listeners = WindowsTcpListeners.Read().Where(listener => listener.Port == localPort).ToArray();
        if (listeners.Length == 0 || listeners.Any(listener => listener.ProcessId != server.Pid ||
            !IPAddress.IsLoopback(listener.Address)) ||
            !listeners.Any(listener => listener.Address.Equals(IPAddress.Loopback)))
            throw new InvalidOperationException("A porta encaminhada não está restrita ao loopback IPv4 do servidor ADB.");
    }

    private void VerifyServer(AdbServerIdentity server)
    {
        if (ConfirmedServer != server)
            throw new InvalidOperationException("A identidade do servidor ADB da sessão mudou.");
    }

    private static AdbServerIdentity? ReadIdentity(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return new AdbServerIdentity(pid, process.StartTime.ToUniversalTime().Ticks);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    public static string ResolveExecutable(string? configuredExecutable)
    {
        if (!string.IsNullOrWhiteSpace(configuredExecutable))
        {
            if (!Path.IsPathFullyQualified(configuredExecutable) || !File.Exists(configuredExecutable))
                throw new FileNotFoundException("NEXUSBRIDGE_ADB deve indicar um adb.exe existente por caminho absoluto.");
            return Path.GetFullPath(configuredExecutable);
        }

        foreach (var root in new[] { Environment.GetEnvironmentVariable("ANDROID_HOME"),
                     Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk") })
        {
            if (!string.IsNullOrWhiteSpace(root) && Path.IsPathFullyQualified(root))
            {
                var path = Path.Combine(root, "platform-tools", "adb.exe");
                if (File.Exists(path))
                    return path;
            }
        }

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            var root = directory.Trim().Trim('"');
            if (Path.IsPathFullyQualified(root) && File.Exists(Path.Combine(root, "adb.exe")))
                return Path.GetFullPath(Path.Combine(root, "adb.exe"));
        }

        throw new FileNotFoundException("Android Platform-Tools ausente. Configure NEXUSBRIDGE_ADB com o caminho do adb.exe.");
    }

    private static int? FindCompatibleListener(string executable)
    {
        var listeners = WindowsTcpListeners.Read();
        var portListeners = listeners.Where(listener => listener.Port == Port).ToArray();
        var owners = portListeners.Select(listener => listener.ProcessId).Distinct().ToArray();
        int? owner = owners.Length == 1 ? owners[0] : null;

        if (portListeners.Length != 0 && (owner is null ||
            portListeners.Any(listener => !IPAddress.IsLoopback(listener.Address)) ||
            !portListeners.Any(listener => listener.Address.Equals(IPAddress.Loopback)) ||
            !string.Equals(ReadImage(owner.Value), executable, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("A porta 5037 pertence a um servidor diferente ou fora do loopback IPv4. Nenhum servidor foi reiniciado.");
        }

        using var processes = new AdbProcessList();
        if (listeners.Any(listener => listener.ProcessId != owner && processes.Ids.Contains(listener.ProcessId)))
            throw new InvalidOperationException("Já existe um servidor ADB em outra porta. Use um único servidor na porta 5037.");

        return owner;
    }

    private static string? ReadImage(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.MainModule?.FileName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    private sealed class AdbProcessList : IDisposable
    {
        private readonly Process[] _processes = Process.GetProcessesByName("adb");
        public HashSet<int> Ids { get; }

        public AdbProcessList() => Ids = _processes.Select(process => process.Id).ToHashSet();

        public void Dispose()
        {
            foreach (var process in _processes)
                process.Dispose();
        }
    }
}
