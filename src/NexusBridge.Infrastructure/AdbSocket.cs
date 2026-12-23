using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed partial class AdbSocket(int port = 5037)
{
    public async Task<string> ReadVersionAsync(CancellationToken cancellationToken) =>
        Encoding.ASCII.GetString(await RequestAsync("host:version", cancellationToken));

    public async Task<IReadOnlyList<AndroidDevice>> ReadDevicesAsync(CancellationToken cancellationToken) =>
        AdbDeviceList.Decode(await RequestAsync("host:track-devices-proto-binary", cancellationToken));

    public async Task<string> CreateDisplayForwardAsync(ulong transportId, CancellationToken cancellationToken) =>
        Encoding.ASCII.GetString(await RequestAsync(
            FormattableString.Invariant($"host-transport-id:{transportId}:forward:norebind:tcp:0;tcp:47820"),
            cancellationToken, forwardStatus: true));

    public async Task<IReadOnlyList<AdbForwardMapping>> ReadForwardsAsync(CancellationToken cancellationToken)
    {
        var response = Encoding.UTF8.GetString(await RequestAsync("host:list-forward", cancellationToken));
        return response.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(row =>
        {
            var parts = row.TrimEnd('\r').Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3)
                throw new IOException("O ADB retornou uma lista de encaminhamentos inválida.");
            return new AdbForwardMapping(parts[0], parts[1], parts[2]);
        }).ToArray();
    }

    public async Task RemoveDisplayForwardAsync(ulong transportId, ushort localPort, CancellationToken cancellationToken) =>
        await RequestAsync(FormattableString.Invariant($"host-transport-id:{transportId}:killforward:tcp:{localPort}"),
            cancellationToken, forwardStatus: true, payload: false);

    private async Task<byte[]> RequestAsync(string request, CancellationToken cancellationToken,
        bool forwardStatus = false, bool payload = true)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        using var client = new TcpClient(AddressFamily.InterNetwork);

        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            using var stream = client.GetStream();
            var command = Encoding.ASCII.GetBytes(request.Length.ToString("X4", CultureInfo.InvariantCulture) + request);
            await stream.WriteAsync(command, timeout.Token);
            await ReadStatusAsync(stream, timeout.Token);
            if (forwardStatus)
                await ReadStatusAsync(stream, timeout.Token);
            return payload ? await ReadPayloadAsync(stream, timeout.Token) : [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("O servidor ADB excedeu o tempo limite de resposta.");
        }
    }

    private static async Task ReadStatusAsync(Stream stream, CancellationToken cancellationToken)
    {
        var tag = new byte[4];
        await stream.ReadExactlyAsync(tag, cancellationToken);
        switch (Encoding.ASCII.GetString(tag))
        {
            case "OKAY":
                return;
            case "FAIL":
                // Device selectors in ADB's error payload can contain physical serials.
                await ReadPayloadAsync(stream, cancellationToken);
                throw new IOException("O servidor ADB recusou a operação. Verifique a autorização USB e o transporte.");
            default:
                throw new IOException("Resposta inválida do servidor ADB.");
        }
    }

    private static async Task<byte[]> ReadPayloadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var tag = new byte[4];
        await stream.ReadExactlyAsync(tag, cancellationToken);
        if (!ushort.TryParse(Encoding.ASCII.GetString(tag), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var length))
            throw new IOException("Comprimento inválido na resposta ADB.");
        var bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes, cancellationToken);
        return bytes;
    }
}
