using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Roads;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The tools of the build menu that work on roads, which stand there among the buildings: one for each kind of road, one that tears roads up, and those for the Carts on them. They have
/// ids like buildings do, so that keys and cards treat them alike.
/// </summary>
public static class RoadTools
{
    public static readonly DefinitionId Dirt = BuildRights.DirtRoad;
    public static readonly DefinitionId Paved = BuildRights.PavedRoad;
    public static readonly DefinitionId RailBed = BuildRights.RailBed;
    public static readonly DefinitionId Track = BuildRights.Track;
    public static readonly DefinitionId TearUp = new("road_tear_up");

    /// <summary>Draws a line for Carts from one Depot to another.</summary>
    public static readonly DefinitionId Line = new("cart_line");

    /// <summary>Puts up a right-of-way sign at a crossing, turns it and takes it down.</summary>
    public static readonly DefinitionId Sign = new("right_of_way");

    /// <summary>All of them, in the order the build menu shows them.</summary>
    public static IReadOnlyList<DefinitionId> All { get; } = [Dirt, Paved, RailBed, Track, TearUp, Line, Sign];

    public static bool IsTool(DefinitionId id) => All.Contains(id);

    /// <summary>True for a tool that lays no road and tears none up, but is about the Carts on them.</summary>
    public static bool IsForCarts(DefinitionId id) => id == Line || id == Sign;

    /// <summary>The tools of the Match mode of <paramref name="config"/>; none in one without roads.</summary>
    public static IReadOnlyList<DefinitionId> Of(MatchConfig config) =>
        config?.Roads == null ? [] : [.. All.Where(tool => (config.Carts != null || !IsForCarts(tool)) && (config.Roads.Track != null || tool != Track))];

    /// <summary>The road that <paramref name="tool"/> lays; none for any other tool.</summary>
    public static RoadKind KindOf(DefinitionId tool) => tool == Dirt ? RoadKind.Dirt : tool == Paved ? RoadKind.Paved : tool == RailBed ? RoadKind.RailBed : tool == Track ? RoadKind.Track : RoadKind.None;

    /// <summary>What to show of <paramref name="tool"/> in the build menu.</summary>
    public static RoadToolDefinition? ShownAs(DefinitionId tool, MatchConfig? config) => tool == Line ? config?.Carts?.LineTool
        : tool == Sign ? config?.Carts?.SignTool
        : KindOf(tool) == RoadKind.None ? config?.Roads?.TearUp
        : config?.Roads?.Of(KindOf(tool));

    /// <summary>What <paramref name="faction"/> may pay for the road of <paramref name="tool"/> with, each for a number of cells; none when it costs nothing.</summary>
    public static IReadOnlyList<RoadPriceRecord> PricesOf(DefinitionId tool, RoadsRecord? rules, FactionRecord faction) =>
        rules == null || KindOf(tool) == RoadKind.None ? [] : RoadPrices.Of(rules, faction, KindOf(tool));

    /// <summary>True when <paramref name="available"/> pays for the shortest road of <paramref name="tool"/>.</summary>
    public static bool IsAffordable(IReadOnlyList<RoadPriceRecord> prices, GoodAmounts available) => prices.Count == 0 || prices.Any(price => available.Covers(price.Goods));
}
