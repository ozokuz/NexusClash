using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Roads;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The road tools of the build menu, which stand there among the buildings: one for each kind of road, and one that tears roads up. They have
/// ids like buildings do, so that keys and cards treat them alike.
/// </summary>
public static class RoadTools
{
    public static readonly DefinitionId Dirt = new("road_dirt");
    public static readonly DefinitionId Paved = new("road_paved");
    public static readonly DefinitionId RailBed = new("road_rail_bed");
    public static readonly DefinitionId TearUp = new("road_tear_up");

    /// <summary>All of them, in the order the build menu shows them.</summary>
    public static IReadOnlyList<DefinitionId> All { get; } = [Dirt, Paved, RailBed, TearUp];

    public static bool IsTool(DefinitionId id) => All.Contains(id);

    /// <summary>The road that <paramref name="tool"/> lays; none for the one that tears them up.</summary>
    public static RoadKind KindOf(DefinitionId tool) => tool == Dirt ? RoadKind.Dirt : tool == Paved ? RoadKind.Paved : tool == RailBed ? RoadKind.RailBed : RoadKind.None;

    /// <summary>What to show of <paramref name="tool"/> in the build menu.</summary>
    public static RoadToolDefinition? ShownAs(DefinitionId tool, RoadsDefinition? roads) => KindOf(tool) == RoadKind.None ? roads?.TearUp : roads?.Of(KindOf(tool));

    /// <summary>What <paramref name="faction"/> may pay for the road of <paramref name="tool"/> with, each for a number of cells; none when it costs nothing.</summary>
    public static IReadOnlyList<RoadPriceRecord> PricesOf(DefinitionId tool, RoadsRecord? rules, FactionRecord faction) =>
        rules == null || KindOf(tool) == RoadKind.None ? [] : RoadPrices.Of(rules, faction, KindOf(tool));

    /// <summary>True when <paramref name="available"/> pays for the shortest road of <paramref name="tool"/>.</summary>
    public static bool IsAffordable(IReadOnlyList<RoadPriceRecord> prices, GoodAmounts available) => prices.Count == 0 || prices.Any(price => available.Covers(price.Goods));
}
