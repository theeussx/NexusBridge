namespace NexusBridge.TestWorker;

public static class Fixture
{
    public static async Task<int> Main(string[] args)
    {
        var mode = args.Single();
        Console.WriteLine("fixture stdout");
        Console.Error.WriteLine("fixture stderr");

        if (mode == "probe")
        {
            Console.WriteLine("connect HOST[:PORT]");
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
}
