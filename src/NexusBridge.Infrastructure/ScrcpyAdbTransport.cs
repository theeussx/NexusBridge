using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed record ScrcpyTarget(Guid SessionId, int Channel)
{
    internal string RemoteSocket => FormattableString.Invariant($"localabstract:scrcpy_{Channel:x8}");
    internal string RemoteFile => $"/data/local/tmp/nexus-scrcpy-{SessionId:N}.jar";
}

public interface IScrcpyProcess : IDisposable
{
    Task<int> Exit { get; }
}

public interface IScrcpyAdbTransport
{
    AdbServerIdentity ConfirmedServer { get; }
    Task<string> CreateScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token);
    Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(AdbServerIdentity server, CancellationToken token);
    Task RemoveScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token);
    void VerifyLoopbackListener(AdbServerIdentity server, ushort localPort);
    Task<int> ReadAndroidApiAsync(AdbServerIdentity server, ulong transportId, CancellationToken token);
    Task UploadScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, byte[] jar, CancellationToken token);
    Task<IScrcpyProcess> StartScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target,
        CaptureSelection selection, CancellationToken token);
    Task RemoveScrcpyArtifactAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token);
}

public sealed partial class WindowsAdbHost
{
    public Task<string> CreateScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.CreateScrcpyForwardAsync(transportId, target, token);
    }

    public Task UploadScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, byte[] jar, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.UploadScrcpyAsync(transportId, target, jar, token);
    }

    public Task<int> ReadAndroidApiAsync(AdbServerIdentity server, ulong transportId, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.ReadAndroidApiAsync(transportId, token);
    }

    public Task RemoveScrcpyForwardAsync(AdbServerIdentity server, ulong transportId, ushort localPort, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.RemoveDisplayForwardAsync(transportId, localPort, token);
    }

    public Task<IScrcpyProcess> StartScrcpyAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target,
        CaptureSelection selection, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.StartScrcpyAsync(transportId, target, selection, token);
    }

    public Task RemoveScrcpyArtifactAsync(AdbServerIdentity server, ulong transportId, ScrcpyTarget target, CancellationToken token)
    {
        VerifyServer(server);
        return _socket.RemoveScrcpyArtifactAsync(transportId, target, token);
    }
}

public sealed partial class AdbSocket
{
    internal async Task<string> CreateScrcpyForwardAsync(ulong id, ScrcpyTarget target, CancellationToken token) =>
        Encoding.ASCII.GetString(await RequestAsync(
            FormattableString.Invariant($"host-transport-id:{id}:forward:norebind:tcp:0;{target.RemoteSocket}"),
            token, forwardStatus: true));

    internal async Task UploadScrcpyAsync(ulong id, ScrcpyTarget target, byte[] jar, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var client = await OpenBoundServiceAsync(id, "sync:", timeout.Token);
        var stream = client.GetStream();
        await WriteSyncAsync(stream, "SEND", Encoding.ASCII.GetBytes(target.RemoteFile + ",33152"), timeout.Token);
        for (var offset = 0; offset < jar.Length; offset += 64 * 1024)
            await WriteSyncAsync(stream, "DATA", jar.AsMemory(offset, Math.Min(jar.Length - offset, 64 * 1024)), timeout.Token);
        await WriteSyncHeaderAsync(stream, "DONE", 0, timeout.Token);
        var reply = new byte[8];
        await stream.ReadExactlyAsync(reply, timeout.Token);
        if (!reply.AsSpan(0, 4).SequenceEqual("OKAY"u8))
            throw new IOException("O Android recusou o artefato temporário do scrcpy.");
    }

    internal async Task<IScrcpyProcess> StartScrcpyAsync(ulong id, ScrcpyTarget target, CaptureSelection selection,
        CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var client = await OpenBoundServiceAsync(id, "shell,v2,raw:" + LaunchCommand(target, selection), timeout.Token);
        return new RemoteShell(client);
    }

    internal async Task RemoveScrcpyArtifactAsync(ulong id, ScrcpyTarget target, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var remote = new RemoteShell(await OpenBoundServiceAsync(id, "shell,v2,raw:rm -f " + target.RemoteFile, timeout.Token));
        if (await remote.Exit.WaitAsync(timeout.Token) != 0)
            throw new IOException("O Android recusou a remoção do artefato desta sessão.");
    }

    internal async Task<int> ReadAndroidApiAsync(ulong id, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        using var client = await OpenBoundServiceAsync(id, "shell,v2,raw:getprop ro.build.version.sdk", timeout.Token);
        using var result = new MemoryStream();
        var code = await ReadShellAsync(client.GetStream(), result, timeout.Token);
        if (code != 0 || !int.TryParse(Encoding.ASCII.GetString(result.ToArray()).Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out var api) || api <= 0)
            throw new IOException("O Android não informou uma versão de API válida.");
        return api;
    }

    internal static string LaunchCommand(ScrcpyTarget target, CaptureSelection selection)
    {
        var video = selection.Camera is not null;
        var type = selection.Camera == CameraFacing.Front ? "front" : "back";
        var args = FormattableString.Invariant(
            $"exec env CLASSPATH={target.RemoteFile} app_process / com.genymobile.scrcpy.Server 4.1 scid={target.Channel:x8}");
        args += $" tunnel_forward=true control=false cleanup=false power_on=false video={Bool(video)} audio={Bool(selection.Microphone)}";
        if (video)
            args += $" video_source=camera camera_facing={type} video_codec=h264 max_size=1280 camera_fps=30 max_fps=30";
        if (selection.Microphone)
            args += video ? " audio_codec=raw audio_source=mic-camcorder" : " audio_codec=raw audio_source=mic";
        return args;

        static string Bool(bool value) => value ? "true" : "false";
    }

    private async Task<TcpClient> OpenBoundServiceAsync(ulong id, string service, CancellationToken token)
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port, token);
            var stream = client.GetStream();
            await SendServiceAsync(stream, FormattableString.Invariant($"host:transport-id:{id}"), token);
            await SendServiceAsync(stream, service, token);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static async Task SendServiceAsync(Stream stream, string request, CancellationToken token)
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request.Length.ToString("X4", CultureInfo.InvariantCulture) + request), token);
        await ReadStatusAsync(stream, token);
    }

    private static async Task WriteSyncAsync(Stream stream, string verb, ReadOnlyMemory<byte> bytes, CancellationToken token)
    {
        await WriteSyncHeaderAsync(stream, verb, bytes.Length, token);
        await stream.WriteAsync(bytes, token);
    }

    private static Task WriteSyncHeaderAsync(Stream stream, string verb, int value, CancellationToken token)
    {
        var header = new byte[8];
        Encoding.ASCII.GetBytes(verb, header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), value);
        return stream.WriteAsync(header, token).AsTask();
    }

    private sealed class RemoteShell(TcpClient client) : IScrcpyProcess
    {
        public Task<int> Exit { get; } = ReadShellAsync(client.GetStream(), null, CancellationToken.None);
        public void Dispose() => client.Dispose();
    }

    private static async Task<int> ReadShellAsync(Stream stream, MemoryStream? output, CancellationToken token)
    {
        try
        {
            var header = new byte[5];
            var buffer = new byte[4096];
            while (true)
            {
                await stream.ReadExactlyAsync(header, token);
                var length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(1));
                if (header[0] == 3 && length == 1)
                {
                    await stream.ReadExactlyAsync(buffer.AsMemory(0, 1), token);
                    return buffer[0];
                }
                if (length > 64 * 1024)
                    return -1;
                while (length > 0)
                {
                    var count = (int)Math.Min(length, (uint)buffer.Length);
                    await stream.ReadExactlyAsync(buffer.AsMemory(0, count), token);
                    if (header[0] == 1 && output is not null)
                    {
                        if (output.Length + count > 32)
                            return -1;
                        output.Write(buffer, 0, count);
                    }
                    length -= (uint)count;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            return -1;
        }
    }
}
