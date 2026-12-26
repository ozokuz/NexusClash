using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Carts, lines and Depots of Cyan in the matches of <see cref="TestRoads"/>.</summary>
internal static class TestCarts
{
    public static readonly DefinitionId Wood = new("wood");
    public static readonly DefinitionId Ore = new("ore");
    public static readonly DefinitionId CartYard = new("cart_yard");

    /// <summary>
    /// Two Depots of Cyan 24 m apart with a Dirt road between them, a Cart in the first and a Worker beside it. The first is full of Wood
    /// and the second of Ore. No line is drawn yet.
    /// </summary>
    public static (Match Match, EntityId West, EntityId East, EntityId Cart) TwoDepots(bool fogOfWar = false)
    {
        Match match = TestRoads.BeginAtOnce(fogOfWar);
        EntityId west = AddDepot(match, new Vector3(-10f, 0f, 14f), Wood, 0);
        EntityId east = AddDepot(match, new Vector3(18f, 0f, 14f), Ore, 0);
        TestMatches.RunTicks(match, 1);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-7.5f, 0f, 14.5f), new Vector3(15.5f, 0f, 14.5f));

        // Only now, as they would pay for the road.
        match.StageGoods(west, StoreRole.Depot, [new GoodAmount(Wood, 100)]);
        match.StageGoods(east, StoreRole.Depot, [new GoodAmount(Ore, 100)]);
        EntityId cart = match.AddCart(SideId.Cyan, west);
        TestColonies.WorkerBeside(match, west, new Vector3(0f, 0f, 3f));
        return (match, west, east, cart);
    }

    public static EntityId AddDepot(Match match, Vector3 at, DefinitionId good, int amount)
    {
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, at);
        match.Stores!.At(depot)!.Haulers = 0;
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(good, amount)]);
        return depot;
    }

    public static EntityId Draw(Match match, EntityId from, EntityId to, DefinitionId good, DefinitionId? back = null, int carts = 1)
    {
        OrderOutcome drawn = TestMatches.Order(match, SideId.Cyan, MatchOrder.DrawLine(SideId.Cyan, from, to, good));
        Assert.True(drawn.Succeeded, $"No line: {drawn.Rejection}.");
        if (back != null)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.SetLineReturn(SideId.Cyan, drawn.Created, back));
        }

        if (carts != 1)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.SetLineCarts, SideId.Cyan, drawn.Created, carts));
        }

        return drawn.Created;
    }

    public static CartState CartOf(Match match, EntityId id) => match.Fleet!.Find(id) ?? throw new ArgumentException($"There is no Cart {id}.", nameof(id));

    /// <summary>Where a Cart is and what it is doing, for a failing test.</summary>
    public static string Describe(CartState cart) =>
        $"The Cart is {cart.Activity} on the {cart.Place} at {cart.Position} with {cart.Amount}, step {cart.Front} of {cart.LastStep}, pulled by {cart.Puller} ({cart.IsHarnessed}).";

    public static int HeldAt(Match match, EntityId depot, DefinitionId good) => TestColonies.In(match, depot, StoreRole.Depot)[good];

    /// <summary>
    /// A square ring of road with a Depot on each side, joined to it by one road at a crossing, and <paramref name="carts"/> Carts with their
    /// Workers that all have to go half round it: more than it holds. They lose their patience after <paramref name="patience"/> seconds.
    /// A Cart Yard in the middle has Goods to mend them.
    /// </summary>
    public static Match Ring(int carts, float patience)
    {
        const float reach = 4.5f;
        Match match = TestRoads.BeginAtOnce(changes: [FormattableString.Invariant($"modes.long_combined.Carts.PatienceSeconds={patience}"), $"modes.long_combined.Carts.MaxPerSide={carts}"]);
        Vector3[] places = [new(-13.5f, 0f, 0f), new(0f, 0f, -13.5f), new(13.5f, 0f, 0f), new(0f, 0f, 13.5f)];
        DefinitionId[] goods = [Wood, Ore, TestColonies.Planks, TestColonies.Stone];
        var depots = new EntityId[places.Length];
        for (int i = 0; i < places.Length; i++)
        {
            depots[i] = AddDepot(match, places[i], goods[i], 100_000);
            match.Stores!.At(depots[i])!.Depot!.Room = 1_000_000;
        }

        EntityId yard = match.AddBuilding(SideId.Cyan, CartYard, Vector3.Zero);
        match.StageGoods(yard, StoreRole.InTray, match.Mode.Carts!.RepairPrice.Times(1000));
        TestMatches.RunTicks(match, 1);
        for (int turn = 0; turn < 4; turn++)
        {
            TestRoads.Lay(match, RoadKind.Dirt, Turned(new Vector3(-reach, 0f, -reach)), Turned(new Vector3(-reach, 0f, reach)));
            TestRoads.Lay(match, RoadKind.Dirt, Turned(new Vector3(-10.5f, 0f, 0.5f)), Turned(new Vector3(-reach, 0f, 0.5f)));

            Vector3 Turned(Vector3 point)
            {
                for (int quarter = 0; quarter < turn; quarter++)
                {
                    point = new Vector3(point.Z, point.Y, -point.X);
                }

                return point;
            }
        }

        for (int i = 0; i < carts; i++)
        {
            match.AddCart(SideId.Cyan, depots[i % depots.Length]);
            TestColonies.WorkerBeside(match, depots[i % depots.Length], new Vector3(((i / 4) % 5) - 2f, 0f, 3f + (i / 20)));
        }

        for (int from = 0; from < depots.Length; from++)
        {
            int to = (from + 2) % depots.Length;
            Draw(match, depots[from], depots[to], goods[from], goods[to], carts / depots.Length);
        }

        return match;
    }

    public static int DeliveredBy(Match match)
    {
        int sum = 0;
        foreach (CartLine line in match.Fleet!.Lines)
        {
            sum += line.Delivered.There + line.Delivered.Back;
        }

        return sum;
    }

    public static IEnumerable<CartState> CartsOf(Match match) => match.Fleet!.Carts.Where(cart => cart.Side == SideId.Cyan);
}
