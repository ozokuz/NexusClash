using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// What shipped Factions still lack, so the checks on every Faction expect it. They compare exactly: once a
/// Faction gets a missing Hero, they fail until its number here goes down, and at 0 its line has to go.
/// </summary>
internal static class ShippedGaps
{
    /// <summary>How many Heroes a finished Faction has.</summary>
    public const int HeroesPerFaction = 2;

    /// <summary>How many Heroes each unfinished Faction still lacks.</summary>
    public static IReadOnlyList<(DefinitionId Faction, int Missing)> Heroes { get; } = [(ShippedCinderhoard.Id, 1), (ShippedBlackquill.Id, 2), (ShippedCombhold.Id, 2)];

    /// <summary>How many Heroes <paramref name="faction"/> has to have for now.</summary>
    public static int HeroesOf(DefinitionId faction) => HeroesPerFaction - Heroes.Where(gap => gap.Faction == faction).Sum(gap => gap.Missing);
}
