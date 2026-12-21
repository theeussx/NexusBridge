using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class SessionTests
{
    [Fact]
    public async Task SessionWaitsForConfirmedWorkersAndDetectsUsbDisconnect()
    {
        var (session, host, engines) = Create();
        Assert.Equal(ConnectionState.Disconnected, session.Snapshot().State);

        await session.DiscoverAsync();
        await session.ConnectAsync("TEST001");
        Assert.Equal(ConnectionState.Connecting, session.Snapshot().State);
        Assert.Equal("TEST001", session.Snapshot().Device?.Serial);

        engines.SetAll(EngineState.Ready);
        Assert.Equal(ConnectionState.Connected, session.Snapshot().State);
        engines.Values[EngineId.Camera] = EngineState.Streaming;
        Assert.Equal(ConnectionState.Streaming, session.Snapshot().State);
        engines.Values[EngineId.Camera] = EngineState.Failed;
        Assert.Equal(ConnectionState.Degraded, session.Snapshot().State);
        Assert.Equal(EngineState.Ready, engines.Values[EngineId.Display]);
        Assert.Equal(EngineState.Ready, engines.Values[EngineId.Audio]);

        host.Output = [];
        await session.MonitorAsync();
        Assert.Equal(ConnectionState.Disconnected, session.Snapshot().State);
        Assert.Null(session.Snapshot().Device);
        Assert.All(engines.Values.Values, state => Assert.Equal(EngineState.Stopped, state));
    }

    [Fact]
    public async Task ManualRetryTargetsOnlyFailedEngineAndDisconnectClearsSession()
    {
        var (session, _, engines) = Create();
        await session.DiscoverAsync();
        await session.ConnectAsync("TEST001");
        engines.SetAll(EngineState.Ready);
        engines.Values[EngineId.Camera] = EngineState.Failed;

        await session.RetryAsync(EngineId.Camera);

        Assert.Equal(EngineState.Starting, engines.Values[EngineId.Camera]);
        Assert.Equal(EngineState.Ready, engines.Values[EngineId.Display]);
        Assert.Equal(EngineState.Ready, engines.Values[EngineId.Audio]);

        await session.DisconnectAsync();
        Assert.Equal(ConnectionState.Disconnected, session.Snapshot().State);
        Assert.Null(session.Snapshot().Device);
    }

    [Fact]
    public async Task AdbFailureSetsErrorAndExplicitDiscoveryRecovers()
    {
        var (session, host, _) = Create();
        host.Fail = true;

        await session.DiscoverAsync();
        Assert.Equal(ConnectionState.Error, session.Snapshot().State);

        host.Fail = false;
        await session.DiscoverAsync();
        Assert.Equal(ConnectionState.Disconnected, session.Snapshot().State);
        Assert.Single(session.Snapshot().Devices);
    }

    [Fact]
    public void VerificationOfDisplayExecutableNeverClaimsConnection()
    {
        var result = ConnectionSession.ResolveEngineState([
            new(EngineId.Display, EngineState.Verified, ""),
            new(EngineId.Camera, EngineState.Unavailable, ""),
            new(EngineId.Audio, EngineState.Unavailable, "")
        ]);

        Assert.Equal(ConnectionState.Degraded, result.State);
    }

    private static (ConnectionSession Session, AdbTests.FakeAdb Host, FakeEngines Engines) Create()
    {
        var host = new AdbTests.FakeAdb { Output = [AdbTests.UsbPhone] };
        var log = new StructuredLog(null);
        var engines = new FakeEngines();
        return (new ConnectionSession(new AdbManager(host, log), engines, log), host, engines);
    }

    private sealed class FakeEngines : IEngineController
    {
        internal Dictionary<EngineId, EngineState> Values { get; } =
            Enum.GetValues<EngineId>().ToDictionary(id => id, _ => EngineState.Stopped);
        public EngineStatus GetStatus(EngineId engine) => new(engine, Values[engine], "");
        public void Start(EngineId engine, AndroidDevice device) => Values[engine] = EngineState.Starting;
        public Task StopAsync(EngineId engine)
        {
            Values[engine] = EngineState.Stopped;
            return Task.CompletedTask;
        }

        internal void SetAll(EngineState state)
        {
            foreach (var id in Enum.GetValues<EngineId>())
                Values[id] = state;
        }
    }
}
