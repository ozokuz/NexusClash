using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Match settings a <see cref="Match"/> starts from: the Match mode, the Environment, the Format, the Map seed (which seeds the
/// match RNG), the Map generated from them, the Faction each Side plays, and the Deposit yield and
/// Starting resources multipliers.
/// </summary>
/// <param name="Format">How many Sides the match has and how they form Teams.</param>
/// <param name="MapSeed">The Map seed; the match RNG starts from it.</param>
public sealed record MatchStartSettings(MatchFormat Format, int MapSeed)
{
    /// <summary>The Match mode the match is played in; null is the definitions' first.</summary>
    public DefinitionId? Mode { get; init; }

    /// <summary>The Environment the match is played in, which <see cref="Map"/> was generated for; null is the definitions' first.</summary>
    public DefinitionId? Environment { get; init; }

    /// <summary>
    /// Seeds <see cref="Match.EventRandom"/>. Whoever makes the match draws it apart from the Map seed. It is a secret until the match is over,
    /// so it goes into no view, no Match settings and nothing else a Guest gets while the match runs.
    /// </summary>
    public int EventSeed { get; init; }

    /// <summary>The Centres of the Glades in the last matches of whoever makes this one, the last at the end: others come first (<see cref="Match.GladeCentres"/>). As secret as the <see cref="EventSeed"/>.</summary>
    public IReadOnlyList<DefinitionId> UsedCentres { get; init; } = [];

    /// <summary>The generated Map the match is played on; its Clusters give the Deposits. None in some tests.</summary>
    public GeneratedMap? Map { get; init; }

    /// <summary>How much of each Good's Deposit yield a Deposit holds (the Deposit yield Match setting).</summary>
    public float DepositYieldMultiplier { get; init; } = 1f;

    /// <summary>
    /// The Faction each Side plays, in Seat order: one for every Side of the Format. Empty when every
    /// Side plays the definitions' first Faction.
    /// </summary>
    public IReadOnlyList<DefinitionId> Factions { get; init; } = [];

    /// <summary>How much of its Faction's opening Goods each Side starts with (the Starting resources Match setting).</summary>
    public float StartingResourcesMultiplier { get; init; } = 1f;

    /// <summary>How far, in metres, a building's footprint must keep from a Ramp (from the Map generation rules).</summary>
    public float RampBuildClearance { get; init; } = 1f;

    /// <summary>
    /// What a Deposit of a Cluster covers, X by Z in metres, and one that is planted, dug up or put down during the match. A piece of a fill has its own
    /// (<see cref="FillRecord.Footprint"/>), so whoever asks about a Deposit that is there asks that one (<see cref="DepositState.Footprint"/>).
    /// </summary>
    public Vector2 ClusterDepositFootprint { get; init; } = new(2f, 2f);

    /// <summary>False plays without Fog of war: every Side sees everything (tests and staging).</summary>
    public bool FogOfWar { get; init; } = true;

    /// <summary>The Map's size, X by Z in metres, when the match has no <see cref="Map"/>; the Fog of war grid covers it.</summary>
    public Vector2 MapSize { get; init; } = new(64f, 64f);

    /// <summary>
    /// The Sides that know where the enemy starting HQs are from the start and may target them
    /// unseen: the Bots' Sides outside LAN. Decided when the match is made.
    /// </summary>
    public IReadOnlyList<SideId> SidesKnowingEnemyHqs { get; init; } = [];

    /// <summary>These settings with the Map as it is now, without the rocks in <paramref name="gone"/>.</summary>
    public MatchStartSettings Without(ValueList<int> gone) => gone.Count == 0 || Map == null ? this : this with { Map = Map.Without(gone) };
}
