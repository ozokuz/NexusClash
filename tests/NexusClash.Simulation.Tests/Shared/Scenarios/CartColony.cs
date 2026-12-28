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

    private const int GoodsInDepot = 5000;
    private const int RoomInDepot = 1_000_000;

    /// <summary>A colony of each of two Sides with two Depots and four Carts.</summary>
    public static ScenarioBuilder Small(int seed) => Declare(seed, depots: 2, carts: 4, isTrunk: false);

    /// <summary>A colony of each of two Sides with four Depots and more Carts than its few roads take.</summary>
    public static ScenarioBuilder Jammed(int seed) => Declare(seed, depots: 4, carts: 56, isTrunk: true);

    private static ScenarioBuilder Declare(int seed, int depots, int carts, bool isTrunk)
    {
        var builder = ScenarioBuilder.OnGeneratedMap(seed);
        return builder.InOpenCountry().InMode(LargeLongMatch.Mode).InWorld(LargeLongMatch.Forest).ForEachSide((b, side) => b.AtTier(side, LongTiers.Capital).WithStep(match =>
        {
            for (int i = 0; i < depots; i++)
            {
                Stock(match, ScenarioStaging.AddNearHq(match, side, _depot, finished: true, reach: 40f, from: 14f));
            }

            Stock(match, match.StartingHqOf(side));
            AddLines(match, side, carts, isTrunk);
            ScenarioStaging.SpawnNearHq(match, side, _worker, carts, loaded: false, side);
        }));
    }

    /// <summary>Fills <paramref name="depot"/> with every Good and makes room for a whole match of them.</summary>
    public static void Stock(Match match, EntityId depot)
    {
        BuildingStores at = match.Stores!.At(depot)!;
        at.Depot!.Room = RoomInDepot;
        match.StageGoods(depot, StoreRole.Depot, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, GoodsInDepot))]);
    }

    /// <summary>
    /// Joins the HQ of <paramref name="side"/> with each of its Depots by road, and has <paramref name="carts"/> Carts bring Goods out and others
    /// back. Whoever pulls them must be there already or come. With <paramref name="isTrunk"/> all of them share as much road as they can, and the
    /// lines go on through each other's crossings from Depot to Depot.
    /// </summary>
    public static void AddLines(Match match, SideId side, int carts, bool isTrunk = false)
    {
        EntityId hq = match.StartingHqOf(side);
        EntityId[] depots = [.. match.Stores!.Buildings.Where(at => at.Side == side && at.Depot != null && at.Building != hq).Select(at => at.Building)];
        List<int> trunk = [];
        for (int i = 0; i < depots.Length; i++)
        {
            Join(match, isTrunk ? trunk : [], hq, depots[i], trunk);
        }

        for (int i = 0; i < depots.Length; i++)
        {
            EntityId from = isTrunk ? depots[(i + (depots.Length / 2)) % depots.Length] : hq;
            match.AddLine(side, from, depots[i], ShippedGoods.Wood, back: ShippedGoods.Ore, (carts + i) / depots.Length);
        }

        for (int have = match.Fleet!.Carts.Count(cart => cart.Side == side); have < carts; have++)
        {
            match.AddCart(side, have % 2 == 0 ? hq : depots[have / 2 % depots.Length]);
        }
    }

    /// <summary>Joins two buildings by the shortest Dirt road there can be, along roads that are there already.</summary>
    public static void Join(Match match, EntityId from, EntityId to) => Join(match, [], from, to, []);

    /// <summary>Lays a Dirt road between two buildings round what stands in the way. It begins at one of <paramref name="starts"/>, or beside the first building without any, and follows roads that are there. Its cells go into <paramref name="laid"/>.</summary>
    private static void Join(Match match, List<int> starts, EntityId from, EntityId to, List<int> laid)
    {
        RoadNetwork roads = match.Roads!;
        BuildGrid grid = match.BuildGrid;
        IEnumerable<NavFootprint> solids = match.Buildings.Select(building => building.NavFootprint)
            .Concat(match.Deposits.Select(deposit => new NavFootprint(deposit.Position, deposit.Footprint)))
            .Concat(RoadGround.ObstaclesOf(match.Map));
        RoadGround ground = new(grid, roads.Cells, match.Map?.Terrain, solids, roads.Codes.ToArray(), _ => true);
        HashSet<int> ends = [.. Beside(to)];
        Dictionary<int, int> before = [];
        PriorityQueue<int, (float, int)> open = new();
        Dictionary<int, float> costs = [];
        foreach (int cell in starts.Count > 0 ? starts : Beside(from))
        {
            costs[cell] = 0f;
            open.Enqueue(cell, (0f, cell));
        }

        while (open.TryDequeue(out int cell, out (float Cost, int Cell) reached))
        {
            if (ends.Contains(cell))
            {
                for (int? step = cell; step is int on; step = before.TryGetValue(on, out int last) ? last : null)
                {
                    laid.Add(on);
                    if (roads.Codes[on] == 0)
                    {
                        roads.Set(on, RoadCell.Of(RoadKind.Dirt));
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
