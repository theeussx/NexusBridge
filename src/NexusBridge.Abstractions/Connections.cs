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

public enum EngineState { Unavailable, Stopped, Starting, Running, Verified, Ready, Streaming, Stopping, Failed, Connecting }

public sealed record EngineStatus(EngineId Id, EngineState State, string Detail, int? ExitCode = null,
    int? ProcessId = null);

public interface IEngineController
{
    EngineStatus GetStatus(EngineId engine);
    void Start(EngineId engine, AndroidDevice device);
    Task StopAsync(EngineId engine);
}

public enum AndroidClientState { AwaitingApp, Connecting, Pairing, Negotiating, Responding, Confirmed }
public enum DisplayMode { Unknown, Mirroring, VirtualMonitor }
public enum DisplayCodec { Automatic, H264, Hevc }

public sealed record DisplayStream(DisplayMode Mode, int Width, int Height, int RefreshRate, bool AudioNegotiated);

public sealed record DisplaySessionStatus(EngineStatus Engine, AndroidClientState Client,
    bool ForwardActive = false, bool CleanupPending = false, bool? VirtualMonitorEnumerated = null,
    bool AudioRequested = true, DisplayStream? Stream = null, string? PairingCode = null,
    bool? VirtualDriverInstalled = null, DisplayCodec Codec = DisplayCodec.Automatic,
    bool MatchVirtualResolution = false, bool ManageVirtualMonitor = false, bool VirtualMonitorCleanupPending = false);

public interface IDisplaySession
{
    DisplaySessionStatus Status { get; }
    bool UsesSavedIdleMonitorConfiguration { get; }
    void Start(AndroidDevice device, bool audio, DisplayCodec codec = DisplayCodec.Automatic,
        bool matchVirtualResolution = false, bool manageVirtualMonitor = false);
    Task StopAsync();
    Task ConfigureIdleVirtualMonitorAsync(bool detach, CancellationToken cancellationToken);
    Task ConfirmPairingAsync(string code, bool matches, CancellationToken cancellationToken);
}
