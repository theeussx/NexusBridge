using System.Net;
using System.Net.Sockets;
using System.Text;
using Google.Protobuf;
using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class AdbTests
{
    internal static readonly AndroidDevice UsbPhone = new("TEST001", "Pixel Test", DeviceState.Available, true, "USB autorizado", "7");

    [Fact]
    public async Task ManagerInitializesAndSelectsOnlyAvailableUsbDevices()
    {
        var host = new FakeAdb
        {
            Output = [UsbPhone,
                new("TEST002", "Android", DeviceState.Unauthorized, true, "Autorize", "8"),
                new("TEST003", "Android", DeviceState.Offline, true, "Offline", "9"),
                new("10.0.0.4:5555", "WiFi", DeviceState.Available, false, "", "10")]
        };
        var manager = new AdbManager(host, new StructuredLog(null));

        await manager.InitializeAsync(default);
        var devices = await manager.DiscoverAsync(default);

        Assert.True(host.Started);
        Assert.Equal(3, devices.Count);
        Assert.Equal(DeviceState.Unauthorized, devices[1].State);
        Assert.Equal(DeviceState.Offline, devices[2].State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.SelectAsync("TEST002", default));
        var selected = await manager.SelectAsync("TEST001", default);
        Assert.Equal("Pixel Test", selected.Name);
        Assert.Equal(selected, manager.ActiveDevice);
    }

    [Fact]
    public async Task ReplacedTransportClearsSelectionEvenWhenSerialMatches()
    {
        var host = new FakeAdb { Output = [UsbPhone] };
        var manager = new AdbManager(host, new StructuredLog(null));

        await manager.InitializeAsync(default);
        await manager.SelectAsync("TEST001", default);
        host.Output = [UsbPhone with { TransportId = "11" }];
        await manager.DiscoverAsync(default);

        Assert.Null(manager.ActiveDevice);
    }

    [Fact]
    public async Task SocketUsesFramedQueryWithoutAnAdbCli()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));

        var query = new AdbSocket(port).ReadDevicesAsync(timeout.Token);
        using var client = await listener.AcceptTcpClientAsync(timeout.Token);
        using var stream = client.GetStream();
        const string command = "host:track-devices-proto-binary";
        var bytes = new byte[command.Length + 4];
        await stream.ReadExactlyAsync(bytes, timeout.Token);
        Assert.Equal($"{command.Length:X4}{command}", Encoding.ASCII.GetString(bytes));
        var payload = EncodeDevices();
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"OKAY{payload.Length:X4}"), timeout.Token);
        await stream.WriteAsync(payload, timeout.Token);

        var devices = await query;
        Assert.Equal(2, devices.Count);
        Assert.Equal(UsbPhone, devices[0]);
        Assert.False(devices[1].CanSelect);
    }

    [Fact]
    public async Task DuplicateUsbSerialCannotBeSelected()
    {
        var manager = new AdbManager(new FakeAdb { Output = [UsbPhone, UsbPhone with { TransportId = "8" }] },
            new StructuredLog(null));
        await manager.InitializeAsync(default);
        var device = Assert.Single(await manager.DiscoverAsync(default));
        Assert.False(device.CanSelect);
    }

    [Theory]
    [InlineData("", "8")]
    [InlineData("TEST321", null)]
    public async Task UnidentifiedUsbTransportStaysUnselectable(string serial, string? transportId)
    {
        var manager = new AdbManager(new FakeAdb { Output = [UsbPhone with { Serial = serial, TransportId = transportId }] },
            new StructuredLog(null));
        await manager.InitializeAsync(default);
        Assert.False(Assert.Single(await manager.DiscoverAsync(default)).CanSelect);
    }

    [Fact]
    public void InvalidExplicitPathDoesNotFallThroughToPath()
    {
        Assert.Throws<FileNotFoundException>(() => WindowsAdbHost.ResolveExecutable("adb.exe"));
    }

    private static byte[] EncodeDevices()
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream);
        output.WriteTag(1, WireFormat.WireType.LengthDelimited);
        output.WriteBytes(EncodeDevice("TEST001", 1));
        output.WriteTag(1, WireFormat.WireType.LengthDelimited);
        output.WriteBytes(EncodeDevice("127.0.0.1:5555", 2));
        output.Flush();
        return stream.ToArray();
    }

    private static ByteString EncodeDevice(string serial, int connection)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream);
        output.WriteTag(1, WireFormat.WireType.LengthDelimited);
        output.WriteString(serial);
        output.WriteTag(2, WireFormat.WireType.Varint);
        output.WriteEnum(8);
        output.WriteTag(5, WireFormat.WireType.LengthDelimited);
        output.WriteString("Pixel_Test");
        output.WriteTag(7, WireFormat.WireType.Varint);
        output.WriteEnum(connection);
        output.WriteTag(10, WireFormat.WireType.Varint);
        output.WriteInt64(7);
        output.Flush();
        return ByteString.CopyFrom(stream.ToArray());
    }

    internal sealed class FakeAdb : IAdbHost
    {
        public IReadOnlyList<AndroidDevice> Output { get; set; } = [];
        public bool Started { get; private set; }
        public bool Fail { get; set; }
        public Task EnsureStartedAsync(CancellationToken cancellationToken)
        {
            Started = true;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AndroidDevice>> ReadDevicesAsync(CancellationToken cancellationToken) =>
            Fail || !Started ? throw new IOException("ADB indisponível") : Task.FromResult(Output);
    }
}
