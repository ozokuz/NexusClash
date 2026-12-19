using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Match settings a <see cref="Match"/> starts from: the Format, the Map seed (which seeds the
/// match RNG), the Map generated from them, the Deposit yield multiplier and the opening Stockpile.
/// </summary>
/// <param name="Format">How many Sides the match has and how they form Teams.</param>
/// <param name="MapSeed">The Map seed; the match RNG starts from it.</param>
public sealed record MatchStartSettings(MatchFormat Format, int MapSeed)
{
    /// <summary>The generated Map the match is played on; its Clusters give the Deposits. None in some tests.</summary>
    public GeneratedMap? Map { get; init; }

    /// <summary>How much of each Good's Deposit yield a Deposit holds (the Deposit yield Match setting).</summary>
    public float DepositYieldMultiplier { get; init; } = 1f;

    /// <summary>
    /// Each Side's opening Stockpile under the Starting resources Match setting; null takes the match
    /// rules' starting Stockpile unscaled.
    /// </summary>
    public GoodAmounts? StartingStockpile { get; init; }

    /// <summary>How many Workers each Side opens with on a Map; null takes the match rules' number.</summary>
    public int? StartingWorkers { get; init; }

    /// <summary>How far, in metres, a building's footprint must keep from a Ramp (from the Map generation rules).</summary>
    public float RampBuildClearance { get; init; } = 1f;

    /// <summary>Every Deposit's footprint, X by Z in metres, that placement keeps clear of.</summary>
    public Vector2 DepositFootprint { get; init; } = new(1.3f, 1.3f);

    /// <summary>The rule that decides Defeat and the match's end; null is HQ destruction (<see cref="HqDestructionVictory"/>).</summary>
    public IVictoryRule? VictoryRule { get; init; }

    /// <summary>False plays without Fog of war: every Side sees everything (tests and staging).</summary>
    public bool FogOfWar { get; init; } = true;

    /// <summary>The Map's size, X by Z in metres, when the match has no <see cref="Map"/>; the Fog of war grid covers it.</summary>
    public Vector2 MapSize { get; init; } = new(64f, 64f);

    /// <summary>
    /// The Sides that know where the enemy starting HQs are from the start and may target them
    /// unseen: the Bots' Sides outside LAN. Decided when the match is made.
    /// </summary>
    public IReadOnlyList<SideId> SidesKnowingEnemyHqs { get; init; } = [];
}
