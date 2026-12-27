using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>Half a Bridge's kind of contest, and the Ramp it opens: work that everybody may share in, and a toll for those who did.</summary>
public sealed class BridgeTests
{
    private const int Toll = 30;
    private const int Stay = 80;

    private static readonly DefinitionId _use = new("test_bridge");
    private static readonly DefinitionId _house = new("sawmill");
    private static readonly DefinitionId _mode = new("short_economy");

    /// <summary>12 Wood at 10 Credits and 4 Crystal at 30: as dear as each other.</summary>
    private static readonly MapEventsRecord _events = TestMapEvents.With(TestMapEvents.Barge with
    {
        Id = _use,
        Places = [PlaceSharing.Everyone],
        Use = _use,
        StaysOpen = true,
        StaySeconds = Stay,
        Contest = new ShareWork([new WorkNeed(ShippedGoods.Wood, 12), new WorkNeed(ShippedGoods.Crystal, 4)], PerTrip: 4),
        Rewards = [new OpenRamp(Toll)],
        Unanswered = [],
    }) with
    { ClosedRamp = new ClosedRampRules(_use, UnfairPerMille: 400, LeastCells: 150, LeastGainPerMille: 100, MostDetourPerMille: 50) };

    [Fact]
    public void WhoeverGaveSomethingSharesTheTollOfEveryBuildingBehindIt()
    {
        Match match = Create();
        (Vector3 foot, Vector3 top) = Ends(match);
        float around = LengthOf(match, foot, top);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Give(match, SideId.Orange, ShippedGoods.Wood, 12, foot);
        Give(match, SideId.Orange, ShippedGoods.Crystal, 2, foot);
        TestKeyframes.AssertPlaysOn(match, Create, each => TestMatches.RunUntil(each, () => Work(each) is { } work && work.Come(0) == 12 && work.Come(1) == 2, 30));
        Assert.True(LengthOf(match, foot, top) >= around);

        Give(match, SideId.Cyan, ShippedGoods.Crystal, 5, foot);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, 30));
        Assert.Equal([(SideId.Cyan, 250), (SideId.Orange, 750)], match.ClosedRamp!.Shares.Select(share => (share.Side, share.PerMille)));
        Assert.Equal(3, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Crystal));
        TestMatches.RunTicks(match, 2);
        Assert.True(LengthOf(match, foot, top) < around);

        // Cyan pays for both of its buildings, and has a quarter of that back.
        var inward = Vector3.Normalize((top - foot) with { Y = 0f });
        EntityId[] houses = [match.AddBuilding(SideId.Cyan, _house, top + (inward * 3f)), match.AddBuilding(SideId.Cyan, _house, top + (inward * 7f))];
        Assert.All(houses, house => Assert.True(match.IsTolled(match.Buildings.Single(building => building.Id == house).Position)));
        Assert.Equal((Credits.Of(-45), Credits.Of(45)), SettleOnce(match));
    }

    /// <summary>The next event comes all the same.</summary>
    [Fact]
    public void WhatIsntDoneAtTheCloseCanStillBeFinished()
    {
        Match match = Create();
        (Vector3 foot, Vector3 top) = Ends(match);
        float around = LengthOf(match, foot, top);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Give(match, SideId.Cyan, ShippedGoods.Wood, 12, foot);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, Stay + 1));
        Assert.False(match.ClosedRamp!.IsOpen);
        EntityId left = TestMapEvents.Seen(match, SideId.Orange).LeftOpen!.Id;

        EntityId[] workers = Give(match, SideId.Orange, ShippedGoods.Crystal, 4, foot, left);
        TestKeyframes.AssertPlaysOn(match, Create, each => TestMatches.RunUntil(each, () => each.ClosedRamp!.IsOpen, 40));
        TestMatches.RunTicks(match, 2);
        Assert.True(LengthOf(match, foot, top) < around);
        Assert.Null(match.LeftOpenEvent);
        Assert.All(workers, worker => Assert.Null(match.DeliveryOf(worker)));
    }

    private static Match Create()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.ModeOrDefault(_mode);
        mode = mode with { Events = _events with { Grounds = mode.Events!.Grounds, LandingRoom = mode.Events.LandingRoom } };
        shipped = shipped.With(modes: [mode]);
        MapGenerationRules rules = mode.ApplyTo(TestMapRules.Shipped());
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.BuiltIn.First(preset => preset.Name == "Highlands").Map, 1, rules).Map!;
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, map.Seed) { Mode = _mode, Map = map, FogOfWar = true, EventSeed = 5 }, shipped, new DotRecastPathfinder(map.Terrain));

        // A house each by the Ramp, so that nobody walks far for a load.
        (Vector3 foot, Vector3 top) = Ends(match);
        var down = Vector3.Normalize((foot - top) with { Y = 0f });
        Vector3 aside = new(down.Z * 4f, 0f, down.X * 4f);
        match.AddBuilding(SideId.Cyan, _house, foot + (down * 4f) + aside);
        match.AddBuilding(SideId.Orange, _house, foot + (down * 4f) - aside);
        return match;
    }

    /// <summary>What the next settlement brings Cyan and Orange, who have all they need for their Upkeep.</summary>
    private static (Credits Cyan, Credits Orange) SettleOnce(Match match)
    {
        int every = match.Mode.Economy!.SettlementSeconds * TickRate.TicksPerSecond;
        TestMatches.RunTicks(match, (int)(every - 1 - (match.Tick % every)));
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            TestMatches.SetGoods(match, side, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 30))]);
        }

        (Credits cyan, Credits orange) = (match.BooksOf(SideId.Cyan)!.Credits, match.BooksOf(SideId.Orange)!.Credits);
        TestMatches.RunTicks(match, 1);
        return (match.BooksOf(SideId.Cyan)!.Credits - cyan, match.BooksOf(SideId.Orange)!.Credits - orange);
    }

    private static ShareWorkView? Work(Match match) => TestMapEvents.Seen(match, SideId.Cyan).Current?.Contest as ShareWorkView;

    /// <summary>The ground at both ends of the closed Ramp.</summary>
    private static (Vector3 Foot, Vector3 Top) Ends(Match match)
    {
        MapTerrain terrain = match.Settings.Map!.Terrain;
        terrain.TryWorldToCell(match.GroundsForEvents[match.ClosedRamp!.Ground].Position, out int x, out int z);
        MapRamp ramp = terrain.Ramps.Single(each => each.Contains(x, z));
        return (ramp.BottomLanding(terrain), ramp.TopLanding(terrain));
    }

    private static float LengthOf(Match match, Vector3 from, Vector3 to)
    {
        NavPath path = match.Pathfinder.FindPath(from, to);
        Assert.True(path.IsComplete);
        return path.Corners.Zip(path.Corners.Skip(1), Vector3.Distance).Sum();
    }

    /// <summary>Has two Workers by the Ramp bring <paramref name="amount"/> from its house there.</summary>
    private static EntityId[] Give(Match match, SideId side, DefinitionId good, int amount, Vector3 foot, EntityId? at = null)
    {
        TestMatches.SetGoods(match, side, [.. match.Definitions.Goods.Select(each => new GoodAmount(each.Id, each.Id == good ? amount : match.Goods.Available(side, GoodsContext.SideWide, each.Id)))]);
        EntityId[] workers = [.. Enumerable.Range(0, 2).Select(_ => match.SpawnUnit(side, TestMatches.Worker, foot))];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, workers, at ?? TestMapEvents.Seen(match, null).Current!.Id, good)).Rejection);
        return workers;
    }
}
