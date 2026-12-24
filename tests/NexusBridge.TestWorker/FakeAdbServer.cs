using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NexusBridge.TestWorker;

internal static class FakeAdbServer
{
    internal static async Task<int> RunAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        Console.WriteLine($"fixture-adb port={((IPEndPoint)listener.LocalEndpoint).Port}");
        var allocated = false;
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var network = client.GetStream();
            var header = new byte[4];
            await network.ReadExactlyAsync(header);
            var bytes = new byte[Convert.ToInt32(Encoding.ASCII.GetString(header), 16)];
            await network.ReadExactlyAsync(bytes);
            var request = Encoding.ASCII.GetString(bytes);
            string response;
            switch (request)
            {
                case "host:version":
                    response = "OKAY00040029";
                    break;
                case "host-transport-id:7:forward:norebind:tcp:0;tcp:47820" when !allocated:
                    allocated = true;
                    response = "OKAYOKAY000541501";
                    break;
                case "host-transport-id:7:killforward:tcp:41501" when allocated:
                    allocated = false;
                    response = "OKAYOKAY";
                    break;
                case "host:list-forward":
                    var rows = "FOREIGN tcp:48000 tcp:47820\n";
                    if (allocated)
                        rows += "TEST001 tcp:41501 tcp:47820\n";
                    response = $"OKAY{rows.Length:X4}{rows}";
                    break;
                default:
                    response = "FAIL0007refused";
                    break;
            }
            await network.WriteAsync(Encoding.ASCII.GetBytes(response));
        }
    }
}
