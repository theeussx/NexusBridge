using System.Globalization;
using System.Security.Cryptography;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public interface IScrcpyArtifact
{
    Task<byte[]> ReadAsync(CancellationToken token);
}

public sealed class PinnedScrcpyArtifact(string? path) : IScrcpyArtifact
{
    private const string Fingerprint = "DEACB991ED2509715160FFDC7907E47B4160EB30D1566217E9047FD5B8850CAE";
    public async Task<byte[]> ReadAsync(CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            new FileInfo(path) is not { Exists: true, Length: > 0 and <= 1024 * 1024 })
            throw new IOException("Configure NEXUSBRIDGE_SCRCPY_SERVER com o artefato 4.1 fixado.");
        var bytes = await File.ReadAllBytesAsync(path, token);
        if (Convert.ToHexString(SHA256.HashData(bytes)) != Fingerprint)
            throw new IOException("O SHA-256 do scrcpy-server não corresponde à revisão 4.1 fixada.");
        return bytes;
    }
}

public sealed record ScrcpySessionLease(ScrcpyTarget Target, AndroidDevice Device, ulong TransportId,
    AdbServerIdentity Server, ushort Port, IScrcpyProcess Process);

public interface IScrcpySessionBroker
{
    Task VerifySupportAsync(AndroidDevice device, EngineId engine, CancellationToken token);
    Task<ScrcpySessionLease> OpenAsync(AndroidDevice device, CaptureSelection selection, CancellationToken token);
    Task<bool> ReleaseAsync(ScrcpySessionLease? lease);
}

public sealed class ScrcpySessionBroker(IAdbManager adb, IScrcpyAdbTransport transport,
    IScrcpyArtifact artifact, IEventLog log) : IScrcpySessionBroker
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<Resources> _pending = [];
    private Resources? _active;

    private sealed class Resources(ScrcpyTarget target, AndroidDevice device, ulong id, AdbServerIdentity server)
    {
        public ScrcpyTarget Target { get; } = target;
        public AndroidDevice Device { get; } = device;
        public ulong Id { get; } = id;
        public AdbServerIdentity Server { get; } = server;
        public ushort? Port { get; set; }
        public bool Uploaded { get; set; }
        public bool ForwardAttempted { get; set; }
        public ScrcpySessionLease? Lease { get; set; }
    }

    public async Task VerifySupportAsync(AndroidDevice device, EngineId engine, CancellationToken token)
    {
        await VerifyDeviceAsync(device, token);
        var id = ParseTransport(device);
        await CheckApiAsync(transport.ConfirmedServer, id, engine == EngineId.Camera, token);
    }

    public async Task<ScrcpySessionLease> OpenAsync(AndroidDevice device, CaptureSelection selection, CancellationToken token)
    {
        if (!selection.Any || selection.Camera is not (null or CameraFacing.Front or CameraFacing.Back) ||
            selection.Gain is < 0 or > 200)
            throw new InvalidOperationException("Captura requer configuração e transporte USB válidos.");
        var id = ParseTransport(device);

        await _gate.WaitAsync(token);
        try
        {
            if (_active is not null)
                throw new InvalidOperationException("A sessão scrcpy anterior ainda está ativa.");
            await VerifyDeviceAsync(device, token);
            await ReconcileAsync(device);
            var server = transport.ConfirmedServer;
            await CheckApiAsync(server, id, selection.Camera is not null, token);
            var jar = await artifact.ReadAsync(token);
            var target = new ScrcpyTarget(Guid.NewGuid(), RandomNumberGenerator.GetInt32(1, int.MaxValue));
            var resources = new Resources(target, device, id, server);
            try
            {
                var previous = await transport.ReadForwardsAsync(server, token);
                if (previous.Any(row => row.Serial == device.Serial && row.Remote == target.RemoteSocket))
                    throw new IOException("O identificador de socket scrcpy já está em uso.");
                // Mutations have their own deadlines. Caller cancellation after a mutation still triggers reconciliation.
                resources.Uploaded = true;
                await transport.UploadScrcpyAsync(server, id, target, jar, CancellationToken.None);
                token.ThrowIfCancellationRequested();
                await VerifyDeviceAsync(device, token);
                resources.ForwardAttempted = true;
                var raw = await transport.CreateScrcpyForwardAsync(server, id, target, CancellationToken.None);
                if (!ushort.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
                    throw new IOException("O ADB não retornou uma porta válida para o scrcpy.");
                resources.Port = port;
                if (Mapping(resources, await transport.ReadForwardsAsync(server, token)) != MappingMatch.Own)
                    throw new IOException("O ADB não confirmou o encaminhamento scrcpy da sessão.");
                transport.VerifyLoopbackListener(server, port);
                await VerifyDeviceAsync(device, token);
                var remote = await transport.StartScrcpyAsync(server, id, target, selection, CancellationToken.None);
                resources.Lease = new ScrcpySessionLease(target, device, id, server, port, remote);
                await VerifyDeviceAsync(device, token);
                if (transport.ConfirmedServer != server)
                    throw new IOException("O servidor ADB mudou durante a abertura do scrcpy.");
                _active = resources;
                log.Write(LogLevel.Info, "Scrcpy", "scrcpy_lease_opened", $"Sessão {target.SessionId:N} no loopback.");
                return resources.Lease;
            }
            catch
            {
                resources.Lease?.Process.Dispose();
                if (!await CleanupAsync(resources))
                    _pending.Add(resources);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> ReleaseAsync(ScrcpySessionLease? lease)
    {
        await _gate.WaitAsync();
        try
        {
            if (lease is not null)
            {
                if (_active is not { } resources || !ReferenceEquals(resources.Lease, lease))
                    return false;
                _active = null;
                lease.Process.Dispose();
                if (!await CleanupAsync(resources))
                {
                    _pending.Add(resources);
                    return false;
                }
            }
            else
            {
                await ReconcileAsync(adb.ActiveDevice);
            }
            return _pending.Count == 0;
        }
        finally { _gate.Release(); }
    }

    private async Task ReconcileAsync(AndroidDevice? current)
    {
        foreach (var item in _pending.ToArray())
        {
            if (current is not null && current.Serial == item.Device.Serial && current.TransportId != item.Device.TransportId)
            {
                log.Write(LogLevel.Warning, "Scrcpy", "scrcpy_old_transport",
                    $"Sessão {item.Target.SessionId:N}. A limpeza remota foi abandonada após substituição do transporte.");
                _pending.Remove(item);
            }
            else if (await CleanupAsync(item))
                _pending.Remove(item);
        }
    }

    private async Task<bool> CleanupAsync(Resources resources)
    {
        try
        {
            if (transport.ConfirmedServer != resources.Server)
            {
                log.Write(LogLevel.Warning, "Scrcpy", "scrcpy_server_changed",
                    $"Sessão {resources.Target.SessionId:N}. O servidor original não está disponível para limpar o artefato.");
                return true;
            }
            var devices = await adb.DiscoverAsync(CancellationToken.None);
            var device = devices.SingleOrDefault(d => d.Serial == resources.Device.Serial);
            if (device is not null && (device.TransportId != resources.Device.TransportId || device.State == DeviceState.Unavailable))
                return false;

            // An interrupted allocation can be reconciled by its unique destination, never by port alone.
            var rows = await transport.ReadForwardsAsync(resources.Server, CancellationToken.None);
            if (resources.ForwardAttempted && resources.Port is null)
            {
                var candidates = rows.Where(row => row.Serial == resources.Device.Serial &&
                    row.Remote == resources.Target.RemoteSocket).ToArray();
                if (candidates.Length > 1)
                    return false;
                if (candidates is [var row] && row.Local.StartsWith("tcp:", StringComparison.Ordinal) &&
                    ushort.TryParse(row.Local.AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out var candidate) && candidate != 0)
                    resources.Port = candidate;
            }
            if (resources.Port is { } port && Mapping(resources, rows) == MappingMatch.Own)
            {
                try { await transport.RemoveScrcpyForwardAsync(resources.Server, resources.Id, port, CancellationToken.None); }
                catch (IOException)
                {
                    if (Mapping(resources, await transport.ReadForwardsAsync(resources.Server, CancellationToken.None)) == MappingMatch.Own)
                        throw;
                }
                if (Mapping(resources, await transport.ReadForwardsAsync(resources.Server, CancellationToken.None)) == MappingMatch.Own)
                    return false;
            }
            resources.Port = null;
            resources.ForwardAttempted = false;
            if (resources.Uploaded)
            {
                if (device?.CanSelect != true)
                {
                    log.Write(LogLevel.Warning, "Scrcpy", "scrcpy_artifact_offline",
                        $"Sessão {resources.Target.SessionId:N}. Artefato remoto pendente no transporte original.");
                    return false;
                }
                await transport.RemoveScrcpyArtifactAsync(resources.Server, resources.Id, resources.Target, CancellationToken.None);
                resources.Uploaded = false;
            }
            log.Write(LogLevel.Info, "Scrcpy", "scrcpy_lease_released", $"Sessão {resources.Target.SessionId:N} liberada.");
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or TimeoutException or
                                      OperationCanceledException or System.Net.Sockets.SocketException or System.ComponentModel.Win32Exception)
        {
            log.Write(LogLevel.Warning, "Scrcpy", "scrcpy_cleanup_pending",
                $"Sessão {resources.Target.SessionId:N}. A limpeza pelo transporte original não foi confirmada.");
            return false;
        }
    }

    private async Task VerifyDeviceAsync(AndroidDevice expected, CancellationToken token)
    {
        await adb.DiscoverAsync(token);
        if (adb.ActiveDevice is not { CanSelect: true } current ||
            current.Serial != expected.Serial || current.TransportId != expected.TransportId)
            throw new InvalidOperationException("O Android selecionado mudou antes da operação scrcpy.");
    }

    private async Task CheckApiAsync(AdbServerIdentity server, ulong id, bool camera, CancellationToken token)
    {
        var api = await transport.ReadAndroidApiAsync(server, id, token);
        if (api < (camera ? 31 : 30))
            throw new InvalidOperationException(camera ? "A captura de câmera exige Android 12 (API 31) ou superior."
                : "A captura de microfone exige Android 11 (API 30) ou superior.");
    }

    private static ulong ParseTransport(AndroidDevice device)
    {
        if (!device.CanSelect || !ulong.TryParse(device.TransportId, NumberStyles.None,
                CultureInfo.InvariantCulture, out var id) || id == 0)
            throw new InvalidOperationException("A captura requer um ID de transporte USB autorizado.");
        return id;
    }

    private static MappingMatch Mapping(Resources resources, IReadOnlyList<AdbForwardMapping> rows)
    {
        var local = FormattableString.Invariant($"tcp:{resources.Port}");
        return rows.Where(row => row.Local == local).ToArray() switch
        {
            [] => MappingMatch.Absent,
            [var row] when row.Serial == resources.Device.Serial && row.Remote == resources.Target.RemoteSocket => MappingMatch.Own,
            _ => MappingMatch.Foreign
        };
    }

    private enum MappingMatch { Absent, Foreign, Own }
}
