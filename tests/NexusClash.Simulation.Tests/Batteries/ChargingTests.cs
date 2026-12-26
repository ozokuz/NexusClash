using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Batteries;

/// <summary>Robots use up their batteries, go to charge in time and come back, and say so when they can't.</summary>
public sealed class ChargingTests
{
    [Fact]
    public void ABatteryEmptiesWithWorkFasterWithALoadAndSlowerAtRest()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId rests = TestBatteries.Robot(match, 0f, -10f);
        TestOrders.Submit(match, MatchOrderKind.SetAutoRearm, SideId.Cyan, [rests]); // Or it walks off to fill its Magazine.
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { IsOnRoad: true, Load: not null }, 60f));
        int loaded = Used(TestCarts.CartOf(match, cart).Puller);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartOf(match, cart) is { IsOnRoad: true, Load: null }, 60f));
        int empty = Used(TestCarts.CartOf(match, cart).Puller);
        int still = Used(rests);
        Assert.True(still > 0 && empty > still && loaded == empty * match.Mode.Batteries!.LoadFactor, $"{still}, {empty}, {loaded}");

        int Used(EntityId robot)
        {
            int before = TestBatteries.Of(match, robot).Charge;
            TestMatches.RunTicks(match, 30);
            return before - TestBatteries.Of(match, robot).Charge;
        }
    }

    /// <summary>Without any Order it charges at the HQ, which a new player has from the first minute, and does then what it was at before.</summary>
    [Fact]
    public void ALowRobotChargesByItselfAndGoesOnWithItsJobs()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId builder = TestColonies.WorkersOf(match)[0];
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Turret, new Vector3(-5f, 0f, 8f), underConstruction: true);
        match.StageGoods(site, StoreRole.Site, match.Definitions.GetBuilding(TestMatches.Turret).Cost);
        TestOrders.For(match, MatchOrderKind.Build, [builder], site);
        TestOrders.Queue(match, MatchOrderKind.Move, [builder], point: new Vector3(10f, 0f, 10f));
        TestMatches.RunTicks(match, 60);

        // A bad mood slows all of a Side: if that sent them sooner, they would all go at once.
        match.StageMood(SideId.Cyan, MoodStep.Low);
        TestBatteries.SetCharge(match, builder, 230);
        TestMatches.RunTicks(match, 1);
        Assert.False(TestBatteries.Of(match, builder).IsCharging);

        match.StageMood(SideId.Cyan, MoodStep.Normal);
        TestBatteries.SetCharge(match, builder, 190);
        TestMatches.RunTicks(match, 1);
        Assert.Equal((ChargePhase.Going, TestColonies.HqOf(match)), (TestBatteries.Of(match, builder).Phase, TestBatteries.Of(match, builder).Station));

        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Of(match, builder) is { IsCharging: false, PerMille: > 900 }, 60f));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 60f));
        Assert.True(TestMatches.RunUntil(match, () => UnitMover.FlatDistance(TestBatteries.Unit(match, builder).Position, new Vector3(10f, 0f, 10f)) < 1f, 30f));
    }

    [Fact]
    public void TheOneToldToGoOnFinishesItsJobAndStopsWhereItStands()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId robot = TestBatteries.Robot(match, 0f, 0f, perMille: 40);
        TestMatches.RunTicks(match, 1);
        TestOrders.Move(match, [robot], new Vector3(25f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.GoOn, [robot]).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Unit(match, robot).IsFlat, 30f));

        Vector3 lies = TestBatteries.Unit(match, robot).Position;
        Assert.Equal(OrderRejection.IsFlat, TestOrders.Move(match, [robot], Vector3.Zero).Rejection);
        TestMatches.RunTicks(match, 90);
        Assert.Equal(lies, TestBatteries.Unit(match, robot).Position);
        Assert.True(lies.X > 5f);
    }

    /// <summary>With batteries that last a minute the far end of the map is out of reach: it says so when it turns low, not when it lies there. The pads are too few for such batteries, which slows nobody here.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARobotThatCantGetToAStationSaysSoBeforeItIsFlat(bool goesByItself)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, changes: ["units.combat_robot.Battery.WorkSeconds=60", "units.combat_robot.Battery.IdleSeconds=60", "factions.clankers.Mood.Steps.1.WorkSpeed=1"]);
        EntityId robot = TestBatteries.Robot(match, 28f, 0f);
        TestOrders.Submit(match, MatchOrderKind.SetAutoCharge, SideId.Cyan, [robot]);
        if (goesByItself)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.SetAutoCharge, SideId.Cyan, [robot]) with { Value = 1 });
        }

        List<TickEvent> events = TestBatteries.Watch(match, 61f);
        BatteryLow low = Assert.Single(events.OfType<BatteryLow>());
        RobotFlat flat = Assert.Single(events.OfType<RobotFlat>());
        Assert.Equal(goesByItself ? ChargeTrouble.TooFar : ChargeTrouble.StaysOut, low.Trouble);
        Assert.True(flat.Tick - low.Tick > 8 * TickRate.TicksPerSecond, $"It said so {TickRate.SecondsOf((int)(flat.Tick - low.Tick))} s before.");
        Assert.All((TickEvent[])[low, flat], about => Assert.Equal((1, 0), (Seen(match, about, SideId.Cyan), Seen(match, about, SideId.Orange))));

        static int Seen(Match match, TickEvent about, SideId by) => Observer.FilterEvents([about], null, Observer.Observe(match, Viewer.Of(by))).Count;
    }

    /// <summary>Two charge at a time; the others wait beside the road, on which a Cart goes to and fro all the while.</summary>
    [Fact]
    public void RobotsWaitBesideTheRoadForAPadAndTheCartsGetBy()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId station = match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(4f, 0f, 11f));
        TestPower.AddGenerator(match, 4f, 4f);
        TestPower.Add(match, TestPower.Pylon, 8f, 6f);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        TestMatches.RunTicks(match, 1);
        EntityId[] robots = [.. Enumerable.Range(0, 8).Select(i => TestBatteries.Robot(match, 14f + (i % 4 * 1.2f), 17f + (i / 4 * 1.2f), perMille: 100))];

        (int most, int waited) = (0, 0);
        bool allCharged = TestMatches.RunUntil(match, Watch, 240f);
        Assert.True(allCharged, string.Join(", ", robots.Select(robot => TestBatteries.Of(match, robot)).Select(battery => (battery.Phase, battery.PerMille, battery.Trouble))));
        Assert.Equal(match.Definitions.GetBuilding(TestBatteries.Station).Charging!.Pads, most);
        Assert.True(waited < 5 * TickRate.TicksPerSecond, $"The Cart stood for {waited} ticks.");
        Assert.True(TestCarts.DeliveredBy(match) > 5, TestCarts.Describe(TestCarts.CartOf(match, cart)));

        bool Watch()
        {
            most = SimMath.Max(most, match.CountChargingAt(match.GetBuilding(station)).Charging);
            waited = SimMath.Max(waited, TestCarts.CartOf(match, cart).Waited);
            foreach (EntityId robot in robots)
            {
                UnitState unit = TestBatteries.Unit(match, robot);
                Assert.False(unit.Battery!.Phase == ChargePhase.Waiting && !unit.Mover.IsMoving && match.Roads!.At(unit.Position).Kind != RoadKind.None
                    && unit.Battery.Place is Vector3 place && UnitMover.FlatDistance(unit.Position, place) < 0.6f, $"{robot} waits on the road at {unit.Position}.");
            }

            return robots.All(robot => TestBatteries.Of(match, robot) is { IsCharging: false, PerMille: > 500 });
        }
    }

    /// <summary>Those on its pads, those who wait and those on their way all find another place to charge, though only one looks in each tick.</summary>
    [Fact]
    public void WhenAStationFallsItsRobotsChargeElsewhere()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId station = match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(20f, 0f, 0f));
        TestPower.AddGenerator(match, 12f, 8f);
        TestPower.Add(match, TestPower.Pylon, 16f, 5f);
        TestMatches.RunTicks(match, 1);
        EntityId[] robots = [.. Enumerable.Range(0, 6).Select(i => TestBatteries.Robot(match, 15f, -6f + (i * 2f), perMille: 150))];
        TestOrders.For(match, MatchOrderKind.GoCharge, robots, station);
        Assert.True(TestMatches.RunUntil(match, () => robots.Count(robot => TestBatteries.Of(match, robot).Phase == ChargePhase.Charging) == 2, 30f));

        TestPower.Destroy(match, station);
        TestMatches.RunTicks(match, 30);

        Assert.All(robots, robot => Assert.Equal((TestColonies.HqOf(match), false), (TestBatteries.Of(match, robot).Station, TestBatteries.Of(match, robot).IsOnPad)));
        Assert.True(TestMatches.RunUntil(match, () => robots.All(robot => TestBatteries.Of(match, robot) is { IsCharging: false, PerMille: > 500 }), 240f));
    }

    /// <summary>One where nobody waits is no help to a Robot that goes flat on the way there.</summary>
    [Fact]
    public void ARobotPrefersABusyStationToOneItCantGetTo()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, changes: ["units.combat_robot.Battery.WorkSeconds=60", "units.combat_robot.Battery.IdleSeconds=60"]);
        TestMatches.RunTicks(match, 1);
        EntityId station = match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(28f, 0f, 0f));
        TestPower.AddGenerator(match, 20f, 8f);
        TestPower.Add(match, TestPower.Pylon, 24f, 5f);
        EntityId[] waiting = [.. Enumerable.Range(0, 12).Select(i => TestBatteries.Robot(match, 24f + (i % 4), -5f - (i / 4), perMille: 100))];
        TestOrders.For(match, MatchOrderKind.GoCharge, waiting, station);
        TestMatches.RunTicks(match, 60);

        EntityId robot = TestBatteries.Robot(match, 20f, 0f, perMille: 190);
        TestMatches.RunTicks(match, 2);

        Assert.Equal(station, TestBatteries.Of(match, robot).Station);
    }

    [Fact]
    public void AStationWithoutPowerChargesNobodyAndSaysWhy()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId station = match.AddBuilding(SideId.Cyan, TestBatteries.Station, new Vector3(20f, 0f, 0f));
        EntityId robot = TestBatteries.Robot(match, 14f, 0f, perMille: 150);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(TestColonies.HqOf(match), TestBatteries.Of(match, robot).Station); // It would rather walk to one that works.
        Assert.Equal(ReasonKind.NoPower, match.WhyStopped(match.GetBuilding(station))!.Steps[0].Kind);

        TestOrders.For(match, MatchOrderKind.GoCharge, [robot], station);
        int before = TestBatteries.Of(match, robot).Charge;
        TestPower.AddGenerator(match, 20f, 8f, fires: 0);
        TestMatches.RunTicks(match, 60);
        Assert.True(TestBatteries.Of(match, robot).Charge < before);
        TestPower.AddGenerator(match, 12f, 8f);
        TestPower.Add(match, TestPower.Pylon, 16f, 5f);
        Assert.True(TestMatches.RunUntil(match, () => TestBatteries.Of(match, robot).PerMille > 900, 120f), TestBatteries.Of(match, robot).Trouble.ToString());
        Assert.Null(match.WhyStopped(match.GetBuilding(station)));
    }
}
