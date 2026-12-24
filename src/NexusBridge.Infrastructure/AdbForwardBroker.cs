using System.Globalization;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed record AdbServerIdentity(int Pid, long StartTimeUtcTicks);
public sealed record AdbForwardMapping(string Serial, string Local, string Remote);

public interface IAdbForwardTransport
{
    AdbServerIdentity ConfirmedServer { get; }
    Task<string> CreateDisplayForwardAsync(AdbServerIdentity server, ulong transportId, CancellationToken token);
    Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(AdbServerIdentity server, CancellationToken token);
    Task RemoveDisplayForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token);
    void VerifyLoopbackListener(AdbServerIdentity server, ushort localPort);
}

public sealed record AdbForwardLease(Guid SessionId, Guid LeaseId, AndroidDevice Device, AdbServerIdentity Server,
    ushort LocalPort)
{
    public const ushort RemotePort = 47820;
    public string Endpoint => FormattableString.Invariant($"127.0.0.1:{LocalPort}");
}

public sealed class AdbForwardBroker(IAdbManager adb, IAdbForwardTransport transport, IEventLog log)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, AdbForwardLease> _leases = [];
    private readonly HashSet<Guid> _cleanupPending = [];

    public async Task<AdbForwardLease> CreateAsync(Guid sessionId, AndroidDevice device, CancellationToken token)
    {
        if (sessionId == Guid.Empty || !ulong.TryParse(device.TransportId, NumberStyles.None,
                CultureInfo.InvariantCulture, out var id) || id == 0)
            throw new InvalidOperationException("A sessão de tela requer um ID de transporte USB válido.");

        await _gate.WaitAsync(token);
        try
        {
            // A previous failure can leave a lease pending even when Start never returned it.
            if (_leases.Keys.Any(key => !_cleanupPending.Contains(key)))
                throw new InvalidOperationException("Uma sessão já possui o encaminhamento de tela.");
            foreach (var key in _cleanupPending.ToArray())
                if (!await ReleaseCoreAsync(_leases[key]))
                    throw new InvalidOperationException("O encaminhamento anterior ainda não teve a limpeza confirmada.");

            await VerifySelectionAsync(device, token);
            var server = transport.ConfirmedServer;
            token.ThrowIfCancellationRequested();

            // Complete an in-flight mutation even if the UI cancels, to retain the allocated port.
            string rawPort;
            try
            {
                rawPort = await transport.CreateDisplayForwardAsync(server, id, CancellationToken.None);
            }
            catch (Exception exception) when (exception is IOException or TimeoutException or System.Net.Sockets.SocketException)
            {
                log.Write(LogLevel.Warning, "ADB", "forward_allocation_failed", exception.Message);
                throw;
            }

            if (!ushort.TryParse(rawPort, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
            {
                log.Write(LogLevel.Error, "ADB", "forward_port_invalid",
                    "O ADB não informou uma porta válida. Não foi possível atribuir uma concessão.");
                throw new IOException("Porta local inválida retornada pelo ADB.");
            }

            var lease = new AdbForwardLease(sessionId, Guid.NewGuid(), device, server, port);
            _leases.Add(lease.LeaseId, lease);
            try
            {
                var rows = await transport.ReadForwardsAsync(server, token);
                if (FindMapping(lease, rows) != Mapping.Own)
                    throw new IOException("O encaminhamento ADB não corresponde ao destino solicitado.");
                transport.VerifyLoopbackListener(server, port);
                await VerifySelectionAsync(device, token);
                if (transport.ConfirmedServer != server)
                    throw new IOException("O servidor ADB mudou durante a concessão.");
                log.Write(LogLevel.Info, "ADB", "forward_created", $"Sessão {sessionId:N}, porta local {port}.");
                return lease;
            }
            catch
            {
                await ReleaseCoreAsync(lease);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> ReleaseAsync(Guid sessionId)
    {
        await _gate.WaitAsync();
        try
        {
            var owned = _leases.Values.SingleOrDefault(lease => lease.SessionId == sessionId);
            return owned is null || await ReleaseCoreAsync(owned);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task VerifySelectionAsync(AndroidDevice expected, CancellationToken token)
    {
        await adb.DiscoverAsync(token);
        var current = adb.ActiveDevice;
        if (current is null || !current.CanSelect || current.Serial != expected.Serial ||
            current.TransportId != expected.TransportId)
            throw new InvalidOperationException("O transporte USB selecionado mudou. Confirme o dispositivo novamente.");
    }

    private async Task<bool> ReleaseCoreAsync(AdbForwardLease lease)
    {
        _cleanupPending.Add(lease.LeaseId);
        try
        {
            if (transport.ConfirmedServer != lease.Server)
            {
                Forget(lease, "forward_server_changed", "O servidor original encerrou. O novo servidor foi preservado.");
                return true;
            }

            var devices = await adb.DiscoverAsync(CancellationToken.None);
            var mapping = FindMapping(lease, await transport.ReadForwardsAsync(lease.Server, CancellationToken.None));
            if (mapping != Mapping.Own)
            {
                Forget(lease, "forward_absent_or_changed", "O encaminhamento saiu da lista ou mudou de proprietário.");
                return true;
            }

            if (devices.Any(d => d.Serial == lease.Device.Serial &&
                (d.TransportId != lease.Device.TransportId || d.State == DeviceState.Unavailable)))
            {
                Forget(lease, "forward_transport_replaced", "O serial reapareceu em outro transporte. O mapeamento foi preservado.");
                return true;
            }

            if (!devices.Any(d => d.CanSelect && d.Serial == lease.Device.Serial &&
                d.TransportId == lease.Device.TransportId))
                log.Write(LogLevel.Warning, "ADB", "forward_cleanup_offline", "Tentando limpar pelo ID de transporte original.");

            var id = ulong.Parse(lease.Device.TransportId!, CultureInfo.InvariantCulture);
            try
            {
                await transport.RemoveDisplayForwardAsync(lease.Server, id, lease.LocalPort, CancellationToken.None);
            }
            catch (IOException)
            {
                // Disconnect can remove the forward on the server before this request is handled.
                if (FindMapping(lease, await transport.ReadForwardsAsync(lease.Server, CancellationToken.None)) == Mapping.Own)
                    throw;
            }

            if (FindMapping(lease, await transport.ReadForwardsAsync(lease.Server, CancellationToken.None)) == Mapping.Own)
                throw new IOException("O encaminhamento ainda aparece na lista do ADB.");

            Forget(lease, "forward_released", $"Sessão {lease.SessionId:N}, porta local {lease.LocalPort} liberada.");
            return true;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or TimeoutException
                                           or System.Net.Sockets.SocketException or System.ComponentModel.Win32Exception)
        {
            log.Write(LogLevel.Warning, "ADB", "forward_cleanup_pending",
                $"Sessão {lease.SessionId:N}. {exception.Message}");
            return false;
        }
    }

    private void Forget(AdbForwardLease lease, string key, string detail)
    {
        _leases.Remove(lease.LeaseId);
        _cleanupPending.Remove(lease.LeaseId);
        log.Write(key == "forward_released" ? LogLevel.Info : LogLevel.Warning, "ADB", key, detail);
    }

    private static Mapping FindMapping(AdbForwardLease lease, IReadOnlyList<AdbForwardMapping> rows)
    {
        var local = FormattableString.Invariant($"tcp:{lease.LocalPort}");
        var remote = FormattableString.Invariant($"tcp:{AdbForwardLease.RemotePort}");
        var forPort = rows.Where(row => row.Local == local).ToArray();
        return forPort.Length switch
        {
            0 => Mapping.Absent,
            1 when forPort[0].Serial == lease.Device.Serial && forPort[0].Remote == remote => Mapping.Own,
            _ => Mapping.Changed
        };
    }

    private enum Mapping { Own, Absent, Changed }
}
