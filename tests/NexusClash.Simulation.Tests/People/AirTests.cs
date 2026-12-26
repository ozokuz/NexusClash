using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>The air people carry on the Mineral Planet: how long it lasts, who turns back for more, and what happens to those who don't.</summary>
public sealed class AirTests
{
    private static readonly DefinitionId _airPost = new("air_post");
    private static readonly DefinitionId _ice = new("ice");
    private static readonly Vector3 _farAway = new(24f, 0f, 0f);

    /// <summary>One builds far from the HQ and has air for half a minute. It comes back for more with time to spare, and then builds on.</summary>
    [Fact]
    public void SomebodyWhoseAirRunsLowTurnsBackInTimeAndThenTakesUpItsWorkAgain()
    {
        Match match = Begin();
        (EntityId builder, EntityId site) = SendBuilder(match);
        match.StageAir(builder, seconds: 30f);

        List<TickEvent> events = [];
        bool filled = false;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            AirState air = match.GetUnit(builder).Air!;
            filled |= air.SecondsLeft > 100f;
            return !match.GetBuilding(site).IsUnderConstruction;
        }, 200f, events), $"The site stands at {match.GetBuilding(site).ConstructionElapsed:0.0} s, with {match.GetUnit(builder).Air!.SecondsLeft:0} s of air.");

        Assert.True(filled, "It never went for air.");
        Assert.Empty(events.OfType<OutOfAir>());
        Assert.Empty(events.OfType<AirLow>());
        Assert.False(match.GetUnit(builder).IsDamaged);
    }

    [Fact]
    public void SomebodyToldToGoOnFinishesItsWorkAndIsHurtOnlyAfterItsSideHeardThatTheTankIsEmpty()
    {
        Match match = Begin();
        (EntityId builder, _) = SendBuilder(match);
        Assert.True(TestOrders.For(match, MatchOrderKind.GoOn, [builder]).Succeeded);
        match.StageAir(builder, seconds: 3f);

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => events.OfType<OutOfAir>().Any(), 5f, events), "It turned back, or nobody heard of it.");
        Assert.Equal(AirTrouble.TooLate, Assert.Single(events.OfType<AirLow>()).Trouble);
        Assert.False(match.GetUnit(builder).IsDamaged);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.True(match.GetUnit(builder).IsDamaged);
        Assert.False(match.GetUnit(builder).Air!.IsAway);
    }

    /// <summary>Nobody gets back in time from there: the Side hears it while there is still air left, and the Unit walks all the same.</summary>
    [Fact]
    public void SomebodyWhoCantGetBackInTimeSaysSoBeforeItsTankIsEmpty()
    {
        Match match = Begin();
        EntityId worker = TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(44f, 0f, 0f));
        match.StageAir(worker, seconds: 4f);
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => events.OfType<AirLow>().Any(), 3f, events);

        AirLow low = Assert.Single(events.OfType<AirLow>());
        Assert.Equal((worker, AirTrouble.TooLate), (low.Unit, low.Trouble));
        Assert.True(match.GetUnit(worker).Air is { IsEmpty: false, Phase: AirPhase.GoingBack });

        // It had nothing to do but to stand there. Told to go on it does, until it gets another Order.
        Assert.True(TestOrders.For(match, MatchOrderKind.GoOn, [worker]).Succeeded);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.True(match.GetUnit(worker).Air is { IsAway: false, GoesOn: true });
        TestOrders.Move(match, [worker], match.GetUnit(worker).Position + new Vector3(1f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Air!.Phase == AirPhase.GoingBack, 5f));
    }

    /// <summary>The post one stands by breaks. How far the next air is it has to find out, and it does so while there is time.</summary>
    [Fact]
    public void SomebodyWhosePostBreaksLeavesInTimeForTheNextAir()
    {
        Match match = Begin();
        EntityId post = match.AddBuilding(SideId.Cyan, _airPost, _farAway);
        match.StageGoods(post, StoreRole.InTray, [new GoodAmount(_ice, 1)]);
        EntityId worker = match.SpawnUnit(SideId.Cyan, match.FactionOf(SideId.Cyan).OpeningUnits[0].Unit, _farAway + new Vector3(4f, 0f, 0f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, post));
        TestMatches.RunTicks(match, 3);
        match.StageAir(worker, seconds: 30f);

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Air!.Phase == AirPhase.Filling, 40f, events));
        Assert.DoesNotContain(events, each => each is OutOfAir or AirLow);
    }

    /// <summary>To haul is no Order, and a Depot takes only who is near. One who went for air knows for whom it hauled, also when the bell rang on its way.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHaulerWhoWentForAirHaulsForItsDepotAgain(bool bellRings)
    {
        // A Depot without air of its own, so that it is far to some.
        Match match = TestColonies.Begin(world: TestColonies.MineralPlanet, changes: "buildings.depot.Covers.1.Share=50");
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, _farAway);
        match.Stores!.At(depot)!.Haulers = 1;
        EntityId hauler = TestColonies.WorkerBeside(match, depot, new Vector3(4f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsHauler(hauler), 5f));
        match.StageAir(hauler, seconds: 20f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(hauler).Air!.Phase == AirPhase.GoingBack, 20f));
        if (bellRings)
        {
            match.StageWeather(NexusClash.Simulation.Weather.WeatherPhase.Omen);
            TestWeather.RingAndWait(match);
            Assert.False(match.IsHauler(hauler));
            TestWeather.AllClear(match);
        }

        Assert.True(TestMatches.RunUntil(match, () => match.IsHauler(hauler), 60f), $"It is {match.GetUnit(hauler).Air!.Phase}.");
        Assert.Equal([hauler], match.Stores.HaulersOf(depot));
    }

    [Fact]
    public void RobotsNeedNoneAndNobodyDoesWhereThereIsAir()
    {
        Assert.All(TestColonies.Begin(TestFactions.Clankers, world: TestColonies.MineralPlanet).Units, unit => Assert.Null(unit.Air));
        Match forest = TestColonies.Begin();
        Assert.All(forest.Units, unit => Assert.Null(unit.Air));
        Assert.False(forest.Definitions.HasBuilding(_airPost));
        Assert.False(TestColonies.Begin(TestFactions.Clankers, world: TestColonies.MineralPlanet).Definitions.HasBuilding(_airPost));
    }

    /// <summary>An Air Post with one Ice keeps one who stands by it for as long as that lasts, and uses up none while nobody is there.</summary>
    [Fact]
    public void AnAirPostGivesAirForAsLongAsItHasIceAndUsesItOnlyWhileSomebodyBreathesThere()
    {
        Match match = Begin();
        EntityId post = match.AddBuilding(SideId.Cyan, _airPost, _farAway);
        match.StageGoods(post, StoreRole.InTray, [new GoodAmount(_ice, 1)]);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(1, TestColonies.In(match, post, StoreRole.InTray)[_ice]);

        EntityId worker = match.SpawnUnit(SideId.Cyan, match.FactionOf(SideId.Cyan).OpeningUnits[0].Unit, _farAway + new Vector3(4f, 0f, 0f));
        int seconds = match.Definitions.GetBuilding(_airPost).AirSupply!.Seconds;
        TestMatches.RunTicks(match, (seconds - 10) * TickRate.TicksPerSecond);
        Assert.Equal(1f, match.GetUnit(worker).Air!.PerMille / 1000f);
        Assert.Equal(0, TestColonies.In(match, post, StoreRole.InTray)[_ice]);

        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);
        Assert.True(match.GetUnit(worker).Air!.PerMille < 1000, "It still breathes there.");
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void AKeyframeKeepsEverybodysAirAndTheWayBackForIt()
    {
        StagedMatch colony = RunningColony.Small(TestColonies.MineralPlanet).Build();
        colony.RunFor(5f);
        foreach (UnitState unit in colony.Match.Units.Where((_, index) => index % 3 == 0))
        {
            colony.Match.StageAir(unit.Id, seconds: 9f);
        }

        Assert.True(colony.RunUntil(() => colony.Match.Units.Any(unit => unit.Air is { Phase: AirPhase.GoingBack }), 20f));
        StagedMatch twin = colony.RestoredTwin();
        colony.RunFor(20f);
        twin.RunFor(20f);
        Assert.Equal(colony.Match.ComputeStateHash(), twin.Match.ComputeStateHash());
    }

    /// <summary>
    /// Ten minutes of a colony of the Elarans with crews, haulers, three pulled Carts on lines, meals and people who gather by two far Depots, and Orders for
    /// nobody. Everybody works out of the air at times, and nobody ever runs out.
    /// </summary>
    [Fact]
    public void AColonyWorksOnWithoutAnybodyRunningOutOfAir()
    {
        StagedMatch colony = RunningColony.Small(TestColonies.MineralPlanet).Build();
        List<TickEvent> events = [];
        int people = colony.Match.Units.Count + colony.Match.UnitsInside.Count;
        colony.Match.StageWeather(NexusClash.Simulation.Weather.WeatherPhase.Calm, 700f);
        bool anyLow = false;
        colony.RunFor(600f, result =>
        {
            events.AddRange(result.Events.Where(each => each is OutOfAir or AirLow));
            anyLow |= colony.Match.Units.Any(unit => unit.Air is { PerMille: < 800 });
        });

        Assert.Empty(events);
        Assert.True(anyLow, "Nobody ever left the air for long.");
        Assert.Equal(people, colony.Match.Units.Count + colony.Match.UnitsInside.Count);
        Assert.Null(colony.Match.FindGoodsError());
    }

    private static Match Begin() => TestColonies.Begin(world: TestColonies.MineralPlanet);

    /// <summary>Somebody who builds a Depot far out, for which everything lies there.</summary>
    private static (EntityId Builder, EntityId Site) SendBuilder(Match match)
    {
        EntityId builder = TestColonies.WorkersOf(match)[0];
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, _farAway).Created;
        match.StageGoods(site, StoreRole.Site, match.Definitions.GetBuilding(TestColonies.Depot).Cost);
        TestOrders.For(match, MatchOrderKind.Build, [builder], site);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(site).ConstructionElapsed > 0f, 60f), "It never got there.");
        return (builder, site);
    }
}
