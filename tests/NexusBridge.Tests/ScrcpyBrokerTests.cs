using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class ScrcpyBrokerTests
{
    [Fact]
    public async Task CreatesTypedLeaseAndReleasesOnlyItsProcessForwardAndArtifact()
    {
        var (broker, _, backend) = await CreateAsync();
        var mode = new CaptureSelection(CameraFacing.Front, true);
        var lease = await broker.OpenAsync(AdbTests.UsbPhone, mode, default);
        Assert.Equal(mode, backend.Configuration);
        Assert.Equal(ulong.Parse(AdbTests.UsbPhone.TransportId!), lease.TransportId);
        Assert.Equal((ushort)45200, lease.Port);
        Assert.Single(backend.Uploads);
        Assert.Equal(lease.Target, backend.Uploads[0]);
        var forged = lease with { Device = lease.Device with { Serial = "OTHER" } };
        Assert.False(await broker.ReleaseAsync(forged));
        Assert.Empty(backend.Removals);
        Assert.False(backend.Process.Closed);
        Assert.True(await broker.ReleaseAsync(lease));
        Assert.True(backend.Process.Closed);
        Assert.Equal([lease.Port], backend.Removals);
        Assert.Equal([lease.Target], backend.DeletedFiles);
        Assert.Equal("tcp:47820", Assert.Single(backend.Rows).Remote);
    }

    [Fact]
    public async Task RejectsMismatchedSerialAndTransportBeforeDeviceWrites()
    {
        var (broker, _, backend) = await CreateAsync();
        var mode = new CaptureSelection(Microphone: true);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            broker.OpenAsync(AdbTests.UsbPhone with { Serial = "OTHER" }, mode, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            broker.OpenAsync(AdbTests.UsbPhone with { TransportId = "91" }, mode, default));
        Assert.Empty(backend.Uploads);
    }

    [Fact]
    public async Task CancellationDuringAllocationKeepsEnoughIdentityToCleanUp()
    {
        var (broker, _, backend) = await CreateAsync();
        using var cancel = new CancellationTokenSource();
        backend.AfterForward = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(Microphone: true), cancel.Token));
        Assert.Single(backend.Removals);
        Assert.Single(backend.DeletedFiles);
        Assert.Single(backend.Rows);
    }

    [Fact]
    public async Task TransportReplacementNeverSendsRemovalToTheNewSession()
    {
        var (broker, host, backend) = await CreateAsync();
        var lease = await broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(Microphone: true), default);
        host.Output = [AdbTests.UsbPhone with { TransportId = "91" }];
        Assert.False(await broker.ReleaseAsync(lease));
        Assert.True(backend.Process.Closed);
        Assert.Empty(backend.Removals);
        Assert.Empty(backend.DeletedFiles);
    }

    [Fact]
    public async Task ForeignForwardOnPreviouslyOwnedPortIsPreserved()
    {
        var (broker, _, backend) = await CreateAsync();
        var lease = await broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(Microphone: true), default);
        backend.Rows[1] = new(AdbTests.UsbPhone.Serial, $"tcp:{lease.Port}", "localabstract:scrcpy_outro");
        Assert.True(await broker.ReleaseAsync(lease));
        Assert.Empty(backend.Removals);
        Assert.Single(backend.DeletedFiles);
        Assert.Equal(2, backend.Rows.Count);
    }

    [Fact]
    public async Task FailedServerStartupCleansUploadAndForward()
    {
        var (broker, _, backend) = await CreateAsync();
        backend.FailStart = true;
        await Assert.ThrowsAsync<IOException>(() => broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(Microphone: true), default));
        Assert.Single(backend.Removals);
        Assert.Single(backend.DeletedFiles);
        Assert.Single(backend.Rows);
    }

    [Fact]
    public async Task CameraApiGateDoesNotWriteAnArtifactOnAndroid11()
    {
        var (broker, _, backend) = await CreateAsync();
        backend.AndroidApi = 30;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(CameraFacing.Back, true), default));
        Assert.Empty(backend.Uploads);
        var microphone = await broker.OpenAsync(AdbTests.UsbPhone, new CaptureSelection(Microphone: true), default);
        Assert.True(await broker.ReleaseAsync(microphone));
    }

    private static async Task<(ScrcpySessionBroker Broker, AdbTests.FakeAdb Host, Transport Backend)> CreateAsync()
    {
        var host = new AdbTests.FakeAdb { Output = [AdbTests.UsbPhone] };
        var log = new StructuredLog(null);
        var adb = new AdbManager(host, log);
        await adb.InitializeAsync(default);
        await adb.SelectAsync(AdbTests.UsbPhone.Serial, default);
        var backend = new Transport();
        return (new ScrcpySessionBroker(adb, backend, new Artifact(), log), host, backend);
    }

    private sealed class Artifact : IScrcpyArtifact
    {
        public Task<byte[]> ReadAsync(CancellationToken token) => Task.FromResult(new byte[] { 1 });
    }

    private sealed class Transport : IScrcpyAdbTransport
    {
        public AdbServerIdentity ConfirmedServer { get; } = new(81, 2);
        public List<AdbForwardMapping> Rows { get; } = [new(AdbTests.UsbPhone.Serial, "tcp:45199", "tcp:47820")];
        public List<ScrcpyTarget> Uploads { get; } = [];
        public List<ScrcpyTarget> DeletedFiles { get; } = [];
        public List<ushort> Removals { get; } = [];
        public CaptureSelection? Configuration { get; private set; }
        public Remote Process { get; } = new();
        public Action? AfterForward { get; set; }
        public bool FailStart { get; set; }
        public int AndroidApi { get; set; } = 36;
        public Task<int> ReadAndroidApiAsync(AdbServerIdentity server, ulong transportId, CancellationToken token) =>
            Task.FromResult(AndroidApi);
        public Task<string> CreateScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token)
        {
            Assert.Equal(ConfirmedServer, server);
            Assert.Equal(ulong.Parse(AdbTests.UsbPhone.TransportId!), transportId);
            Rows.Add(new(AdbTests.UsbPhone.Serial, "tcp:45200", $"localabstract:scrcpy_{target.Channel:x8}"));
            AfterForward?.Invoke();
            return Task.FromResult("45200");
        }
        public Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(AdbServerIdentity server, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<AdbForwardMapping>>(Rows.ToArray());
        }
        public Task RemoveScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token)
        {
            Assert.Equal((ushort)45200, localPort);
            Removals.Add(localPort);
            Rows.RemoveAll(row => row.Local == $"tcp:{localPort}");
            return Task.CompletedTask;
        }
        public void VerifyLoopbackListener(AdbServerIdentity server, ushort localPort) => Assert.Equal((ushort)45200, localPort);
        public Task UploadScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, byte[] jar, CancellationToken token)
        {
            Assert.Single(jar);
            Uploads.Add(target);
            return Task.CompletedTask;
        }
        public Task<IScrcpyProcess> StartScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target,
            CaptureSelection selection, CancellationToken token)
        {
            if (FailStart) throw new IOException("ADB refused");
            Configuration = selection;
            return Task.FromResult<IScrcpyProcess>(Process);
        }
        public Task RemoveScrcpyArtifactAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token)
        {
            DeletedFiles.Add(target);
            return Task.CompletedTask;
        }
    }

    private sealed class Remote : IScrcpyProcess
    {
        public bool Closed { get; private set; }
        public Task<int> Exit => Task.FromResult(0);
        public void Dispose() => Closed = true;
    }
}
