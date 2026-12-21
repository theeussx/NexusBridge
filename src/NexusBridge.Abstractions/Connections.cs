namespace NexusBridge.Abstractions;

public enum ConnectionState
{
    Disconnected, Discovering, Connecting, Connected, Streaming, Degraded, Disconnecting, Error
}

public enum DeviceState
{
    Available, Unauthorized, Offline, Unavailable
}

public sealed record AndroidDevice(
    string Serial, string Name, DeviceState State, bool IsUsb, string Reason, string? TransportId)
{
    public bool CanSelect => IsUsb && State == DeviceState.Available;
}

public interface IAdbManager
{
    AndroidDevice? ActiveDevice { get; }
    Task InitializeAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AndroidDevice>> DiscoverAsync(CancellationToken cancellationToken);
    Task<AndroidDevice> SelectAsync(string serial, CancellationToken cancellationToken);
    void Release();
}

public enum EngineId { Display, Camera, Audio }

public enum EngineState { Unavailable, Stopped, Starting, Running, Verified, Ready, Streaming, Stopping, Failed }

public sealed record EngineStatus(EngineId Id, EngineState State, string Detail, int? ExitCode = null,
    int? ProcessId = null);

public interface IEngineController
{
    EngineStatus GetStatus(EngineId engine);
    void Start(EngineId engine, AndroidDevice device);
    Task StopAsync(EngineId engine);
}
