namespace NexusBridge.TestWorker;

public static class Fixture
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["run", var port, var camera, var audio, _, _])
            return await FixtureCaptureAsync(port, camera, audio);
        if (args is ["fake-adb-server"])
            return await FakeAdbServer.RunAsync();
        if (args is ["nexus-monitors"])
        {
            Console.WriteLine("nexus-display-control=1");
            Console.WriteLine("nexus-monitor virtual=false");
            return 0;
        }
        if (args is ["connect", var endpoint, "--no-clipboard", ..])
            return await RunDisplayAsync(endpoint, args);

        var mode = args.Single();
        Console.WriteLine("fixture stdout");
        Console.Error.WriteLine("fixture stderr");

        if (mode == "probe")
        {
            Console.WriteLine("connect HOST[:PORT]");
            Console.WriteLine("""{"event":"inventory","microphone":true}""");
            return 0;
        }

        if (mode == "crash")
            return 17;

        if (mode == "wait")
        {
            if (await Console.In.ReadLineAsync() is not { } opening || !opening.Contains("\"command\":\"start\""))
                return 14;
            Console.WriteLine("""{"protocol":1,"state":"ready"}""");
            return (await Console.In.ReadLineAsync())?.Contains("\"command\":\"stop\"") == true ? 0 : 15;
        }

        if (mode == "streaming")
        {
            if ((await Console.In.ReadLineAsync())?.Contains("\"command\":\"start\"") != true)
                return 14;
            Console.WriteLine("""{"protocol":1,"state":"ready"}""");
            Console.WriteLine("""{"protocol":1,"state":"streaming"}""");
            return (await Console.In.ReadLineAsync())?.Contains("\"command\":\"stop\"") == true ? 0 : 15;
        }

        if (mode == "request-device")
        {
            if ((await Console.In.ReadLineAsync())?.Contains("\"command\":\"start\"") != true)
                return 20;
            Console.WriteLine("""{"protocol":1,"request":"device-status","id":"one"}""");
            if ((await Console.In.ReadLineAsync())?.Contains("\"ok\":true") != true)
                return 21;
            Console.WriteLine("""{"protocol":1,"request":"kill-server","id":"two"}""");
            if ((await Console.In.ReadLineAsync())?.Contains("operation_not_allowed") != true)
                return 22;
            Console.WriteLine("""{"protocol":1,"state":"ready"}""");
            return (await Console.In.ReadLineAsync())?.Contains("\"command\":\"stop\"") == true ? 0 : 23;
        }

        if (mode == "ignore-stop")
            Console.WriteLine("""{"protocol":1,"state":"ready"}""");
        else if (mode == "wrong-version")
            Console.WriteLine("""{"protocol":2,"state":"ready"}""");

        await Task.Delay(Timeout.InfiniteTimeSpan);
        return 1;
    }

    private static async Task<int> FixtureCaptureAsync(string port, string camera, string audio)
    {
        Console.WriteLine("""{"protocol":1,"state":"ready"}""");
        if (camera == "camera")
        {
            Console.WriteLine("""{"event":"capturing","engine":"camera"}""");
            if (port == "41601")
                Console.WriteLine("""{"event":"endpoint-failed","engine":"camera","detail":"camera fixture failure"}""");
            else
            {
                Console.WriteLine("""{"event":"endpoint","engine":"camera"}""");
                Console.WriteLine("""{"event":"published","engine":"camera","width":1280,"height":720,"fps":29.5,"consumer":true}""");
            }
        }
        if (audio == "microphone")
        {
            Console.WriteLine("""{"event":"capturing","engine":"audio"}""");
            if (port == "41602")
                Console.WriteLine("""{"event":"endpoint-failed","engine":"audio","detail":"audio fixture failure"}""");
            else
            {
                Console.WriteLine("""{"event":"endpoint","engine":"audio"}""");
                Console.WriteLine("""{"event":"published","engine":"audio","level":0.4}""");
            }
        }
        if (port == "41603") return 31;
        while (await Console.In.ReadLineAsync() is { } line)
            if (line.Contains("\"command\":\"stop\"", StringComparison.Ordinal))
                return 0;
        return 1;
    }

    private static async Task<int> RunDisplayAsync(string endpoint, string[] args)
    {
        if (args.Skip(3).Any(arg => arg != "--no-audio") ||
            Environment.GetEnvironmentVariable("USETHATSCREEN_NEXUS") != "1" ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("USETHATSCREEN_STORE")))
            return 28;

        // The chosen port selects a simulation under the test host, never a network connection.
        Console.Error.WriteLine("10:41:22.038 INFO  connected to " + endpoint);
        if (endpoint.EndsWith(":41502", StringComparison.Ordinal))
            return 17;
        if (endpoint.EndsWith(":41503", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("CONFIG stream=1 1280x720@60 H.264 8000 kbps flags=0xa logical=1280x720 caps=0x2 hw=true source=monitor");
            return await Console.In.ReadLineAsync() == "stop" ? 0 : 20;
        }

        if (endpoint.EndsWith(":41504", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("10:41:22.239 INFO  pairing code 123456");
            if (await Console.In.ReadLineAsync() != "confirm")
                return 29;
        }

        var flags = args.Contains("--no-audio") ? "8" : "a";
        Console.Error.WriteLine("10:41:22.435 INFO  handshake ok: device=\"fixture\" link=0 mode=0 encrypted=false");
        Console.Error.WriteLine($"10:41:22.540 INFO  CONFIG stream=1 1280x720@60 H.264 8000 kbps flags=0x{flags} logical=1280x720 caps=0x2 hw=true source=monitor (mirrored) via encoder");
        return await Console.In.ReadLineAsync() == "stop" ? 0 : 21;
    }
}
