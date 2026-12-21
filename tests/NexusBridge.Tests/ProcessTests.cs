using System.Runtime.InteropServices;
using NexusBridge.Abstractions;
using NexusBridge.Infrastructure;
using NexusBridge.TestWorker;

namespace NexusBridge.Tests;

public sealed class ProcessTests
{
    [Fact]
    public async Task WorkerStartsConfirmsAndStopsCooperativelyWithBothLogs()
    {
        var log = new StructuredLog(null);
        await using var supervisor = new ProcessSupervisor(log);
        var completion = supervisor.Start("display", Plan("wait"));

        await WaitForAsync(() => supervisor.GetStatus("display").State == EngineState.Ready);
        Assert.False(completion.IsCompleted);
        Assert.NotNull(supervisor.GetStatus("display").Pid);
        await supervisor.StopAsync("display");
        var terminal = await completion;

        Assert.Equal(EngineState.Stopped, terminal.State);
        Assert.Equal(0, terminal.ExitCode);
        Assert.Contains(log.Snapshot(), row => row.Event == "stdout" && row.Message == "fixture stdout");
        Assert.Contains(log.Snapshot(), row => row.Event == "stderr" && row.Message == "fixture stderr");
    }

    [Fact]
    public async Task CameraCrashLeavesDisplayAndAudioRunningAndCameraCanRecover()
    {
        await using var supervisor = new ProcessSupervisor(new StructuredLog(null));
        _ = supervisor.Start("display", Plan("wait"));
        _ = supervisor.Start("audio", Plan("wait"));
        var crash = await supervisor.Start("camera", Plan("crash")).WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(EngineState.Failed, crash.State);
        Assert.Equal(17, crash.ExitCode);
        await WaitForAsync(() => supervisor.GetStatus("display").State == EngineState.Ready &&
            supervisor.GetStatus("audio").State == EngineState.Ready);
        var originalDisplay = supervisor.GetStatus("display").Pid;
        var originalAudio = supervisor.GetStatus("audio").Pid;
        _ = supervisor.Start("camera", Plan("wait"));
        await WaitForAsync(() => supervisor.GetStatus("camera").State == EngineState.Ready);

        Assert.Equal(originalDisplay, supervisor.GetStatus("display").Pid);
        Assert.Equal(originalAudio, supervisor.GetStatus("audio").Pid);
    }

    [Fact]
    public async Task StopEscalatesWhenWorkerIgnoresRequest()
    {
        var log = new StructuredLog(null);
        await using var supervisor = new ProcessSupervisor(log);
        var completion = supervisor.Start("camera", Plan("ignore-stop") with { StopTimeout = TimeSpan.FromMilliseconds(200) });

        await WaitForAsync(() => supervisor.GetStatus("camera").State == EngineState.Ready);
        await supervisor.StopAsync("camera");

        Assert.Equal(EngineState.Stopped, (await completion).State);
        Assert.Contains(log.Snapshot(), row => row.Event == "stop_fallback");
    }

    [Fact]
    public async Task WrongWorkerProtocolTimesOutRatherThanClaimingReady()
    {
        await using var supervisor = new ProcessSupervisor(new StructuredLog(null));
        var result = await supervisor.Start("audio", Plan("wrong-version") with
        {
            StartupTimeout = TimeSpan.FromSeconds(1),
            StopTimeout = TimeSpan.FromMilliseconds(150)
        }).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(EngineState.Failed, result.State);
        Assert.Contains("limite", result.Detail);
    }

    [Fact]
    public async Task ExplicitStreamingEventPromotesReadyWorker()
    {
        await using var supervisor = new ProcessSupervisor(new StructuredLog(null));
        _ = supervisor.Start("display", Plan("streaming"));
        await WaitForAsync(() => supervisor.GetStatus("display").State == EngineState.Streaming);
        Assert.NotNull(supervisor.GetStatus("display").Pid);
    }

    [Fact]
    public async Task VerifiedProbeIsNotAReadyWorker()
    {
        await using var supervisor = new ProcessSupervisor(new StructuredLog(null));
        var result = await supervisor.Start("display", Plan("probe") with
        {
            Kind = ProcessKind.Probe,
            StartMessage = null,
            ExpectedOutput = "connect HOST[:PORT]"
        }).WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(EngineState.Verified, result.State);
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public async Task WorkerCanReadItsAssignedDeviceButCannotControlTheAdbServer()
    {
        var log = new StructuredLog(null);
        await using var supervisor = new ProcessSupervisor(log);
        var fake = new AdbTests.FakeAdb { Output = [AdbTests.UsbPhone] };
        var adb = new NexusBridge.Core.AdbManager(fake, log);
        await adb.InitializeAsync(default);
        var device = await adb.SelectAsync("TEST001", default);
        var engines = new EngineController(supervisor, log, adb,
            new Dictionary<EngineId, EngineConfiguration> { [EngineId.Camera] = new(Plan("request-device"), "") });

        engines.Start(EngineId.Camera, device);
        await WaitForAsync(() => engines.GetStatus(EngineId.Camera).State == EngineState.Ready);
        await engines.StopAsync(EngineId.Camera);

        Assert.Equal(0, engines.GetStatus(EngineId.Camera).ExitCode);
        Assert.Contains(log.Snapshot(), row => row.Event == "adb_operation_denied");
    }

    internal static ProcessPlan Plan(string mode)
    {
        var host = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..",
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        var runtime = Path.Combine(AppContext.BaseDirectory, "NexusBridge.Tests.runtimeconfig.json");
        var deps = Path.Combine(AppContext.BaseDirectory, "NexusBridge.Tests.deps.json");
        return new ProcessPlan(host, ["exec", "--runtimeconfig", runtime, "--depsfile", deps,
            typeof(Fixture).Assembly.Location, mode], ProcessKind.Worker, TimeSpan.FromSeconds(10),
            TimeSpan.FromMilliseconds(750), StartMessage: """{"protocol":1,"command":"start"}""");
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (!condition())
            await Task.Delay(20, deadline.Token);
    }
}
