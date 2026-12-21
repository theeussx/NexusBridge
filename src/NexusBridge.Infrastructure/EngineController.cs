using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed record EngineConfiguration(ProcessPlan? Plan, string UnavailableReason);

public sealed class EngineController(ProcessSupervisor supervisor, IEventLog log, IAdbManager adb,
    IReadOnlyDictionary<EngineId, EngineConfiguration> configuration) : IEngineController
{
    public EngineStatus GetStatus(EngineId engine)
    {
        if (configuration[engine].Plan is null)
            return new EngineStatus(engine, EngineState.Unavailable, configuration[engine].UnavailableReason);
        var state = supervisor.GetStatus(engine.ToString());
        return new EngineStatus(engine, state.State, state.Detail, state.ExitCode, state.Pid);
    }

    public void Start(EngineId engine, AndroidDevice device)
    {
        var adapter = configuration[engine];
        if (adapter.Plan is not { } plan)
        {
            log.Write(LogLevel.Warning, engine.ToString(), "adapter_unavailable", adapter.UnavailableReason);
            return;
        }

        if (!device.CanSelect)
            throw new InvalidOperationException("O motor requer um transporte USB confirmado.");

        if (plan.Kind == ProcessKind.Worker)
        {
            plan = plan with
            {
                StartMessage = System.Text.Json.JsonSerializer.Serialize(new
                {
                    protocol = 1, command = "start", engine = engine.ToString().ToLowerInvariant(), serial = device.Serial
                }),
                ReadDevice = async token =>
                {
                    await adb.DiscoverAsync(token);
                    var selected = adb.ActiveDevice;
                    return selected is not null && selected.Serial == device.Serial &&
                        selected.TransportId == device.TransportId ? selected : null;
                }
            };
        }

        _ = supervisor.Start(engine.ToString(), plan);
    }

    public Task StopAsync(EngineId engine) => supervisor.StopAsync(engine.ToString());
}
