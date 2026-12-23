using NexusBridge.Abstractions;
using NexusBridge.Infrastructure;

namespace NexusBridge.Desktop;

internal static class EngineAdapters
{
    public static IReadOnlyDictionary<EngineId, EngineConfiguration> Configure() =>
        new Dictionary<EngineId, EngineConfiguration>
        {
            [EngineId.Camera] = new(null,
                "Câmera do Android planejada para a Fase 3."),
            [EngineId.Audio] = new(null,
                "Microfone do Android planejado para a Fase 3.")
        };
}
