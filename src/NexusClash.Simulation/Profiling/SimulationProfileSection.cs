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

    /// <summary>What Units do in the Side phase besides work and fighting: conditions, Orders, errands, batteries.</summary>
    UnitSteps = 14,

    /// <summary>The Weather, and what people need: shifts, meals, care, air, mood.</summary>
    WeatherAndNeeds = 15,

    /// <summary>Studies, deeds, hearsay and the Assembly.</summary>
    Research = 16,

    /// <summary>Shared crews, links, Offers and the Exchange.</summary>
    Dealings = 17,
}
