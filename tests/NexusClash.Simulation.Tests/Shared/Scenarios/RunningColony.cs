using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// Colonies that work for an hour without a player (#177), on flat ground so that every building has its place. A street of workshops goes by the
/// HQ, a Depot with Stations and a Depot with Stations stand on either side of it, and Carts on lines bring what is gathered to the workshops.
/// </summary>
internal static partial class RunningColony
{
    public static readonly DefinitionId Clankers = new("clankers");
    public static readonly DefinitionId Elarans = new("elarans");

    /// <summary>How far the outer Depots stand from the HQ.</summary>
    private const float Out = 28f;

    /// <summary>More than an hour takes out of a Deposit.</summary>
    private const int Endless = 100_000;

    /// <summary>The middle of the street along the front of the HQ.</summary>
    private const float Street = 3.5f;

    /// <summary>What a colony gathers and makes in a world. The first of <see cref="Near"/> and <see cref="Far"/> are gathered on the two sides of the HQ.</summary>
    private sealed record Trade(string[] Near, string[] Far, string Planks, string Fuel, bool HasSawdust);

    private static Trade TradeOf(DefinitionId world) => world == LargeLongMatch.Forest
        ? new Trade(["wood", "stone", "clay"], ["ore", "coal", "crystal"], "sawmill", "coal", HasSawdust: true)
        : new Trade(["petrified_wood", "stone"], ["ore", "sulphur", "crystal"], "stone_saw", "sulphur", HasSawdust: false);

    /// <summary>What a colony makes in <paramref name="world"/> and is seen to go on making.</summary>
    public static DefinitionId[] MadeIn(DefinitionId world, bool isTown) =>
        [.. ((string[])["planks", "metal", "tools", "bricks", .. isTown ? (string[])["parts", "glass"] : []]).Select(id => new DefinitionId(id))];

    /// <summary>An HQ of the Elarans with four workshops on Dirt roads. The other Side has only its HQ.</summary>
    public static ScenarioBuilder Small(DefinitionId world) => Begin(world, Elarans, Clankers)
        .WithStep(match => Settle(match, SideId.Cyan, world, isTown: false))
        .WithStep(match => AddHq(match, SideId.Orange))
        .WithDriver(() => new Household())
        .WithDriver(() => new Elder());

    /// <summary>A town of the Clankers and one of the Elarans, both with power, a Cart Yard and Rail-bed to the outer Depots.</summary>
    public static ScenarioBuilder Town(DefinitionId world) => Begin(world, Clankers, Elarans)
        .ForEachSide((builder, side) => builder.AtTier(side, LongTiers.Town).WithStep(match => Settle(match, side, world, isTown: true)))
        .WithDriver(() => new Household())
        .WithDriver(() => new Elder());

    private static ScenarioBuilder Begin(DefinitionId world, params DefinitionId[] factions) =>
        ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).OnFlatGround(192, 64)
            .InMode(LargeLongMatch.Mode).InWorld(world).WithFactions(factions);

    private static EntityId AddHq(Match match, SideId side) => match.AddBuilding(side, match.FactionOf(side).Hq, new Vector3(side == SideId.Cyan ? -52f : 52f, 0f, 0f));

    private static void Settle(Match match, SideId side, DefinitionId world, bool isTown, bool isRaided = false)
    {
        Trade trade = TradeOf(world);
        Ground ground = new(match, side, match.GetBuilding(AddHq(match, side)).Position);
        bool isLiving = match.FactionOf(side).Power == null;
        EntityId hq = match.StartingHqOf(side);
        EntityId near = ground.Add("depot", -Out, 1f);
        EntityId far = ground.Add("depot", Out, 1f);

        // The workshops stand on both sides of two streets.
        (string Building, string? Recipe)[] shops =
        [
            (trade.Planks, null),
            (isLiving ? "smelter" : "metal_factory", (isLiving ? "smelter_" : "metal_factory_") + trade.Fuel),
            ("toolmaker", null),
            ("brickworks", "brickworks_slag_" + trade.Fuel),
            .. isTown ? (ReadOnlySpan<(string, string?)>)[("parts_workshop", null), ("glassworks", "glassworks_" + trade.Fuel), ("cart_yard", null)] : [],
            .. isRaided ? (ReadOnlySpan<(string, string?)>)[("cart_yard", null)] : [],
        ];
        Vector2[] plots = [new(7f, 0f), new(-7f, 0f), new(7f, 7f), new(0f, 7f), new(-7f, 7f), new(0f, -7f), new(7f, -7f), new(-7f, -7f)];
        for (int i = 0; i < shops.Length; i++)
        {
            EntityId shop = ground.Add(shops[i].Building, plots[i].X, plots[i].Y);
            if (shops[i].Recipe is string recipe)
            {
                match.Submit(side, MatchOrder.SwitchRecipe(side, shop, new DefinitionId(recipe)));
            }

            if (isLiving)
            {
                ground.Crew(shop);
            }
        }

        for (int heap = 0; heap < 4; heap++)
        {
            ground.Add("waste_heap", -11.5f, -2.5f + (heap * 1f));
        }

        // Whoever saws has to burn the Sawdust.
        if (trade.HasSawdust)
        {
            ground.AddGenerator("sawdust", 3.5f, -6f);
        }

        if (isTown && !isLiving)
        {
            ground.AddPower(trade.Fuel);
        }

        ground.Gather(-Out, trade.Near);
        ground.Gather(Out, trade.Far);
        ground.LayRoads(isTown);
        if (isTown || isRaided)
        {
            ScenarioStaging.SpawnNear(match, side, new DefinitionId(isLiving ? "guard" : "combat_robot"), 4, ground.At(12.5f, -10f), 0f, loaded: true);
        }

        foreach ((EntityId depot, string[] goods) in new[] { (near, trade.Near), (far, trade.Far) })
        {
            foreach (string good in goods)
            {
                ground.AddLine(depot, hq, good);
            }
        }

        ground.AddLiving(near, far, trade, isLiving, hasPower: isTown && !isLiving);

        // Robots who haul all day wear out faster than their kits come, so a town of theirs has fewer.
        foreach ((EntityId depot, int haulers) in new[] { (hq, !isTown ? 4 : isLiving ? match.Mode.Stores!.MaxHaulers : 6), (near, 2), (far, 2) })
        {
            match.Stores!.At(depot)!.Haulers = haulers;
            ground.Spawn(depot, haulers);
        }
    }

    /// <summary>The ground of one Side, with the HQ in its middle and the other Side to the right of it.</summary>
    private sealed partial class Ground(Match match, SideId side, Vector3 hq)
    {
        private readonly float _right = hq.X < 0f ? 1f : -1f;

        private DefinitionId Worker => match.FactionOf(side).OpeningUnits[0].Unit;

        public Vector3 At(float x, float z) => hq + new Vector3(_right * x, 0f, z);

        public EntityId Add(string building, float x, float z) => match.AddBuilding(side, new DefinitionId(building), At(x, z));

        public IReadOnlyList<EntityId> Spawn(EntityId beside, int count) =>
            ScenarioStaging.SpawnNear(match, side, Worker, count, match.GetBuilding(beside).Position, 3.5f);

        public void AddGenerator(string fuel, float x, float z) =>
            match.Submit(side, MatchOrder.SwitchRecipe(side, Add("generator", x, z), new DefinitionId("generator_" + fuel)));

        /// <summary>Two Generators by the outer Depot where the fuel is, a Charging Station by each of the two, and Pylons all the way between them.</summary>
        public void AddPower(string fuel)
        {
            AddGenerator(fuel, Out - 5.5f, 1.5f);
            AddGenerator(fuel, Out + 11.5f, 1.5f);
            foreach (int way in new[] { 1, -1 })
            {
                Add("charging_station", way * (Out + 7f), 1f);
                foreach (float x in new[] { 10.5f, 18.5f, 24.5f, 31.5f, 37.5f })
                {
                    Add("pylon", way * x, 1.5f);
                }
            }
        }

        /// <summary>Sends as many people into <paramref name="building"/> as work there.</summary>
        public void Crew(EntityId building)
        {
            BuildingRecord record = match.Definitions.GetBuilding(match.GetBuilding(building).Definition);
            if (record.Crew != null)
            {
                match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, Spawn(building, record.Places), building));
            }
        }

        /// <summary>A Station with three Workers for each of <paramref name="goods"/> around the Depot at <paramref name="x"/>, each beside its Deposit.</summary>
        public void Gather(float x, string[] goods)
        {
            for (int i = 0; i < goods.Length; i++)
            {
                AddStation(goods[i], x + ((i - 1) * 6f));
            }
        }

        /// <param name="isBehind">On the side of the Depot that faces away from the street.</param>
        public void AddStation(string gathered, float x, bool isBehind = false)
        {
            DefinitionId good = new(gathered);
            match.AddDeposit(good, At(x, isBehind ? -12f : 12f), Endless);
            EntityId station = match.AddBuilding(side, match.Definitions.Buildings.First(building => building.StationGood == good).Id, At(x, isBehind ? -6.5f : 6.5f));
            match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, Spawn(station, 3), station));
        }

        /// <summary>A line with a Cart and somebody to pull it.</summary>
        public void AddLine(EntityId from, EntityId to, string good)
        {
            match.AddLine(side, from, to, new DefinitionId(good), back: null, 1);
            match.AddCart(side, from);
            Spawn(from, 1);
        }

        /// <summary>The streets, and the ways to the outer Depots: Rail-bed in a town, with a road across it on either side.</summary>
        public void LayRoads(bool hasRails)
        {
            float end = Out - 9.5f;
            float start = 12.5f;
            if (hasRails)
            {
                Lay(RoadKind.RailBed, start, Street, end, Street);
                Lay(RoadKind.RailBed, -start, Street, -end, Street);
                Lay(RoadKind.Dirt, start + 3f, -8.5f, start + 3f, 8.5f);
                Lay(RoadKind.Dirt, -start - 3f, -8.5f, -start - 3f, 8.5f);
            }

            float inner = hasRails ? start - 1f : 0f;
            Lay(RoadKind.Dirt, inner, Street, -inner, Street);
            Lay(RoadKind.Dirt, hasRails ? end + 1f : 0f, Street, Out + 12f, Street);
            Lay(RoadKind.Dirt, hasRails ? -end - 1f : 0f, Street, -Out - 8f, Street);
            Lay(RoadKind.Dirt, -9.5f, -Street, 9.5f, -Street);
            Lay(RoadKind.Dirt, 3.5f, -Street, 3.5f, Street);
        }

        private void Lay(RoadKind kind, float fromX, float fromZ, float toX, float toZ)
        {
            RoadNetwork roads = match.Roads!;
            IEnumerable<NavFootprint> solids = match.Buildings.Select(building => building.NavFootprint);
            RoadGround ground = new(match.BuildGrid, roads.Cells, null, solids, roads.Codes.ToArray(), _ => true);
            foreach (DraftCell cell in ground.Draft(kind, RoadGround.CellsBetween(match.BuildGrid, CellAt(fromX, fromZ), CellAt(toX, toZ), xFirst: true)))
            {
                if (cell.Answer is not (RoadAnswer.Free or RoadAnswer.AlreadyThere))
                {
                    throw new InvalidOperationException($"No {kind} at {roads.CenterOf(cell.Cell)}: {cell.Answer}.");
                }

                roads.Set(cell.Cell, cell.Becomes);
            }
        }

        private (int X, int Z) CellAt(float x, float z) =>
            match.BuildGrid.TryCellAt(At(x, z), out int cellX, out int cellZ) ? (cellX, cellZ) : throw new InvalidOperationException($"({x}, {z}) is off the Map.");
    }

    /// <summary>
    /// Whoever lives there: every half minute they use up what was made and lies in an HQ, but for a small stock; they work long shifts for five minutes in fifteen, and turn the wheel of a
    /// Generator whose fire went out, which burns no more Sawdust than there is. It remembers nothing, so a match
    /// restored from a Keyframe goes on with a new one.
    /// </summary>
    private sealed class Household : IOrderSource
    {
        private const int Stock = 20;

        /// <summary>What they eat and what mends them is used up without that.</summary>
        private static readonly string[] _livedBy = ["rations", "paste", "water", "maintenance_kits"];

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick % (30 * TickRate.TicksPerSecond) != 0)
            {
                return;
            }

            if (match.Tick % (15 * 60 * TickRate.TicksPerSecond) is var since && since is 0 or 5 * 60 * TickRate.TicksPerSecond)
            {
                foreach (BuildingState shop in match.Buildings.Where(building => building.Definition == new DefinitionId("toolmaker") || building.Definition == new DefinitionId("smelter")))
                {
                    sink.Submit(shop.Side, MatchOrder.SetLongShift(shop.Side, shop.Id, isLong: since == 0));
                }
            }

            foreach (BuildingState generator in match.Buildings.Where(building => building.Power.IsCold && match.CountAtWheel(building, withComing: true) == 0))
            {
                List<EntityId> hands = [.. match.Units
                    .Where(unit => unit.Side == generator.Side && unit.Builder != null && match.IsUnitIdle(unit.Id))
                    .OrderBy(unit => match.IsHauler(unit.Id)).ThenBy(unit => Vector3.Distance(unit.Position, generator.Position))
                    .Select(unit => unit.Id).Take(match.Mode.Power!.WheelWorkers)];
                if (hands.Count == match.Mode.Power!.WheelWorkers)
                {
                    sink.Submit(generator.Side, MatchOrder.ForUnits(MatchOrderKind.StartGenerator, generator.Side, hands, generator.Id));
                }
            }

            foreach (BuildingState hq in match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq))
            {
                foreach (GoodAmount held in match.Stores!.HeldIn(match.Stores.At(hq.Id)!.Depot!))
                {
                    GoodRecord good = match.Definitions.GetGood(held.Good);
                    if (good is { DepositYield: 0, IsWaste: false } && !_livedBy.Contains(held.Good.Value) && held.Amount > Stock)
                    {
                        match.Stores.Note(GoodsFlow.Used, [held with { Amount = match.Stores.TakeSupply(hq.Id, held.Good, held.Amount - Stock) }]);
                    }
                }
            }
        }
    }
}
