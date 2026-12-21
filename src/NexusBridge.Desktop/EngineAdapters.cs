using NexusBridge.Abstractions;
using NexusBridge.Infrastructure;

namespace NexusBridge.Desktop;

internal static class EngineAdapters
{
    public static IReadOnlyDictionary<EngineId, EngineConfiguration> Configure()
    {
        var displayCli = Environment.GetEnvironmentVariable("NEXUSBRIDGE_DISPLAY_CLI");
        var displayProbe = string.IsNullOrWhiteSpace(displayCli) ? null : new ProcessPlan(displayCli,
            ["--help"], ProcessKind.Probe, TimeSpan.FromSeconds(6), TimeSpan.Zero,
            ExpectedOutput: "connect HOST[:PORT]");

        return new Dictionary<EngineId, EngineConfiguration>
        {
            [EngineId.Display] = new(displayProbe,
                "Configure NEXUSBRIDGE_DISPLAY_CLI com o executável do usethatscreen para verificar o binário."),
            [EngineId.Camera] = new(null,
                "O Plugcam precisa de um worker sem interface que use o ADB do Nexus."),
            [EngineId.Audio] = new(null,
                "As rotas de microfone e saída de áudio ainda aguardam integração.")
        };
    }
}
