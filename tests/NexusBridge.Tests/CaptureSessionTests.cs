using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class CaptureSessionTests
{
    [Fact]
    public async Task BothSensorsShareOneLeaseAndDisablingOneReconfiguresWithoutStoppingDisplay()
    {
        await using var harness = new Harness();
        await harness.ConnectAsync();
        await harness.Session.ChangeCaptureAsync(EngineId.Camera, true, CameraFacing.Front, 100);
        await UntilAsync(() => harness.Capture.Status.Camera.Engine.State == EngineState.Streaming);
        Assert.Equal(EngineState.Stopped, harness.Capture.Status.Microphone.Engine.State);
        Assert.Equal(CameraFacing.Front, harness.Broker.Opened[0].Camera);

        await harness.Session.ChangeCaptureAsync(EngineId.Audio, true, CameraFacing.Back, 110);
        await UntilAsync(() => harness.Capture.Status.Microphone.Engine.State == EngineState.Streaming);
        Assert.Equal(new CaptureSelection(CameraFacing.Front, true, 110), harness.Broker.Opened[1]);
        Assert.Equal(1, harness.Broker.Live);
        Assert.Equal(1, harness.Broker.Released);
        Assert.Equal(EngineState.Streaming, harness.Capture.Status.Camera.Engine.State);
        Assert.Equal(0.4, harness.Capture.Status.Microphone.Level);

        await harness.Session.ChangeCaptureAsync(EngineId.Camera, false, CameraFacing.Front, 110);
        await UntilAsync(() => harness.Capture.Status.Microphone.Engine.State == EngineState.Streaming);
        Assert.Equal(new CaptureSelection(null, true, 110), harness.Broker.Opened[2]);
        Assert.Equal(EngineState.Stopped, harness.Capture.Status.Camera.Engine.State);
        Assert.Equal(EngineState.Streaming, harness.Display.Status.Engine.State);
        Assert.Equal(0, harness.Display.Stops);
    }

    [Theory]
    [InlineData(41601, EngineId.Camera)]
    [InlineData(41602, EngineId.Audio)]
    public async Task SinkFailurePreservesTheOtherSensorAndDisplay(int port, EngineId failed)
    {
        await using var harness = new Harness();
        await harness.ConnectAsync();
        harness.Broker.Port = (ushort)port;
        await harness.Session.ChangeCaptureAsync(EngineId.Camera, true, CameraFacing.Back, 100);
        await harness.Session.ChangeCaptureAsync(EngineId.Audio, true, CameraFacing.Back, 100);
        await UntilAsync(() => harness.Capture.Status.Camera.Engine.State is EngineState.Streaming or EngineState.Failed &&
            harness.Capture.Status.Microphone.Engine.State is EngineState.Streaming or EngineState.Failed);
        var state = harness.Session.Snapshot();
        Assert.Equal(EngineState.Failed, state.Engines.Single(x => x.Id == failed).State);
        Assert.Equal(EngineState.Streaming, state.Engines.Single(x => x.Id == (failed == EngineId.Audio ? EngineId.Camera : EngineId.Audio)).State);
        Assert.Equal(ConnectionState.Degraded, state.State);
        Assert.Equal(EngineState.Streaming, state.Display!.Engine.State);
    }

    [Fact]
    public async Task MissingCameraPreflightDoesNotRecreateAnActiveMicrophone()
    {
        await using var harness = new Harness(cameraRegistered: false);
        await harness.ConnectAsync();
        await harness.Session.ChangeCaptureAsync(EngineId.Audio, true, CameraFacing.Back, 100);
        await UntilAsync(() => harness.Capture.Status.Microphone.Engine.State == EngineState.Streaming);
        await harness.Session.ChangeCaptureAsync(EngineId.Camera, true, CameraFacing.Back, 100);
        Assert.Equal(EngineState.Unavailable, harness.Capture.Status.Camera.Engine.State);
        Assert.Equal(EngineState.Streaming, harness.Capture.Status.Microphone.Engine.State);
        Assert.Single(harness.Broker.Opened);
    }

    [Fact]
    public async Task UsbLossReleasesCaptureAndDoesNotRestoreConsentOnReconnect()
    {
        await using var harness = new Harness();
        await harness.ConnectAsync();
        await harness.Session.ChangeCaptureAsync(EngineId.Audio, true, CameraFacing.Back, 100);
        await UntilAsync(() => harness.Capture.Status.Microphone.Engine.State == EngineState.Streaming);
        harness.Host.Output = [];
        await harness.Session.MonitorAsync();
        Assert.Equal(0, harness.Broker.Live);
        Assert.Equal(1, harness.Display.Stops);
        harness.Host.Output = [AdbTests.UsbPhone with { TransportId = "92" }];
        await harness.Session.MonitorAsync();
        await harness.Session.ConnectAsync(AdbTests.UsbPhone.Serial);
        Assert.Equal(EngineState.Stopped, harness.Capture.Status.Microphone.Engine.State);
        Assert.Single(harness.Broker.Opened);
    }

    [Fact]
    public async Task UnexpectedWorkerExitReleasesLeaseWithoutStoppingDisplay()
    {
        await using var harness = new Harness();
        await harness.ConnectAsync();
        harness.Broker.Port = 41603;
        await harness.Session.ChangeCaptureAsync(EngineId.Audio, true, CameraFacing.Back, 100);
        await UntilAsync(() => harness.Capture.Status.Microphone.Engine.State == EngineState.Failed);
        Assert.Equal(0, harness.Broker.Live);
        Assert.Equal(1, harness.Broker.Released);
        Assert.Equal(0, harness.Display.Stops);
    }

    private static async Task UntilAsync(Func<bool> predicate)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (!predicate()) await Task.Delay(20, deadline.Token);
    }

    private sealed class Harness : IAsyncDisposable
    {
        public AdbTests.FakeAdb Host { get; } = new() { Output = [AdbTests.UsbPhone] };
        public RecordingDisplay Display { get; } = new();
        public BrokerFixture Broker { get; } = new();
        public CaptureSession Capture { get; }
        public ConnectionSession Session { get; }
        private readonly ProcessSupervisor _supervisor;

        public Harness(bool cameraRegistered = true)
        {
            var log = new StructuredLog(null);
            _supervisor = new ProcessSupervisor(log);
            var worker = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "NexusBridge.TestWorker.exe" : "NexusBridge.TestWorker");
            Capture = new CaptureSession(_supervisor, Broker, log, worker, "fixture-camera", _ => cameraRegistered);
            Session = new ConnectionSession(new AdbManager(Host, log), new NoEngines(), log, Display, Capture);
        }

        public async Task ConnectAsync()
        {
            await Session.DiscoverAsync();
            await Session.ConnectAsync(AdbTests.UsbPhone.Serial);
        }

        public async ValueTask DisposeAsync()
        {
            await Session.DisconnectAsync();
            await _supervisor.DisposeAsync();
        }
    }

    private sealed class RecordingDisplay : IDisplaySession
    {
        public int Stops { get; private set; }
        public bool UsesSavedIdleMonitorConfiguration => false;
        public DisplaySessionStatus Status => new(new EngineStatus(EngineId.Display,
            Stops == 0 ? EngineState.Streaming : EngineState.Stopped, "fixture"), AndroidClientState.Confirmed);
        public void Start(AndroidDevice device, bool audio, DisplayCodec codec = DisplayCodec.Automatic,
            bool matchVirtualResolution = false, bool manageVirtualMonitor = false) { }
        public Task StopAsync() { Stops++; return Task.CompletedTask; }
        public Task ConfigureIdleVirtualMonitorAsync(bool detach, CancellationToken token) => Task.CompletedTask;
        public Task ConfirmPairingAsync(string code, bool matches, CancellationToken token) => Task.CompletedTask;
    }

    private sealed class NoEngines : IEngineController
    {
        public EngineStatus GetStatus(EngineId engine) => new(engine, EngineState.Stopped, "fixture");
        public void Start(EngineId engine, AndroidDevice device) => throw new InvalidOperationException();
        public Task StopAsync(EngineId engine) => throw new InvalidOperationException();
    }

    private sealed class BrokerFixture : IScrcpySessionBroker
    {
        public List<CaptureSelection> Opened { get; } = [];
        public int Live { get; private set; }
        public int Released { get; private set; }
        public ushort Port { get; set; } = 41600;
        public Task VerifySupportAsync(AndroidDevice device, EngineId engine, CancellationToken token) => Task.CompletedTask;
        public Task<ScrcpySessionLease> OpenAsync(AndroidDevice device, CaptureSelection selection, CancellationToken token)
        {
            Assert.Equal(0, Live);
            Live++;
            Opened.Add(selection);
            return Task.FromResult(new ScrcpySessionLease(new ScrcpyTarget(Guid.NewGuid(), 7), device, 7,
                new AdbServerIdentity(1, 2), Port, new Remote()));
        }
        public Task<bool> ReleaseAsync(ScrcpySessionLease? lease)
        {
            if (lease is not null)
            {
                lease.Process.Dispose();
                Released++;
                Live--;
            }
            return Task.FromResult(true);
        }
    }

    private sealed class Remote : IScrcpyProcess
    {
        private readonly TaskCompletionSource<int> _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<int> Exit => _exit.Task;
        public void Dispose() => _exit.TrySetResult(0);
    }
}
