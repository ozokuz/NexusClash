using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Great Domes (<see cref="RoofRecord"/>): a roof that is in nobody's way and keeps every Storm off, for as long as it has power and whole glass.</summary>
public sealed class GreatDomeTests
{
    private static readonly DefinitionId _dome = new("great_dome");
    private static readonly Vector3 _place = new(8.5f, 0f, 0.5f);

    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void NobodyUnderTheDomeStandsInAStormUntilItsPowerOrItsGlassIsGone(string world)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, world: new DefinitionId(world));
        EntityId dome = TestPower.Add(match, _dome, _place.X, _place.Z);
        EntityId pylon = AddPower(match);
        UnitState under = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _place + new Vector3(4f, 0f, 4f)));
        UnitState outside = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _place + new Vector3(0f, 0f, -12f)));
        match.StageWeather(WeatherPhase.Storm, 100f);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.Equal((true, false), (match.IsSafeFromStorm(under.Position, SideId.Orange), match.IsSafeFromStorm(outside.Position, SideId.Cyan)));
        Assert.Equal(under.MaxHp, under.Hp);

        BuildingState building = match.GetBuilding(dome);
        building.TakeDamage((building.MaxHp / 2) + 1, 1f);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(new RoofView(IsWhole: false, HasPower: true), RoofOf(match, dome));
        Assert.False(match.IsSafeFromStorm(under.Position, SideId.Cyan));

        building.Repair(building.MaxHp);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.IsSafeFromStorm(under.Position, SideId.Cyan));
        TestPower.Destroy(match, pylon);
        Assert.False(match.IsSafeFromStorm(under.Position, SideId.Cyan));
    }

    /// <summary>Built over a colony that goes on under it, with people in the middle of the site; the preview under the cursor says the same.</summary>
    [Fact]
    public void TheDomeIsInNobodysWayAndOnlyAnotherDomeIsInIts()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        TestPower.Add(match, TestPower.Pylon, _place.X, _place.Z);
        UnitState idler = match.GetUnit(match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), _place + new Vector3(3f, 0f, 0f)));
        BuildPlacement placement = match.BuildGrid.Near(match.Definitions.GetBuilding(_dome), _place, BuildRotation.Deg0);
        match.StageTechnologies(SideId.Cyan, [_dome]);
        match.StageTechnologies(SideId.Orange, [_dome]);
        Assert.Equal(PlacementRejection.None, RejectionOf(match, SideId.Cyan, _dome, _place));

        OrderOutcome placed = TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, _dome, placement));
        Assert.True(placed.Succeeded, placed.Rejection.ToString());
        BuildingState dome = match.Buildings.Single(building => building.Definition == _dome);
        Assert.Equal(PlacementRejection.None, RejectionOf(match, SideId.Cyan, TestColonies.Depot, _place + new Vector3(-3f, 0f, 3f)));
        Assert.Equal(PlacementRejection.BlockedByBuilding, RejectionOf(match, SideId.Orange, _dome, _place + new Vector3(4f, 0f, 0f)));

        match.StageGoods(dome.Id, StoreRole.Site, match.Definitions.GetBuilding(_dome).Cost);
        UnitState builder = match.GetUnit(TestColonies.WorkersOf(match)[0]);
        TestOrders.For(match, MatchOrderKind.Build, [builder.Id], dome.Id);
        Assert.True(TestMatches.RunUntil(match, () => !dome.IsUnderConstruction, 150f), "Somebody under it kept it from going up.");
        Assert.True(idler.IsAlive && Vector3.Distance(idler.Position, _place) < 4f);

        // A match that goes on from here is in nobody's way either.
        Match resumed = TestColonies.Begin(TestFactions.Clankers);
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        Assert.Equal(match.Pathfinder.Footprints.Count, resumed.Pathfinder.Footprints.Count);

        // Straight through, from one side to the other.
        idler.Position = _place + new Vector3(3f, 0f, -9f);
        TestOrders.Move(match, SideId.Orange, [idler.Id], _place + new Vector3(3f, 0f, 9f));
        TestMatches.RunTicks(match, 2);
        Assert.InRange(idler.Mover.RemainingPath.Append(idler.Position).Max(at => System.MathF.Abs(at.X - _place.X - 3f)), 0f, 1f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStormThatHarmsNothingIsTheBreakthrough(bool everybodyIsIn)
    {
        Match match = Begin([Technology(First, Granary) with { Breakthrough = [new DeedRecord(DeedKind.PassStormUnharmed)] }]);
        TestWeather.AddShelter(match, new Vector3(-8f, 0f, 8f));
        match.StageWeather(WeatherPhase.Omen, 30f);
        if (everybodyIsIn)
        {
            TestWeather.RingAndWait(match);
        }

        match.StageWeather(WeatherPhase.Storm, 5f);
        TestMatches.RunTicks(match, 6 * TickRate.TicksPerSecond);
        Assert.Equal(everybodyIsIn ? Knowledge / 2 : Knowledge, NoteOf(match, First).Price);
    }

    /// <summary>A strike can't reach a tree under it, and neither can the fire of one that burns right beside it.</summary>
    [Fact]
    public void FireStopsAtTheDome()
    {
        const string strikes = "environments.forest_world.Storm.Hazards.lightning.Strikes.";
        Match match = TestColonies.BeginWith(OpenCountry.Clear, TestFactions.Clankers, changes: [strikes + "Reach=200", strikes + "FirePercent=100"]);
        EntityId dome = TestPower.Add(match, _dome, _place.X, _place.Z);
        AddPower(match);
        float edge = _place.X + (match.GetBuilding(dome).Footprint.X * 0.5f);
        EntityId[] trees = [.. new[] { 3f, 1f, -1f }.Select(from => match.AddDeposit(TestCarts.Wood, new Vector3(edge + from, 0f, _place.Z), 100))];
        match.StageWeather(WeatherPhase.Storm);
        Assert.True(TestMatches.RunUntil(match, () => trees[..2].All(tree => match.GetDeposit(tree).RemainingYield < 100), 20f), "The fire didn't go from one to the other.");
        Assert.Equal(100, match.GetDeposit(trees[2]).RemainingYield);
    }

    /// <summary>Under the dome too: what a Storm hits outside takes the power with it.</summary>
    private static EntityId AddPower(Match match)
    {
        EntityId pylon = TestPower.Add(match, TestPower.Pylon, _place.X - 3f, _place.Z);
        EntityId store = TestPower.Add(match, TestPower.Accumulator, _place.X, _place.Z);
        match.GetBuilding(store).Power.Charge = 1_000_000;
        TestMatches.RunTicks(match, 2);
        return pylon;
    }

    private static PlacementRejection RejectionOf(Match match, SideId side, DefinitionId building, Vector3 place)
    {
        PlacementRejection answer = match.CheckPlacement(side, building, place).Rejection;
        Assert.Equal(answer, PlacementPreview.Check(Observer.Observe(match, Viewer.Of(side)), match.Definitions, match.Settings, side, building, place).Rejection);
        return answer;
    }

    private static RoofView? RoofOf(Match match, EntityId dome) =>
        Observer.Observe(match, Viewer.Of(SideId.Orange)).Buildings.Single(building => building.Id == dome).KnowHow?.Roof;
}
