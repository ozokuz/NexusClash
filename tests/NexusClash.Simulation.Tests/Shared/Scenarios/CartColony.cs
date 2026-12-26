using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// Colonies with Carts at work: Depots round the HQ, roads between them and lines with their Carts. A small one, where they pass each
/// other now and then, and one where they jam at the crossings by the HQ. The largest is a <see cref="LargeLongMatch"/>.
/// </summary>
internal static class CartColony
{
    private static readonly DefinitionId _depot = new("depot");
    private static readonly DefinitionId _worker = new("worker");

    private const int GoodsInDepot = 2000;
    private const int RoomInDepot = 100_000;

    /// <summary>A colony of each of two Sides with two Depots and four Carts.</summary>
    public static ScenarioBuilder Small(int seed) => Declare(seed, depots: 2, carts: 4);

    /// <summary>A colony of each of two Sides with four Depots and more Carts than its few roads take.</summary>
    public static ScenarioBuilder Jammed(int seed) => Declare(seed, depots: 4, carts: 44);

    private static ScenarioBuilder Declare(int seed, int depots, int carts)
    {
        var builder = ScenarioBuilder.OnGeneratedMap(seed);
        return builder.InMode(LargeLongMatch.Mode).InWorld(LargeLongMatch.Forest).ForEachSide((b, side) => b.WithStep(match =>
        {
            for (int i = 0; i < depots; i++)
            {
                Stock(match, ScenarioStaging.AddNearHq(match, side, _depot, finished: true, reach: 40f, from: 14f));
            }

            Stock(match, match.StartingHqOf(side));
            AddLines(match, side, carts);
            ScenarioStaging.SpawnNearHq(match, side, _worker, carts, loaded: false, side);
        }));
    }

    /// <summary>Fills <paramref name="depot"/> with every Good and makes room for a whole match of them.</summary>
    public static void Stock(Match match, EntityId depot)
    {
        BuildingStores at = match.Stores!.At(depot)!;
        match.StageGoods(depot, StoreRole.Depot, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, GoodsInDepot))]);
        at.Depot!.Room = RoomInDepot;
    }

    /// <summary>
    /// Joins the HQ of <paramref name="side"/> with each of its Depots by road, and has <paramref name="carts"/> Carts bring Goods out and others
    /// back. Whoever pulls them must be there already or come.
    /// </summary>
    public static void AddLines(Match match, SideId side, int carts)
    {
        EntityId hq = match.StartingHqOf(side);
        EntityId[] depots = [.. match.Stores!.Buildings.Where(at => at.Side == side && at.Depot != null && at.Building != hq).Select(at => at.Building)];
        for (int i = 0; i < depots.Length; i++)
        {
            Join(match, hq, depots[i]);
            match.AddLine(side, hq, depots[i], ShippedGoods.Wood, back: ShippedGoods.Ore, (carts + i) / depots.Length);
        }

        for (int have = match.Fleet!.Carts.Count(cart => cart.Side == side); have < carts; have++)
        {
            match.AddCart(side, have % 2 == 0 ? hq : depots[have / 2 % depots.Length]);
        }
    }

    /// <summary>Lays a Dirt road between two buildings round what stands in the way, over the roads that are there where it can.</summary>
    private static void Join(Match match, EntityId from, EntityId to)
    {
        RoadNetwork roads = match.Roads!;
        BuildGrid grid = match.BuildGrid;
        IEnumerable<NavFootprint> solids = match.Buildings.Select(building => building.NavFootprint)
            .Concat(match.Deposits.Select(deposit => new NavFootprint(deposit.Position, match.Settings.DepositFootprint)))
            .Concat(RoadGround.ObstaclesOf(match.Map));
        RoadGround ground = new(grid, roads.Cells, match.Map?.Terrain, solids, roads.Codes.ToArray(), _ => true);
        HashSet<int> ends = [.. Beside(to)];
        Dictionary<int, int> before = [];
        PriorityQueue<int, (float, int)> open = new();
        Dictionary<int, float> costs = [];
        foreach (int cell in Beside(from))
        {
            costs[cell] = 0f;
            open.Enqueue(cell, (0f, cell));
        }

        while (open.TryDequeue(out int cell, out (float Cost, int Cell) reached))
        {
            if (ends.Contains(cell))
            {
                for (int? step = cell; step is int laid; step = before.TryGetValue(laid, out int last) ? last : null)
                {
                    if (roads.Codes[laid] == 0)
                    {
                        roads.Set(laid, RoadCell.Of(RoadKind.Dirt));
                    }
                }

                return;
            }

            foreach (RoadSides side in RoadLinks.Sides)
            {
                int next = roads.NextTo(cell, side);
                float cost = reached.Cost + (next >= 0 && roads.Codes[next] != 0 ? 0.4f : 1f);
                if (next >= 0 && ground.IsFree(next) && cost < costs.GetValueOrDefault(next, float.PositiveInfinity))
                {
                    costs[next] = cost;
                    before[next] = cell;
                    open.Enqueue(next, (cost, next));
                }
            }
        }

        throw new InvalidOperationException($"No way for a road from {from} to {to}.");

        IEnumerable<int> Beside(EntityId building) =>
            RoadGround.CellsUnder(grid, match.GetBuilding(building).NavFootprint, roads.Rules.DoorReach).Where(ground.IsFree);
    }
}
