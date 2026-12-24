using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NexusBridge.Abstractions;
using NexusBridge.Infrastructure;

namespace NexusBridge.Tests;

public sealed class ScrcpyWireTests
{
    [Fact]
    public async Task SyncAndShellV2UseTheSameBoundTransportAndOwnedArtifact()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var socket = new AdbSocket(((IPEndPoint)listener.LocalEndpoint).Port);
        var target = new ScrcpyTarget(Guid.Parse("aa2b4961-e30a-4118-9327-40aff0b855aa"), 0x73);
        const string path = "/data/local/tmp/nexus-scrcpy-aa2b4961e30a4118932740aff0b855aa.jar";
        var ownedBytes = new byte[] { 6, 7, 8 };

        var peer = Task.Run(async () =>
        {
            await using (var sync = await AcceptAsync("sync:"))
            {
                await ExpectSyncAsync(sync, "SEND", Encoding.ASCII.GetBytes(path + ",33152"));
                await ExpectSyncAsync(sync, "DATA", ownedBytes);
                await ExpectSyncAsync(sync, "DONE", []);
                await sync.WriteAsync(new byte[] { 79, 75, 65, 89, 0, 0, 0, 0 }, stop.Token);
            }
            await using (var version = await AcceptAsync("shell,v2,raw:getprop ro.build.version.sdk"))
                await version.WriteAsync(new byte[] { 1, 3, 0, 0, 0, 51, 49, 10, 3, 1, 0, 0, 0, 0 }, stop.Token);

            const string launch = "shell,v2,raw:exec env CLASSPATH=" + path +
                " app_process / com.genymobile.scrcpy.Server 4.1 scid=00000073 tunnel_forward=true control=false cleanup=false power_on=false video=true audio=true" +
                " video_source=camera camera_facing=front video_codec=h264 max_size=1280 camera_fps=30 max_fps=30 audio_codec=raw audio_source=mic-camcorder";
            await using (var process = await AcceptAsync(launch))
                await process.WriteAsync(new byte[] { 3, 1, 0, 0, 0, 19 }, stop.Token);
            await using (var remove = await AcceptAsync("shell,v2,raw:rm -f " + path))
                await remove.WriteAsync(new byte[] { 3, 1, 0, 0, 0, 0 }, stop.Token);
        });

        await socket.UploadScrcpyAsync(7, target, ownedBytes, stop.Token);
        Assert.Equal(31, await socket.ReadAndroidApiAsync(7, stop.Token));
        using var work = await socket.StartScrcpyAsync(7, target, new CaptureSelection(CameraFacing.Front, true), stop.Token);
        Assert.Equal(19, await work.Exit.WaitAsync(stop.Token));
        await socket.RemoveScrcpyArtifactAsync(7, target, stop.Token);
        await peer;

        async Task<NetworkStream> AcceptAsync(string service)
        {
            var client = await listener.AcceptSocketAsync(stop.Token);
            var stream = new NetworkStream(client, ownsSocket: true);
            await ExpectServiceAsync(stream, "host:transport-id:7");
            await ExpectServiceAsync(stream, service);
            return stream;
        }

        async Task ExpectServiceAsync(Stream stream, string expected)
        {
            var size = new byte[4];
            await stream.ReadExactlyAsync(size, stop.Token);
            var command = new byte[Convert.ToInt32(Encoding.ASCII.GetString(size), 16)];
            await stream.ReadExactlyAsync(command, stop.Token);
            Assert.Equal(expected, Encoding.ASCII.GetString(command));
            await stream.WriteAsync("OKAY"u8.ToArray(), stop.Token);
        }

        async Task ExpectSyncAsync(Stream stream, string mode, byte[] payload)
        {
            var header = new byte[8];
            await stream.ReadExactlyAsync(header, stop.Token);
            Assert.Equal(mode, Encoding.ASCII.GetString(header, 0, 4));
            Assert.Equal(payload.Length, BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4)));
            var received = new byte[payload.Length];
            await stream.ReadExactlyAsync(received, stop.Token);
            Assert.Equal(payload, received);
        }
    }
}
