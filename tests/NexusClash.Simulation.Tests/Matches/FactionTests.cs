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
        OpeningUnits opening = match.FactionOf(SideId.Cyan).OpeningUnits.Single();
        Assert.Equal(Enumerable.Repeat(opening.Unit, opening.Count), UnitsOf(match, SideId.Cyan));
        Assert.Equal(
            [TestFactions.Settler, TestFactions.Settler, TestFactions.Settler, TestFactions.Archer],
            UnitsOf(match, SideId.Orange));
        Assert.Equal(match.FactionOf(SideId.Cyan).OpeningGoods, TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 61, ore: 30), TestMatches.GoodsOf(match, SideId.Orange));
    }

    [Fact]
    public void TheStartingResourcesSettingScalesEachFactionsOwnOpeningGoods()
    {
        Match match = TestFactions.OnGeneratedMap(startingResourcesMultiplier: 0.5f);

        Assert.All(match.FactionOf(SideId.Cyan).OpeningGoods, good => Assert.Equal(good.Amount * 0.5f, TestMatches.GoodsOf(match, SideId.Cyan)[good.Good], 0.51f));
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
    public void AFactoryMakesOnlyTheUnitsItsDefinitionLists()
    {
        Match match = RichMatch();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _west);
        EntityId hall = match.AddBuilding(SideId.Orange, TestFactions.Hall, _east);

        Assert.Equal(OrderRejection.UnitNotProducedHere, TestOrders.Enqueue(match, SideId.Cyan, factory, TestFactions.Archer).Rejection);
        Assert.Equal(OrderRejection.UnitNotProducedHere, TestOrders.Enqueue(match, SideId.Orange, hall, TestMatches.CombatRobot).Rejection);
        Assert.Equal(OrderRejection.InvalidUnitType, TestOrders.Enqueue(match, SideId.Orange, hall, new DefinitionId("dragon")).Rejection);

        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.CombatRobot).Succeeded);
        Assert.True(TestOrders.Enqueue(match, SideId.Orange, hall, TestFactions.Archer).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Count == 2, 10f));
        Assert.Equal([TestMatches.CombatRobot], UnitsOf(match, SideId.Cyan));
        Assert.Equal([TestFactions.Archer], UnitsOf(match, SideId.Orange));
    }

    [Fact]
    public void EachSideIsHeldToItsOwnFactionsUnitCap()
    {
        Match match = RichMatch();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, _west);
        EntityId hall = match.AddBuilding(SideId.Orange, TestFactions.Hall, _east);
        for (int i = 0; i < TestFactions.SettlersCap; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-12f + (2f * i), 0f, 12f));
            match.SpawnUnit(SideId.Orange, TestFactions.Settler, new Vector3(-12f + (2f * i), 0f, -12f));
        }

        TestOrders.Enqueue(match, SideId.Cyan, factory, TestMatches.Worker);
        TestOrders.Enqueue(match, SideId.Orange, hall, TestFactions.Settler);

        Assert.True(match.GetBuilding(factory).ProductionBuilding!.HasActiveBuild);
        Assert.False(match.GetBuilding(hall).ProductionBuilding!.HasActiveBuild);
        Assert.Equal(ProductionBlock.UnitCap, match.GetBuilding(hall).ProductionBuilding!.Block);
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
        EntityId builder = match.SpawnUnit(SideId.Orange, TestFactions.Settler, new Vector3(4f, 0f, 8f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [builder], second.Created).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(second.Created).IsUnderConstruction, 90f));

        TestDamage.QueueDestroy(match, first);
        TestMatches.RunTicks(match, 1);

        Assert.False(match.TryGetBuilding(first, out _));
        Assert.False(match.IsDefeated(SideId.Orange));
        Assert.Equal(1, TestMatches.FinishedHqsOf(match, SideId.Orange));
    }

    [Fact]
    public void AnIdleUnitHealsAtItsFactionsKeep()
    {
        Match match = RichMatch();
        match.AddBuilding(SideId.Orange, TestFactions.Keep, _east);
        EntityId settler = match.SpawnUnit(SideId.Orange, TestFactions.Settler, new Vector3(8f, 0f, 4f));
        TestDamage.Deal(match, settler, 40);
        int hurt = match.GetUnit(settler).Hp;

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(settler).Hp == match.GetUnit(settler).MaxHp, 60f));
        Assert.True(hurt < match.GetUnit(settler).MaxHp);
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
    public void EveryViewerIncludingAGuestKnowsEachSidesFactionAndUnitCap()
    {
        Match match = RichMatch();
        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange), Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            MatchView received = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;

            Assert.Equal([(TestFactions.Clankers, TestMatches.UnitCap), (TestFactions.Settlers, TestFactions.SettlersCap)],
                received.Sides.Select(side => (side.Faction, side.UnitCap)));
        }
    }

    private static IEnumerable<DefinitionId> UnitsOf(Match match, SideId side) =>
        match.Units.Where(unit => unit.Side == side).Select(unit => unit.Definition);

    /// <summary>A flat match without fog in which both Sides can pay for anything.</summary>
    private static Match RichMatch()
    {
        Match match = TestFactions.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500, 500));
        return match;
    }
}
