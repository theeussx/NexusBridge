using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class DisplayTests
{
    [Theory]
    [InlineData(DisplayCodec.Automatic, null, false)]
    [InlineData(DisplayCodec.H264, "h264", true)]
    [InlineData(DisplayCodec.Hevc, "hevc", false)]
    public void SessionPlanPassesCodecAndModeConsent(DisplayCodec codec, string? argument, bool matchResolution)
    {
        const string endpoint = "127.0.0.1:41501";
        var plan = DisplaySession.MakePlan(Worker, endpoint, true, "fixture", new(endpoint), codec, matchResolution);
        Assert.Equal(argument is null ? ["connect", endpoint, "--no-clipboard"] :
            new[] { "connect", endpoint, "--no-clipboard", "--codec", argument }, plan.Arguments);
        Assert.Equal(matchResolution ? "1" : "0", plan.Environment!["USETHATSCREEN_NEXUS_MATCH_RESOLUTION"]);
        Assert.Empty(plan.Environment["USETHATSCREEN_NEXUS_VDD_SESSION"]);
    }

    [Fact]
    public void VirtualOutputCleanupUsesTheSameOwnerAndStoreAsTheMediaProcess()
    {
        var session = Guid.NewGuid();
        const string endpoint = "127.0.0.1:41501";
        var media = DisplaySession.MakePlan(Worker, endpoint, true, "fixture", new(endpoint), virtualOwner: session);
        var cleanup = DisplaySession.MakeVirtualCleanupPlan(Worker, "fixture", session);
        Assert.Equal(session.ToString("N"), media.Environment!["USETHATSCREEN_NEXUS_VDD_SESSION"]);
        Assert.Equal(media.Environment["USETHATSCREEN_NEXUS_VDD_SESSION"],
            cleanup.Environment!["USETHATSCREEN_NEXUS_VDD_SESSION"]);
        Assert.Equal(media.Environment["USETHATSCREEN_STORE"], cleanup.Environment["USETHATSCREEN_STORE"]);
        Assert.Equal(["nexus-vdd-release"], cleanup.Arguments);
        Assert.Equal("nexus-vdd release complete", cleanup.ExpectedOutput);
        Assert.True(cleanup.ExactOutput);
    }

    [Theory]
    [InlineData(true, "detach")]
    [InlineData(false, "restore")]
    public void PersistenceUsesAnExplicitPlanSeparateFromStreaming(bool detach, string command)
    {
        var plan = DisplaySession.MakeIdleVirtualMonitorPlan(Worker, "fixture", detach);
        Assert.Equal(["nexus-vdd-idle", command], plan.Arguments);
        Assert.Equal("nexus-vdd idle configuration saved", plan.ExpectedOutput);
        Assert.Empty(plan.Environment!["USETHATSCREEN_NEXUS_VDD_SESSION"]);
    }

    [Fact]
    public async Task ConnectedSocketIsNotStreamingAndStartupTimeoutStopsTheCli()
    {
        var log = new StructuredLog(null);
        await using var supervisor = new ProcessSupervisor(log);
        const string endpoint = "127.0.0.1:41503";
        var completion = supervisor.Start("display", new ProcessPlan(Worker, ["connect", endpoint, "--no-clipboard"],
            ProcessKind.DisplaySession, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(2),
            Environment: new Dictionary<string, string> { ["USETHATSCREEN_STORE"] = "fixture", ["USETHATSCREEN_NEXUS"] = "1" },
            DisplayProtocol: new DisplayProcessProtocol(endpoint)));
        await WaitForAsync(() => supervisor.GetStatus("display").State == EngineState.Connecting);
        Assert.False(completion.IsCompleted);
        var status = await completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(EngineState.Failed, status.State);
        Assert.Equal(0, status.ExitCode);
        Assert.Contains("Tempo limite", status.Detail);
        Assert.Contains(log.Snapshot(), row => row.Event == "process_failure");
    }

    [Fact]
    public async Task ConnectSelectsUsbAndStartsOnlyDisplayAfterExplicitAction()
    {
        await using var fixture = new SessionFixture();
        await fixture.ConnectAsync();
        Assert.Equal(ConnectionState.Connected, fixture.Session.Snapshot().State);
        Assert.Equal(EngineState.Stopped, fixture.Display.Status.Engine.State);

        await fixture.Session.StartDisplayAsync(audio: false);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);
        var snapshot = fixture.Session.Snapshot();
        Assert.True(snapshot.Display!.ForwardActive);
        Assert.Equal(new(DisplayMode.Mirroring, 1280, 720, 60, false), snapshot.Display.Stream);
        Assert.All(snapshot.Engines.Where(engine => engine.Id != EngineId.Display),
            engine => Assert.Equal(EngineState.Unavailable, engine.State));
        Assert.Contains(fixture.Log.Snapshot(), row => row.Message.Contains("CONFIG stream=1", StringComparison.Ordinal));

        await fixture.Session.StopDisplayAsync();
        Assert.Equal(ConnectionState.Connected, fixture.Session.Snapshot().State);
        Assert.Equal(EngineState.Stopped, fixture.Display.Status.Engine.State);
        Assert.Equal(0, fixture.Display.Status.Engine.ExitCode);
        Assert.False(fixture.Display.Status.ForwardActive);
        Assert.Single(fixture.Transport.Removed);
        Assert.Equal("FOREIGN", Assert.Single(fixture.Transport.Rows).Serial);
    }

    [Fact]
    public async Task CrashCleansLeaseAndRetryUsesNewForwardWithAudioEnabled()
    {
        await using var fixture = new SessionFixture();
        fixture.Transport.Port = 41502;
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Display.Status.Engine.State == EngineState.Failed);
        Assert.Equal(17, fixture.Display.Status.Engine.ExitCode);
        Assert.Equal(ConnectionState.Degraded, fixture.Session.Snapshot().State);
        Assert.Single(fixture.Transport.Removed);

        fixture.Transport.Port = 41501;
        await fixture.Session.RetryAsync(EngineId.Display);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);
        Assert.True(fixture.Display.Status.Stream?.AudioNegotiated);
        await fixture.Session.DisconnectAsync();
        Assert.Equal(ConnectionState.Disconnected, fixture.Session.Snapshot().State);
        Assert.Equal(2, fixture.Transport.Removed.Count);
    }

    [Fact]
    public async Task UsbLossReleasesResourcesAndReconnectionRequiresFreshUserAction()
    {
        await using var fixture = new SessionFixture();
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);

        fixture.Host.Output = [];
        await fixture.Session.MonitorAsync();
        Assert.Equal(ConnectionState.Disconnected, fixture.Session.Snapshot().State);
        Assert.Null(fixture.Session.Snapshot().Device);
        Assert.Single(fixture.Transport.Removed);
        Assert.Equal("FOREIGN", Assert.Single(fixture.Transport.Rows).Serial);

        fixture.Host.Output = [AdbTests.UsbPhone with { TransportId = "99" }];
        await fixture.Session.MonitorAsync();
        await fixture.Session.RetryAsync(EngineId.Display);
        Assert.Null(fixture.Session.Snapshot().Device);
        Assert.Equal(EngineState.Stopped, fixture.Display.Status.Engine.State);
        await fixture.Session.ConnectAsync(AdbTests.UsbPhone.Serial);
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);
        Assert.Equal(99UL, fixture.Transport.CreatedFor);
    }

    [Fact]
    public async Task PairingNeedsExplicitMatchingResponseAndNeverLogsTheCode()
    {
        await using var fixture = new SessionFixture();
        fixture.Transport.Port = 41504;
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Display.Status.PairingCode is not null);
        Assert.Equal(AndroidClientState.Pairing, fixture.Display.Status.Client);
        Assert.Equal(ConnectionState.Connecting, fixture.Session.Snapshot().State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Session.ConfirmPairingAsync("654321", true));
        await fixture.Session.ConfirmPairingAsync("123456", true);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);
        Assert.Null(fixture.Display.Status.PairingCode);
        Assert.DoesNotContain(fixture.Log.Snapshot(), row => row.Message.Contains("123456", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PairingRejectionAndRetryDoNotReuseTheLease()
    {
        await using var fixture = new SessionFixture();
        fixture.Transport.Port = 41504;
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Display.Status.PairingCode is not null);
        await fixture.Session.ConfirmPairingAsync("123456", false);
        await WaitForAsync(() => fixture.Display.Status.Engine.State == EngineState.Failed);
        Assert.Equal(29, fixture.Display.Status.Engine.ExitCode);
        Assert.Single(fixture.Transport.Removed);
        Assert.Equal(ConnectionState.Degraded, fixture.Session.Snapshot().State);
        fixture.Transport.Port = 41501;
        await fixture.Session.RetryAsync(EngineId.Display);
        await WaitForAsync(() => fixture.Session.Snapshot().State == ConnectionState.Streaming);
        await fixture.Session.StopDisplayAsync();
        Assert.Equal(2, fixture.Transport.Removed.Count);
    }

    [Fact]
    public async Task RetryRejectsReplacedTransportEvenWhenSerialMatches()
    {
        await using var fixture = new SessionFixture();
        fixture.Transport.Port = 41502;
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Display.Status.Engine.State == EngineState.Failed);
        fixture.Host.Output = [AdbTests.UsbPhone with { TransportId = "99" }];
        await fixture.Session.RetryAsync(EngineId.Display);
        Assert.Null(fixture.Session.Snapshot().Device);
        Assert.Equal(EngineState.Failed, fixture.Display.Status.Engine.State);
        Assert.Single(fixture.Transport.Removed);
    }

    [Fact]
    public async Task MissingCliDoesNotCreateAForward()
    {
        await using var fixture = new SessionFixture(executable: "");
        await fixture.ConnectAsync();
        await fixture.Session.StartDisplayAsync(audio: true);
        await WaitForAsync(() => fixture.Display.Status.Engine.State == EngineState.Failed);
        Assert.Contains("NEXUSBRIDGE_DISPLAY_CLI", fixture.Display.Status.Engine.Detail);
        Assert.Equal(0UL, fixture.Transport.CreatedFor);
    }

    private static string Worker => Path.Combine(AppContext.BaseDirectory,
        OperatingSystem.IsWindows() ? "NexusBridge.TestWorker.exe" : "NexusBridge.TestWorker");

    private static async Task WaitForAsync(Func<bool> predicate)
    {
        using var token = new CancellationTokenSource(TimeSpan.FromSeconds(18));
        while (!predicate())
            await Task.Delay(25, token.Token);
    }

    private sealed class SessionFixture : IAsyncDisposable
    {
        internal AdbTests.FakeAdb Host { get; } = new() { Output = [AdbTests.UsbPhone] };
        internal ForwardTests.FakeForward Transport { get; } = new();
        internal StructuredLog Log { get; } = new(null);
        internal DisplaySession Display { get; }
        internal ConnectionSession Session { get; }
        private readonly ProcessSupervisor _supervisor;

        internal SessionFixture(string? executable = null)
        {
            var adb = new AdbManager(Host, Log);
            _supervisor = new ProcessSupervisor(Log);
            Display = new DisplaySession(_supervisor, new AdbForwardBroker(adb, Transport, Log), Log,
                executable ?? Worker, Path.Combine(Path.GetTempPath(), "NexusBridge.Tests", "unused-host.json"));
            Session = new ConnectionSession(adb, new PlannedEngines(), Log, Display);
        }

        internal async Task ConnectAsync()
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

    private sealed class PlannedEngines : IEngineController
    {
        public EngineStatus GetStatus(EngineId engine) => new(engine, EngineState.Unavailable, "planned");
        public void Start(EngineId engine, AndroidDevice device) => throw new InvalidOperationException("Unexpected engine start.");
        public Task StopAsync(EngineId engine) => throw new InvalidOperationException("Unexpected engine stop.");
    }
}
