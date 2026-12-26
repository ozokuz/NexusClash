using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>What an <see cref="EnvironmentRecord"/> is like in one Match mode, whose longer chains need other Raw resources.</summary>
public sealed record EnvironmentModeRecord
{
    /// <summary>The Match mode it is for.</summary>
    public required DefinitionId Mode { get; init; }

    /// <summary>Every Raw resource its Maps have in that mode, in place of <see cref="EnvironmentRecord.RawResources"/>, in the order the generator draws them.</summary>
    public required ValueList<RawResourceRules> RawResources { get; init; }

    /// <summary>How far apart the centres of two Clusters stay in that mode, in metres; 0 for the Map generator's own distance.</summary>
    public float ClusterSpacing { get; init; }

    /// <summary>What its air is like in that mode; null where everybody breathes everywhere.</summary>
    public AirRecord? Air { get; init; }

    /// <summary>The kinds of cover that count in that mode, besides <see cref="EnvironmentRecord.Covers"/>.</summary>
    public ValueList<CoverKindRecord> Covers { get; init; } = [];
}
