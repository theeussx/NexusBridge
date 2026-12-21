using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed class AdbSocket(int port = 5037)
{
    public async Task<string> ReadVersionAsync(CancellationToken cancellationToken) =>
        Encoding.ASCII.GetString(await RequestAsync("host:version", cancellationToken));

    public async Task<IReadOnlyList<AndroidDevice>> ReadDevicesAsync(CancellationToken cancellationToken) =>
        AdbDeviceList.Decode(await RequestAsync("host:track-devices-proto-binary", cancellationToken));

    private async Task<byte[]> RequestAsync(string request, CancellationToken cancellationToken)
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
            var tag = new byte[4];
            await stream.ReadExactlyAsync(tag, timeout.Token);
            var status = Encoding.ASCII.GetString(tag);
            if (status is not ("OKAY" or "FAIL"))
                throw new IOException("Resposta inválida do servidor ADB.");
            await stream.ReadExactlyAsync(tag, timeout.Token);
            if (!ushort.TryParse(Encoding.ASCII.GetString(tag), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out var length))
                throw new IOException("Comprimento inválido na resposta ADB.");
            var payload = new byte[length];
            await stream.ReadExactlyAsync(payload, timeout.Token);
            if (status == "FAIL")
                throw new IOException("Servidor ADB recusou a consulta: " + Encoding.UTF8.GetString(payload));
            return payload;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("O servidor ADB excedeu o tempo limite de resposta.");
        }
    }
}
