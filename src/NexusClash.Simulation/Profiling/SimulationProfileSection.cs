namespace NexusClash.Simulation.Profiling;

/// <summary>Subsystems measured by <see cref="ISimulationProfiler"/>.</summary>
public enum SimulationProfileSection
{
    OrderApplication = 0,
    BuildingsAndProduction = 1,
    WorkersAndGathering = 2,
    CombatAndShots = 3,
    NavmeshRebuild = 4,
    NavPathQuery = 5,
    MovementAndAvoidance = 6,
    FogOfWar = 7,
    BotAi = 8,
    StateHashing = 9,
    Observe = 10,
    Hauling = 11,
    Power = 12,
    Carts = 13,
}
