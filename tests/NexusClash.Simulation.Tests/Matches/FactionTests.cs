using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>
/// Each Side plays its own Faction: what it opens with, may place and produce and grow to. Cyan plays
/// the Clankers and Orange the test-only Settlers (<see cref="TestFactions"/>).
/// </summary>
public sealed class FactionTests
{
    private static readonly Vector3 _west = new(-8f, 0f, 0f);
    private static readonly Vector3 _east = new(8f, 0f, 0f);

    [Fact]
    public void TheSidesOpenAsTheirFactionsDo()
    {
        Match match = TestFactions.OnGeneratedMap();

        Assert.Equal(TestMatches.Hq, match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Definition);
        Assert.Equal(TestFactions.Keep, match.GetBuilding(match.StartingHqOf(SideId.Orange)).Definition);
        Assert.Equal(Enumerable.Repeat(TestMatches.Worker, 4), RobotsOf(match, SideId.Cyan));
        Assert.Equal(
            [TestFactions.Settler, TestFactions.Settler, TestFactions.Settler, TestFactions.Archer],
            RobotsOf(match, SideId.Orange));
        Assert.Equal(ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, ammo: 24), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 61, ore: 30), TestMatches.GoodsOf(match, SideId.Orange));
    }

    [Fact]
    public void TheStartingResourcesSettingScalesEachFactionsOwnOpeningGoods()
    {
        Match match = TestFactions.OnGeneratedMap(startingResourcesMultiplier: 0.5f);

        Assert.Equal(ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, ammo: 12), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 30, ore: 15), TestMatches.GoodsOf(match, SideId.Orange));
    }

    [Fact]
    public void EverySidePlaysTheFirstFactionWhenTheSettingsNameNone()
    {
        Match match = TestFactions.OnGeneratedMap(factions: []);

        Assert.All(MatchFormats.Sides(MatchFormat.OneVsOne), side => Assert.Equal(TestFactions.Clankers, match.FactionOf(side).Id));
    }

    [Fact]
    public void TheSettingsMustNameAKnownFactionForEverySide()
    {
        Assert.Throws<ArgumentException>(() => TestFactions.OnGeneratedMap(factions: [TestFactions.Settlers]));
        Assert.Throws<ArgumentException>(() => TestFactions.OnGeneratedMap(factions: [TestFactions.Clankers, new DefinitionId("elves")]));
    }

    [Fact]
    public void ASideCannotPlaceAnotherFactionsBuilding()
    {
        Match match = RichMatch();

        Assert.Equal(OrderRejection.BuildingNotInFaction, TestMatches.Place(match, SideId.Cyan, TestFactions.Lodge, _west).Rejection);
        Assert.Equal(OrderRejection.BuildingNotInFaction, TestMatches.Place(match, SideId.Orange, TestMatches.Station, _east).Rejection);
        Assert.Empty(match.Buildings);
        Assert.Equal(500, TestMatches.GoodsOf(match, SideId.Cyan).Wood);

        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _west).Succeeded);
        Assert.True(TestMatches.Place(match, SideId.Orange, TestFactions.Lodge, _east).Succeeded);
    }

    [Fact]
    public void BothFactionsCanPlaceABuildingTheyShare()
    {
        Match match = RichMatch();

        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.MetalFactory, _west).Succeeded);
        Assert.True(TestMatches.Place(match, SideId.Orange, TestMatches.MetalFactory, _east).Succeeded);
    }

    [Fact]
    public void ThePlacementChecksAgreeWithTheOrder()
    {
        Match match = RichMatch();

        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            MatchView view = Observer.Observe(match, Viewer.Of(side));
            foreach (DefinitionId building in new[] { TestMatches.Station, TestFactions.Lodge, TestMatches.MetalFactory })
            {
                PlacementRejection expected = match.FactionOf(side).CanPlace(building) ? PlacementRejection.None : PlacementRejection.NotInFaction;

                PlacementCheck check = match.CheckPlacement(side, building, _west);
                PlacementCheck preview = PlacementPreview.Check(view, match.Definitions, match.Settings, side, building, _west);

                Assert.Equal(expected, check.Rejection);
                Assert.Equal(check, preview);
                Assert.Equal(expected, OrderRejections.ToPlacement(OrderRejections.From(expected)));
            }
        }
    }

    [Fact]
    public void AFactoryMakesOnlyTheRobotsItsDefinitionLists()
    {
        Match match = RichMatch();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _west);
        EntityId hall = match.AddBuilding(SideId.Orange, TestFactions.Hall, _east);

        Assert.Equal(OrderRejection.RobotNotProducedHere, TestOrders.Enqueue(match, SideId.Cyan, factory, TestFactions.Archer).Rejection);
        Assert.Equal(OrderRejection.RobotNotProducedHere, TestOrders.Enqueue(match, SideId.Orange, hall, TestMatches.CombatRobot).Rejection);
        Assert.Equal(OrderRejection.InvalidRobotType, TestOrders.Enqueue(match, SideId.Orange, hall, new DefinitionId("dragon")).Rejection);

        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.CombatRobot).Succeeded);
        Assert.True(TestOrders.Enqueue(match, SideId.Orange, hall, TestFactions.Archer).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Robots.Count == 2, 10f));
        Assert.Equal([TestMatches.CombatRobot], RobotsOf(match, SideId.Cyan));
        Assert.Equal([TestFactions.Archer], RobotsOf(match, SideId.Orange));
    }

    [Fact]
    public void EachSideIsHeldToItsOwnFactionsRobotCap()
    {
        Match match = RichMatch();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _west);
        EntityId hall = match.AddBuilding(SideId.Orange, TestFactions.Hall, _east);
        for (int i = 0; i < TestFactions.SettlersCap; i++)
        {
            match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-12f + (2f * i), 0f, 12f));
            match.SpawnRobot(SideId.Orange, TestFactions.Settler, new Vector3(-12f + (2f * i), 0f, -12f));
        }

        TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker);
        TestOrders.Enqueue(match, SideId.Orange, hall, TestFactions.Settler);

        Assert.True(match.GetBuilding(factory).RobotFactory!.HasActiveBuild);
        Assert.False(match.GetBuilding(hall).RobotFactory!.HasActiveBuild);
        Assert.Equal(ProductionBlock.RobotCap, match.GetBuilding(hall).RobotFactory!.Block);
    }

    [Fact]
    public void ASideIsDefeatedWhenItsLastKeepFalls()
    {
        Match match = RichMatch();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _west);
        EntityId keep = match.AddBuilding(SideId.Orange, TestFactions.Keep, _east);

        TestDamage.QueueDestroy(match, keep);
        TestMatches.RunTicks(match, 1);

        Assert.True(match.IsDefeated(SideId.Orange));
        Assert.Equal(MatchEndReason.HqDestroyed, match.Outcome.EndReason);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.OneVsOne, SideId.Cyan), match.Outcome.WinningTeam);
    }

    [Fact]
    public void ASecondKeepKeepsItsSideInAndAThirdIsRefused()
    {
        Match match = RichMatch();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _west);
        EntityId first = match.AddBuilding(SideId.Orange, TestFactions.Keep, _east);

        Assert.Equal(OrderRejection.HqNeedsAnotherHq, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, first).Rejection);
        Assert.Equal(OrderRejection.CannotDemolishHq, TestOrders.OnBuilding(match, MatchOrderKind.Demolish, first).Rejection);
        OrderOutcome second = TestMatches.Place(match, SideId.Orange, TestFactions.Keep, new Vector3(8f, 0f, 8f));
        Assert.True(second.Succeeded);
        Assert.Equal(OrderRejection.BuildingLimitReached, TestMatches.Place(match, SideId.Orange, TestFactions.Keep, new Vector3(8f, 0f, -8f)).Rejection);
        EntityId builder = match.SpawnRobot(SideId.Orange, TestFactions.Settler, new Vector3(4f, 0f, 8f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [builder], second.Created).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(second.Created).IsUnderConstruction, 90f));

        TestDamage.QueueDestroy(match, first);
        TestMatches.RunTicks(match, 1);

        Assert.False(match.TryGetBuilding(first, out _));
        Assert.False(match.IsDefeated(SideId.Orange));
        Assert.Equal(1, TestMatches.FinishedHqsOf(match, SideId.Orange));
    }

    [Fact]
    public void AnIdleRobotHealsAtItsFactionsKeep()
    {
        Match match = RichMatch();
        match.AddBuilding(SideId.Orange, TestFactions.Keep, _east);
        EntityId settler = match.SpawnRobot(SideId.Orange, TestFactions.Settler, new Vector3(8f, 0f, 4f));
        TestDamage.Deal(match, settler, 40);
        int hurt = match.GetRobot(settler).Hp;

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(settler).Hp == match.GetRobot(settler).MaxHp, 60f));
        Assert.True(hurt < match.GetRobot(settler).MaxHp);
    }

    [Fact]
    public void AKeepSeesAsFarAsItsOwnDefinitionSaysAndIsKnownToTheSidesThatStartKnowingHqs()
    {
        Match match = TestFactions.OnFlatGround(fogOfWar: true, sidesKnowingEnemyHqs: [SideId.Cyan]);
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-12f, 0f, -12f));
        EntityId keep = match.AddBuilding(SideId.Orange, TestFactions.Keep, new Vector3(12f, 0f, 12f));
        TestMatches.RunTicks(match, 1);

        // The Clankers' HQ sees 14 m and the Keep 10.5 m: 12 m along x from each centre.
        Assert.True(match.Fog.IsVisible(SideId.Cyan, new Vector3(0f, 0f, -12f)));
        Assert.False(match.Fog.IsVisible(SideId.Orange, new Vector3(0f, 0f, 12f)));
        Assert.True(match.Fog.IsVisible(SideId.Orange, new Vector3(4f, 0f, 12f)));
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, keep));
        Assert.True(match.Fog.CanTarget(SideId.Cyan, keep));
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(keep, out BuildingView remembered));
        Assert.Equal(TestFactions.Keep, remembered.Definition);
    }

    [Fact]
    public void EveryViewerIncludingAGuestKnowsEachSidesFactionAndRobotCap()
    {
        Match match = RichMatch();
        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange), Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            MatchView received = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;

            Assert.Equal([(TestFactions.Clankers, TestMatches.RobotCap), (TestFactions.Settlers, TestFactions.SettlersCap)],
                received.Sides.Select(side => (side.Faction, side.RobotCap)));
        }
    }

    private static IEnumerable<DefinitionId> RobotsOf(Match match, SideId side) =>
        match.Robots.Where(robot => robot.Side == side).Select(robot => robot.Definition);

    /// <summary>A flat match without fog in which both Sides can pay for anything.</summary>
    private static Match RichMatch()
    {
        Match match = TestFactions.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500, 500));
        return match;
    }
}
