using NexusBridge.Abstractions;

namespace NexusBridge.Core;

public interface IAdbHost
{
    Task EnsureStartedAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AndroidDevice>> ReadDevicesAsync(CancellationToken cancellationToken);
}

public sealed class AdbManager(IAdbHost host, IEventLog log) : IAdbManager
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AndroidDevice? _activeDevice;

    public AndroidDevice? ActiveDevice => Volatile.Read(ref _activeDevice);

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await host.EnsureStartedAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<AndroidDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var devices = CheckIdentities(await host.ReadDevicesAsync(cancellationToken));
            if (ActiveDevice is { } active)
            {
                var stillAvailable = devices.SingleOrDefault(d => d.Serial == active.Serial &&
                    d.CanSelect && d.TransportId == active.TransportId);
                var previous = Interlocked.CompareExchange(ref _activeDevice, stillAvailable, active);
                if (ReferenceEquals(previous, active) && stillAvailable is null)
                    log.Write(LogLevel.Warning, "ADB", "device_lost", "O transporte USB selecionado deixou de estar disponível.");
            }
            return devices;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<AndroidDevice> SelectAsync(string serial, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var devices = CheckIdentities(await host.ReadDevicesAsync(cancellationToken));
            var device = devices.SingleOrDefault(d => d.Serial == serial && d.CanSelect)
                ?? throw new InvalidOperationException("O dispositivo selecionado deixou de estar disponível por USB.");
            Volatile.Write(ref _activeDevice, device);
            log.Write(LogLevel.Info, "ADB", "device_selected", "Transporte USB confirmado para a sessão.");
            return device;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Release() => Volatile.Write(ref _activeDevice, null);

    private static IReadOnlyList<AndroidDevice> CheckIdentities(IReadOnlyList<AndroidDevice> devices)
    {
        return devices.Where(d => d.IsUsb).GroupBy(d => d.Serial, StringComparer.Ordinal)
            .Select(group =>
            {
                var device = group.First();
                if (group.Count() > 1)
                    return device with { State = DeviceState.Unavailable, Reason = "Serial USB ambíguo" };
                if (device.CanSelect &&
                    (string.IsNullOrWhiteSpace(device.Serial) || string.IsNullOrWhiteSpace(device.TransportId)))
                    return device with { State = DeviceState.Unavailable, Reason = "ADB não informou serial ou ID de transporte" };
                return device;
            }).ToArray();
    }
}
