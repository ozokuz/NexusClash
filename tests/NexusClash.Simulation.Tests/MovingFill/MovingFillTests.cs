using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MovingFill;

/// <summary>Dunes that move with each Storm (ADR 0057): what they bury and free, whose buildings, and where they never lie.</summary>
public sealed class MovingFillTests
{
    private const int Storms = 30;

    /// <summary>It goes where its ring said, with the wind. What it lay on is as it was, and what it comes to is buried.</summary>
    [Fact]
    public void AStormMovesADuneWithItsWindAndFreesWhatItLeaves()
    {
        Match match = Begin();
        EntityId left = match.AddDeposit(ShippedGoods.Ore, Vector3.Zero, 500);
        match.StageMovingPiece(Vector3.Zero);
        Assert.True(match.GetDeposit(left).IsDepleted);
        Assert.Equal(0, match.ExtractFromDeposit(left, 10));
        ComingDeposit ring = Assert.Single(Announce(match, 1));
        Vector3 wind = new(MathF.Sin(match.ComingStorm.WindYaw), 0f, MathF.Cos(match.ComingStorm.WindYaw));
        Assert.InRange(Vector3.Dot(ring.Place, wind), 6f, 9f);
        EntityId reached = match.AddDeposit(ShippedGoods.Ore, ring.Place, 300);
        EntityId bystander = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), ring.Place + new Vector3(2.5f, 0f, 0f));

        RunThroughStorm(match);

        Assert.Equal(ring.Place, match.MovingPieces[0].Place);
        Assert.Equal(500, match.GetDeposit(left).RemainingYield);
        Assert.True(match.GetDeposit(reached).IsBuried);
        Assert.False(match.GetDeposit(reached).HasSomethingReady);
        Assert.True(UnitMover.FlatDistance(match.GetUnit(bystander).Position, ring.Place) > 3f);
    }

    /// <summary>Its door is shut, but it keeps its HP and Goods, and two Workers dig it out in about a minute. The next Storm makes the dune anew.</summary>
    [Fact]
    public void ABuriedBuildingLosesNothingAndCanBeDugOut()
    {
        Match match = Begin();
        EntityId id = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-4f, 0f, 0f));
        match.StageGoods(id, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 7)]);
        BuildingState depot = match.GetBuilding(id);
        EntityId dune = match.StageMovingPiece(depot.Position).Piece;
        ScenarioKeyframes.Step(match);
        Assert.False(depot.IsStanding);

        EntityId[] diggers = TestWrecks.WorkersBeside(match, depot.Position);
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Clear, diggers, dune).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => depot.IsStanding, 75f), "It is still buried.");

        Assert.Equal(depot.MaxHp, depot.Hp);
        Assert.Equal(7, TestCarts.HeldAt(match, id, TestColonies.Planks));
        Assert.Single(Announce(match, 1));
    }

    [Fact]
    public void InAStormABuildingOfEverybodyIsBuriedOrNobodys()
    {
        Match match = Begin();
        foreach ((SideId side, float x) in new[] { (SideId.Cyan, -8f), (SideId.Orange, 8f) })
        {
            match.AddBuilding(side, TestColonies.Depot, new Vector3(x, 0f, 8f));
            match.StageMovingPiece(new Vector3(x, 0f, 15f));
            match.StageMovingPiece(new Vector3(x, 0f, 1f));
        }

        // Cyan alone would be hit more often.
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(-8f, 0f, -6f));

        SideId[][] hits = [.. Enumerable.Range(1, Storms).Select(number => Announce(match, number).SelectMany(ring => match.Buildings.Where(building => Lies(ring.Place, building))).Select(building => building.Side).ToArray())];

        Assert.Contains(hits, hit => hit.Length > 0);
        Assert.Contains(hits, hit => hit.Length == 0);
        Assert.All(hits.Where(hit => hit.Length > 0), hit => Assert.Equal([SideId.Cyan, SideId.Orange], hit.Order()));
    }

    /// <summary>On a shipped Map, through some Storms: as many near each HQ, none on a well or near an HQ, and the HQs reach each other.</summary>
    [Fact]
    public void DunesNeverCutOffAnHqOrBuryAWell()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.RestlessDunes, ShippedElarans.Id);
        MovingFillRecord rules = match.Environment.MovingFill!;
        Assert.Equal(2 * rules.ForEachSide, match.MovingPieces.Count);
        Assert.Contains(match.Deposits, deposit => deposit.IsBuried && deposit.PlaceGood != null);
        for (int storm = 1; storm <= 3; storm++)
        {
            Assert.NotEmpty(Announce(match, storm));

            // The twin of ScenarioKeyframes would take most of a minute on a whole Map.
            for (bool began = false; match.IsStormOn || !began; began |= match.IsStormOn)
            {
                match.Step();
            }

            Assert.All(match.MovingPieces, piece => Assert.All(new[] { SideId.Cyan, SideId.Orange }, side => Assert.True(UnitMover.FlatDistance(piece.Place, match.HqPlaceOf(side)) >= rules.ClearOfHq)));
            Assert.DoesNotContain(match.Deposits, deposit => deposit.IsBuried && rules.Spares.Contains(deposit.Good) && deposit.PlaceGood != null);
            Assert.True(float.IsFinite(match.WaysTo(match.HqPlaceOf(SideId.Cyan), [match.HqPlaceOf(SideId.Orange)])[0]), $"Storm {storm} cut the HQs off from each other.");
        }
    }

    private static Match Begin()
    {
        Match match = TestColonies.BeginWith(whole => whole.With(environments: [.. whole.Environments.Select(world => world with { Modes = [.. world.Modes.Select(played => played.MovingFill is MovingFillRecord rules ? played with { MovingFill = rules with { ClearOfHq = 9f } } : played)] })]), world: TestColonies.RestlessDunes);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(20f, 0f, 0f));
        return match;
    }

    /// <summary>Goes to the Omen of Storm <paramref name="number"/> and returns where dunes go with it.</summary>
    private static List<ComingDeposit> Announce(Match match, int number)
    {
        match.StageWeather(WeatherPhase.Omen, 2f, number);
        ScenarioKeyframes.Step(match);
        return [.. match.ComingDeposits];
    }

    private static void RunThroughStorm(Match match)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.IsStormOn, 5f));
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 300f));
    }

    private static bool Lies(Vector3 dune, BuildingState building) => PlacementPreview.FootprintsOverlap(dune, 3f, 3f, building.Position, building.Footprint);
}
