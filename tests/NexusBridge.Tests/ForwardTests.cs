using System.Net;
using System.Net.Sockets;
using System.Text;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class ForwardTests
{
    [Fact]
    public async Task SimulatedAdbExecutableCreatesAndRemovesOnlyTheRequestedForward()
    {
        var log = new StructuredLog(null);
        await using var supervisor = new ProcessSupervisor(log);
        var fixture = ProcessTests.Plan("fake-adb-server") with { Kind = ProcessKind.Service, StartMessage = null };
        _ = supervisor.Start("fake adb", fixture);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        const string prefix = "fixture-adb port=";
        string? line;
        while ((line = log.Snapshot().FirstOrDefault(row => row.Message.StartsWith(prefix, StringComparison.Ordinal))?.Message) is null)
            await Task.Delay(25, deadline.Token);

        var socket = new AdbSocket(int.Parse(line[prefix.Length..]));
        Assert.Equal("0029", await socket.ReadVersionAsync(deadline.Token));
        await Assert.ThrowsAsync<IOException>(() => socket.CreateDisplayForwardAsync(99, deadline.Token));
        Assert.Equal("41501", await socket.CreateDisplayForwardAsync(7, deadline.Token));
        Assert.Equal(2, (await socket.ReadForwardsAsync(deadline.Token)).Count);
        await socket.RemoveDisplayForwardAsync(7, 41501, deadline.Token);
        Assert.Equal("FOREIGN", Assert.Single(await socket.ReadForwardsAsync(deadline.Token)).Serial);
    }

    [Fact]
    public async Task SmartSocketUsesBoundTransportAndParsesForwardReplies()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var _ = listener;
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var socket = new AdbSocket(port);
        var server = Task.Run(async () =>
        {
            await ReplyAsync("host-transport-id:7:forward:norebind:tcp:0;tcp:47820", "OKAYOKAY000541501");
            await ReplyAsync("host:list-forward", "OKAY001CTEST001 tcp:41501 tcp:47820\n");
            await ReplyAsync("host-transport-id:7:killforward:tcp:41501", "OKAYOKAY");
        });

        Assert.Equal("41501", await socket.CreateDisplayForwardAsync(7, deadline.Token));
        var entry = Assert.Single(await socket.ReadForwardsAsync(deadline.Token));
        Assert.Equal(new("TEST001", "tcp:41501", "tcp:47820"), entry);
        await socket.RemoveDisplayForwardAsync(7, 41501, deadline.Token);
        await server;

        async Task ReplyAsync(string expected, string response)
        {
            using var client = await listener.AcceptTcpClientAsync(deadline.Token);
            using var stream = client.GetStream();
            var header = new byte[4];
            await stream.ReadExactlyAsync(header, deadline.Token);
            var body = new byte[Convert.ToInt32(Encoding.ASCII.GetString(header), 16)];
            await stream.ReadExactlyAsync(body, deadline.Token);
            Assert.Equal(expected, Encoding.ASCII.GetString(body));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), deadline.Token);
        }
    }

    [Fact]
    public async Task LeaseRequiresSelectedSerialAndProtectsForeignSessionAndMapping()
    {
        var (broker, _, backend) = await CreateAsync();
        var selected = AdbTests.UsbPhone;
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => broker.CreateAsync(Guid.NewGuid(), selected with { Serial = "other" }, default));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => broker.CreateAsync(Guid.NewGuid(), selected with { TransportId = "99" }, default));
        var owner = Guid.NewGuid();
        var lease = await broker.CreateAsync(owner, selected, default);
        Assert.Equal(owner, lease.SessionId);
        Assert.NotEqual(Guid.Empty, lease.LeaseId);
        Assert.Equal(backend.Port, lease.LocalPort);
        Assert.Equal(47820, AdbForwardLease.RemotePort);
        Assert.Equal(ulong.Parse(selected.TransportId!), backend.CreatedFor);

        Assert.True(await broker.ReleaseAsync(Guid.NewGuid()));
        Assert.Empty(backend.Removed);
        await Assert.ThrowsAsync<InvalidOperationException>(() => broker.CreateAsync(Guid.NewGuid(), selected, default));
        Assert.True(await broker.ReleaseAsync(owner));
        Assert.Equal([(backend.CreatedFor, backend.Port)], backend.Removed);
        Assert.Single(backend.Rows, row => row.Serial == "FOREIGN");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("1 2")]
    [InlineData("ABC")]
    public async Task InvalidPortNeverCausesGuessedRemoval(string response)
    {
        var (broker, _, backend) = await CreateAsync();
        backend.PortResponse = response;
        await Assert.ThrowsAsync<IOException>(() => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, default));
        Assert.Empty(backend.Removed);
    }

    [Fact]
    public async Task RefusalSurfacesAndWrongMappingIsPreserved()
    {
        var (broker, _, backend) = await CreateAsync();
        backend.RefuseCreate = true;
        await Assert.ThrowsAsync<IOException>(() => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, default));
        backend.RefuseCreate = false;
        backend.CreatedSerial = "FOREIGN";
        await Assert.ThrowsAsync<IOException>(() => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, default));
        Assert.Empty(backend.Removed);
    }

    [Fact]
    public async Task NonLoopbackForwardIsRejectedAndCleanedUp()
    {
        var (broker, _, backend) = await CreateAsync();
        backend.RejectListener = true;
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, default));
        Assert.Single(backend.Removed);
        Assert.Equal("FOREIGN", Assert.Single(backend.Rows).Serial);
    }

    [Fact]
    public async Task CancellationAfterAllocationStillReleasesPort()
    {
        var (broker, _, backend) = await CreateAsync();
        using var cancel = new CancellationTokenSource();
        backend.OnCreate = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, cancel.Token));
        Assert.Single(backend.Removed);
        Assert.Single(backend.Rows);
    }

    [Fact]
    public async Task OfflineCleanupAttemptsOriginalIdAndRetriesWhenAdbRefuses()
    {
        var log = new StructuredLog(null);
        var (broker, host, backend) = await CreateAsync(log);
        var owner = Guid.NewGuid();
        await broker.CreateAsync(owner, AdbTests.UsbPhone, default);
        host.Output = [AdbTests.UsbPhone with { State = Abstractions.DeviceState.Offline }];
        backend.RefuseRemoval = true;
        Assert.False(await broker.ReleaseAsync(owner));
        Assert.Single(backend.Removed);
        Assert.Contains(log.Snapshot(), x => x.Event == "forward_cleanup_offline");
        backend.RefuseRemoval = false;
        Assert.True(await broker.ReleaseAsync(owner));
        Assert.Equal(2, backend.Removed.Count);
        Assert.Single(backend.Rows);
    }

    [Fact]
    public async Task ReplacementDuringCreationNeverRemovesByThatSerialAgain()
    {
        var (broker, host, backend) = await CreateAsync();
        backend.OnCreate = () => host.Output = [AdbTests.UsbPhone with { TransportId = "99" }];
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => broker.CreateAsync(Guid.NewGuid(), AdbTests.UsbPhone, default));
        Assert.Empty(backend.Removed);
    }

    [Fact]
    public async Task ServerChangePreservesTheNewServersForward()
    {
        var (broker, _, backend) = await CreateAsync();
        var owner = Guid.NewGuid();
        await broker.CreateAsync(owner, AdbTests.UsbPhone, default);
        backend.ConfirmedServer = new AdbServerIdentity(1, 20);
        Assert.True(await broker.ReleaseAsync(owner));
        Assert.Empty(backend.Removed);
    }

    internal static async Task<(AdbForwardBroker Broker, AdbTests.FakeAdb Host, FakeForward Backend)> CreateAsync(
        StructuredLog? log = null)
    {
        log ??= new StructuredLog(null);
        var host = new AdbTests.FakeAdb { Output = [AdbTests.UsbPhone] };
        var adb = new AdbManager(host, log);
        await adb.InitializeAsync(default);
        await adb.SelectAsync(AdbTests.UsbPhone.Serial, default);
        var backend = new FakeForward();
        return (new AdbForwardBroker(adb, backend, log), host, backend);
    }

    internal sealed class FakeForward : IAdbForwardTransport
    {
        internal ushort Port { get; set; } = 41501;
        internal string? PortResponse { get; set; }
        internal string CreatedSerial { get; set; } = AdbTests.UsbPhone.Serial;
        internal Action? OnCreate { get; set; }
        internal bool RefuseCreate { get; set; }
        internal bool RefuseRemoval { get; set; }
        internal bool RejectListener { get; set; }
        internal ulong CreatedFor { get; private set; }
        internal List<(ulong Id, ushort Port)> Removed { get; } = [];
        internal List<AdbForwardMapping> Rows { get; } = [new("FOREIGN", "tcp:49000", "tcp:5555")];
        public AdbServerIdentity ConfirmedServer { get; set; } = new(1, 10);

        public Task<string> CreateDisplayForwardAsync(AdbServerIdentity server, ulong transportId, CancellationToken token)
        {
            Assert.Equal(ConfirmedServer, server);
            if (RefuseCreate)
                throw new IOException("adb refused");
            CreatedFor = transportId;
            Rows.Add(new(CreatedSerial, $"tcp:{Port}", "tcp:47820"));
            OnCreate?.Invoke();
            return Task.FromResult(PortResponse ?? Port.ToString());
        }

        public Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(AdbServerIdentity server, CancellationToken token)
        {
            Assert.Equal(ConfirmedServer, server);
            token.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<AdbForwardMapping>>(Rows.ToArray());
        }

        public Task RemoveDisplayForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token)
        {
            Assert.Equal(ConfirmedServer, server);
            Removed.Add((transportId, localPort));
            if (RefuseRemoval)
                throw new IOException("offline");
            Rows.RemoveAll(x => x.Local == $"tcp:{localPort}");
            return Task.CompletedTask;
        }

        public void VerifyLoopbackListener(AdbServerIdentity server, ushort localPort)
        {
            Assert.Equal(ConfirmedServer, server);
            Assert.Equal(Port, localPort);
            if (RejectListener)
                throw new InvalidOperationException("non-loopback listener");
        }
    }
}
