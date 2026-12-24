namespace NexusBridge.Abstractions;

public enum CameraFacing { Back, Front }

public sealed record CaptureSelection(CameraFacing? Camera = null, bool Microphone = false, int Gain = 100)
{
    public bool Any => Camera is not null || Microphone;
    public bool Includes(EngineId engine) => engine switch
    {
        EngineId.Camera => Camera is not null,
        EngineId.Audio => Microphone,
        _ => false
    };
}

public sealed record PeripheralStatus(EngineStatus Engine, bool Requested = false, bool Capturing = false,
    bool EndpointReady = false, bool? ConsumerAttached = null, int? Width = null, int? Height = null,
    double? Fps = null, double Level = 0, bool Limiting = false);

public sealed record CaptureSnapshot(CaptureSelection Selection, PeripheralStatus Camera, PeripheralStatus Microphone,
    bool ScrcpyAttached = false, bool CleanupPending = false);

public interface ICaptureSession
{
    CaptureSnapshot Status { get; }
    Task ChangeAsync(AndroidDevice device, EngineId engine, bool start, CameraFacing facing, int gain, CancellationToken token);
    Task SetGainAsync(int gain, CancellationToken token);
    Task StopAsync();
}
