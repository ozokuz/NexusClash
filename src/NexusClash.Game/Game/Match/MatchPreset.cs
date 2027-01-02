using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>
/// A named set of the Match settings other than the Map settings, Format, Seats and Map seed: the Match mode, the Environment, Starting
/// resources, Deposit yield and Hidden map, plus the name of the Map preset to use with them.
/// </summary>
public sealed record MatchPreset(
    string Name,
    DefinitionId Mode,
    DefinitionId Environment,
    StartingResourcesLevel StartingResources,
    DepositYieldLevel DepositYield,
    bool HiddenMap,
    string MapPresetName,
    bool IsBuiltIn)
{
    /// <summary>What it changes about the economy of its Match mode.</summary>
    public EconomySettings Economy { get; init; } = new();

    /// <summary>How many Glades the Map has in a mode with them.</summary>
    public GladeAmount Glades { get; init; } = GladeAmount.Normal;

    /// <summary>How dangerous they may be.</summary>
    public GladeDangers GladeDangers { get; init; } = GladeDangers.All;

    /// <summary>What is changed about the world.</summary>
    public ValueList<WorldModifier> Modifiers { get; init; } = [];
}
