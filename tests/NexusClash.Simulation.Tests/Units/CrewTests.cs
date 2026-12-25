using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>Crews: Units go into a building to work in it, set its speed, and come out when released or evacuated.</summary>
public sealed class CrewTests
{
    [Theory]
    [InlineData(1, 12f)]
    [InlineData(2, 6f)]
    [InlineData(3, 4f)]
    public void EachVillagerAddsHalfTheSpeed(int crew, float cycleSeconds)
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, crew);
        AwaitMetalMade(match);

        int before = Held(match, ShippedGoods.Metal);
        TestMatches.RunTicks(match, Ticks(cycleSeconds) - 3);
        Assert.Equal(before, Held(match, ShippedGoods.Metal));
        TestMatches.RunTicks(match, 6);
        Assert.Equal(before + 3, Held(match, ShippedGoods.Metal));
    }

    [Fact]
    public void WithNobodyInsideItStandsStillAndTakesNoGoods()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);

        TestMatches.RunTicks(match, Ticks(10f));

        Assert.Equal(ProductionBlock.NoCrew, match.GetBuilding(bloomery).AutomaticFactory!.Block);
        Assert.Equal(100, Held(match, ShippedGoods.Ore));
        Assert.Equal(100, Held(match, ShippedGoods.Metal));
    }

    /// <summary>The buildings everyone shares list each Faction's Workers; the Clankers have nobody on the list.</summary>
    [Fact]
    public void ASideWhoseFactionHasNobodyForTheCrewNeedsNone()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId theirs = match.AddBuilding(SideId.Orange, TestCrews.Bloomery, new Vector3(0f, 0f, 12f));
        match.Goods.Deposit(SideId.Orange, Simulation.Goods.GoodsContext.SideWide, ShippedGoods.Of(ore: 2));

        TestMatches.RunTicks(match, Ticks(TestCrews.CycleSeconds) + 3);

        Assert.Equal(3, TestMatches.GoodsOf(match, SideId.Orange).Metal);
        Assert.Equal(ProductionBlock.NoCrew, match.GetBuilding(bloomery).AutomaticFactory!.Block);
        Assert.Null(Simulation.Views.InteriorView.Of(match, match.GetBuilding(theirs)));
    }

    [Fact]
    public void ACyclePausesWithoutACrewAndGoesOnFromThereAtTheNewSpeed()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);
        TestMatches.RunUntil(match, () => match.GetBuilding(bloomery).AutomaticFactory!.Progress >= 0.5f, 10f);

        TestCrews.Release(match, bloomery);
        float reached = match.GetBuilding(bloomery).AutomaticFactory!.Progress;
        int ore = Held(match, ShippedGoods.Ore);
        TestMatches.RunTicks(match, Ticks(5f));

        AutomaticFactoryStateIs(match, bloomery, reached, ProductionBlock.NoCrew);
        Assert.Equal(ore, Held(match, ShippedGoods.Ore));
        Assert.Equal(100, Held(match, ShippedGoods.Metal));

        TestCrews.Crew(match, bloomery, units[0]);
        TestRetraining.AwaitInside(match, units[0]);
        // Half the work is left, at half speed: 6 s.
        TestMatches.RunTicks(match, Ticks(6f) - 5);
        Assert.Equal(100, Held(match, ShippedGoods.Metal));
        Assert.Equal(ProductionBlock.None, match.GetBuilding(bloomery).AutomaticFactory!.Block);
        TestMatches.RunTicks(match, 10);
        Assert.Equal(103, Held(match, ShippedGoods.Metal));
    }

    [Fact]
    public void AnEmptyTowerKeepsItsFireRateAndACrewDoublesIt()
    {
        Assert.Equal(TestCrews.ShotInterval, SecondsBetweenShots(crewed: false), 0.05f);
        Assert.Equal(TestCrews.ShotInterval / 2f, SecondsBetweenShots(crewed: true), 0.05f);
    }

    [Fact]
    public void ASlingerRearmsAtAnEmptyShrineAndGoesInWithItsMagazine()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Shrine, out EntityId shrine);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestCrews.Watchtower, new Vector3(0f, 0f, 8f));
        EntityId slinger = TestCrews.Spawn(match, TestRetraining.Slinger, 1)[0];

        TestOrders.For(match, MatchOrderKind.Rearm, [slinger], shrine);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(slinger).Weapon!.IsMagazineFull, 5f));
        int ammo = Held(match, ShippedGoods.Ammo);
        TestCrews.Crew(match, tower, slinger);
        TestRetraining.AwaitInside(match, slinger);

        Assert.Equal(76, ammo);
        Assert.Equal(76, Held(match, ShippedGoods.Ammo));
        Assert.True(TestRetraining.Inside(match, slinger)!.Weapon!.IsMagazineFull);
    }

    [Fact]
    public void TheNearestGoInWhenMoreAreSentThanFitAndTheRestCarryOn()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.Spawn(match, TestRetraining.Villager, 5, firstX: 5f);
        TestOrders.Move(match, [units[3], units[4]], new Vector3(20f, 0f, 10f));

        OrderOutcome outcome = TestCrews.Crew(match, bloomery, [.. units.Reverse()]);

        Assert.Equal((3, 2, OrderRejection.CrewFull), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.All(units[3..], id => Assert.True(match.GetUnit(id).Mover.IsMoving));
        Assert.All(units[..3], id => TestRetraining.AwaitInside(match, id));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(units[4]), 20f));
        Assert.True(match.GetUnit(units[4]).Position.X > 15f);
    }

    [Fact]
    public void ThoseOnTheirWayTakeAPlaceAlready()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.Spawn(match, TestRetraining.Villager, 4, firstX: 8f);
        TestCrews.Crew(match, bloomery, units[1..]);

        Assert.Equal(OrderRejection.CrewFull, TestCrews.Crew(match, bloomery, units[0]).Rejection);
        Assert.Equal(3, TestCrews.Crew(match, bloomery, units[1..]).Accepted);
    }

    [Fact]
    public void SendingSomeAgainWithANearerUnitGivesAwayNoPlace()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.Spawn(match, TestRetraining.Villager, 4, firstX: 8f);
        TestCrews.Crew(match, bloomery, units[1..]);

        OrderOutcome outcome = TestCrews.Crew(match, bloomery, units[0], units[1]);

        Assert.Equal((1, 1, OrderRejection.CrewFull), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.True(match.GetUnit(units[0]).Crewing.IsNone);
        Assert.All(units[1..], id => TestRetraining.AwaitInside(match, id));
    }

    [Fact]
    public void WhoeverArrivesAtAFullBuildingStaysBesideItIdle()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Watchtower, out EntityId tower);
        EntityId late = match.SpawnUnit(SideId.Cyan, TestRetraining.Slinger, new Vector3(16f, 0f, 0f));
        TestOrders.Queue(match, MatchOrderKind.Move, [late], point: new Vector3(14f, 0f, 0f));
        TestOrders.Queue(match, MatchOrderKind.Crew, [late], tower);
        TestCrews.CrewWith(match, tower, TestRetraining.Slinger, 1);

        AssertStopsBeside(match, late);
        TestCrews.Release(match, tower);
        TestMatches.RunTicks(match, Ticks(2f));
        Assert.Empty(match.UnitsInside);
    }

    [Fact]
    public void WhoeverArrivesAtAClosedBuildingStaysBesideItIdle()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(14f, 0f, 0f));
        TestCrews.Crew(match, bloomery, unit);

        TestDamage.Deal(match, bloomery, 301);

        AssertStopsBeside(match, unit);
        Assert.Equal(OrderRejection.CrewClosed, TestCrews.Crew(match, bloomery, unit).Rejection);
    }

    [Fact]
    public void CargoGoesIntoTheStockpileOnTheWayIn()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(12f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(12f, 0f, 6f), 40);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(12f, 0f, 4f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [unit], station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Gathering!.CargoAmount == 4, 10f));

        TestCrews.Crew(match, bloomery, unit);
        Assert.Equal(100, Held(match, ShippedGoods.Wood));
        TestRetraining.AwaitInside(match, unit);

        Assert.Equal(104, Held(match, ShippedGoods.Wood));
        Assert.False(TestRetraining.Inside(match, unit)!.Gathering!.HasCargo);
    }

    [Fact]
    public void NobodyRecoversHpInside()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        match.AddBuilding(SideId.Cyan, TestRetraining.Elder, new Vector3(-6f, 0f, 0f));
        EntityId unit = TestCrews.Spawn(match, TestRetraining.Villager, 1)[0];
        TestDamage.Deal(match, unit, 40);
        TestCrews.Crew(match, bloomery, unit);
        TestRetraining.AwaitInside(match, unit);
        int hp = TestRetraining.Inside(match, unit)!.Hp;

        TestMatches.RunTicks(match, Ticks(20f));

        Assert.Equal(hp, TestRetraining.Inside(match, unit)!.Hp);
    }

    [Fact]
    public void OneUnitOrEveryoneIsReleasedAtOnceAndIdle()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 3);

        Assert.Equal(1, TestCrews.Release(match, bloomery, units[1]).Accepted);
        Assert.True(TestCrews.IsIdleOutside(match, units[1]));
        Assert.Equal([units[0], units[2]], match.UnitsInside.Select(unit => unit.Id));

        Assert.Equal(2, TestCrews.Release(match, bloomery).Accepted);
        Assert.Empty(match.UnitsInside);
        Assert.All(units, id => Assert.InRange(Vector3.Distance(match.GetUnit(id).Position, Vector3.Zero), 2f, 7f));
        Assert.Equal(3, match.UnitCountOf(SideId.Cyan));
        Assert.Equal(1, TestCrews.Crew(match, bloomery, units[1]).Accepted);
    }

    [Fact]
    public void OnlySomeoneInsideCanBeReleased()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId yard = match.AddBuilding(SideId.Cyan, TestRetraining.Yard, new Vector3(10f, 0f, 10f));
        EntityId outside = TestCrews.Spawn(match, TestRetraining.Villager, 1)[0];

        Assert.Equal(OrderRejection.NotInCrew, TestCrews.Release(match, bloomery).Rejection);
        Assert.Equal(OrderRejection.NotInCrew, TestCrews.Release(match, bloomery, outside).Rejection);
        Assert.Equal(OrderRejection.TakesNoCrew, TestCrews.Release(match, yard).Rejection);
    }

    [Fact]
    public void AnEvacuatedCrewStaysOutAfterTheBuildingRecovers()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);

        TestDamage.Deal(match, bloomery, 301);
        Assert.Empty(match.UnitsInside);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(bloomery).IsClosedToUnits, 60f));
        TestMatches.RunTicks(match, Ticks(2f));

        Assert.Empty(match.UnitsInside);
        Assert.All(units, id => Assert.True(match.IsUnitIdle(id)));
    }

    [Theory]
    [InlineData(MatchOrderKind.Deconstruct)]
    [InlineData(MatchOrderKind.Demolish)]
    public void RemovingTheBuildingLetsTheCrewOutFirst(MatchOrderKind removal)
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId[] units = TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);

        Assert.True(TestOrders.OnBuilding(match, removal, bloomery).Succeeded);

        Assert.Empty(match.UnitsInside);
        Assert.All(units, id => Assert.True(match.GetUnit(id).IsAlive));
    }

    [Fact]
    public void AQueuedCrewOrderComesAfterTheMoveAndIsTheLast()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId unit = TestCrews.Spawn(match, TestRetraining.Villager, 1, firstX: 4f)[0];
        TestOrders.Move(match, [unit], new Vector3(10f, 0f, 0f));

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Crew, [unit], bloomery).Succeeded);
        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, [unit], point: new Vector3(0f, 0f, 9f)).Rejection);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Position.X > 9f, 5f));
        TestRetraining.AwaitInside(match, unit);
    }

    [Fact]
    public void OnlyAsManyIdleUnitsAsFitTakeAQueuedCrewOrder()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 2);
        EntityId[] units = TestCrews.Spawn(match, TestRetraining.Villager, 3, firstX: 6f);

        OrderOutcome outcome = TestOrders.Queue(match, MatchOrderKind.Crew, [.. units.Reverse()], bloomery);

        Assert.Equal((1, 2, OrderRejection.CrewFull), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        TestRetraining.AwaitInside(match, units[0]);
    }

    [Fact]
    public void AUnitCanQueueToCrewWithTheJobItRetrainsForFirst()
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Watchtower, out EntityId tower);
        EntityId yard = match.AddBuilding(SideId.Cyan, TestRetraining.Yard, new Vector3(10f, 0f, 0f));
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(6f, 0f, 0f));
        Assert.Equal(OrderRejection.CannotCrew, TestCrews.Crew(match, tower, unit).Rejection);
        TestRetraining.Retrain(match, yard, TestRetraining.Slinger, unit);

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Crew, [unit], tower).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => TestRetraining.Inside(match, unit)?.Inside == tower, 30f));
        Assert.Equal(TestRetraining.Slinger, TestRetraining.Inside(match, unit)!.Definition);
    }

    [Theory]
    [InlineData(MatchOrder.QueuedFlag)]
    [InlineData(0)]
    public void OrdersThatCannotApplyAreRefusedWithTheirOwnReason(int queued)
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Bloomery, out EntityId bloomery);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(12f, 0f, 0f));
        EntityId site = match.AddBuilding(SideId.Cyan, TestCrews.Shrine, new Vector3(-12f, 0f, 0f), underConstruction: true);
        EntityId pikeman = TestCrews.Spawn(match, TestRetraining.Pikeman, 1)[0];
        EntityId villager = TestCrews.Spawn(match, TestRetraining.Villager, 1, firstX: 6f)[0];

        Assert.Equal(OrderRejection.CannotCrew, Refusal(bloomery, pikeman));
        Assert.Equal(OrderRejection.TakesNoCrew, Refusal(station, villager));
        Assert.Equal(OrderRejection.NotOperational, Refusal(site, villager));
        Assert.True(match.IsUnitIdle(villager));

        OrderRejection Refusal(EntityId target, EntityId unit) =>
            TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [unit], target) with { Value = queued }).Rejection;
    }

    [Fact]
    public void BuildersDoNotCrewWhatTheyFinish()
    {
        Match match = TestCrews.OnFlatGround(TestMatches.Station, out _);
        EntityId site = match.AddBuilding(SideId.Cyan, TestCrews.Bloomery, new Vector3(10f, 0f, 0f), underConstruction: true);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(6f, 0f, 0f));

        TestOrders.For(match, MatchOrderKind.Build, [unit], site);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(site).IsOperational, 20f));
        TestMatches.RunTicks(match, Ticks(2f));

        Assert.Empty(match.UnitsInside);
        Assert.True(match.IsUnitIdle(unit));
    }

    private static float SecondsBetweenShots(bool crewed)
    {
        Match match = TestCrews.OnFlatGround(TestCrews.Watchtower, out EntityId tower);
        if (crewed)
        {
            TestCrews.CrewWith(match, tower, TestRetraining.Slinger, 1);
        }

        match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(-6f, 0f, 0f));
        int stock = Held(match, ShippedGoods.Ammo);
        long first = 0;
        for (int shots = 0; shots < 5;)
        {
            foreach (EntityDamaged shot in ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().Where(shot => shot.Source == tower))
            {
                Assert.Equal(10, shot.Amount);
                shots++;
                first = shots == 1 ? shot.Tick : first;
            }

            Assert.True(match.Tick < Ticks(30f), "The tower fired fewer than five shots.");
        }

        Assert.Equal(stock - 5, Held(match, ShippedGoods.Ammo));
        return (match.Tick - 1 - first) / 4f / TickRate.TicksPerSecond;
    }

    private static void AssertStopsBeside(Match match, EntityId unit)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Position.X < 5f && match.IsUnitIdle(unit), 15f), "The Unit did not stop beside the building.");
        Assert.InRange(match.GetUnit(unit).Position.X, 1f, 4f);
        TestMatches.RunTicks(match, Ticks(1f));
        Assert.Null(TestRetraining.Inside(match, unit));
    }

    private static void AwaitMetalMade(Match match)
    {
        int before = Held(match, ShippedGoods.Metal);
        Assert.True(TestMatches.RunUntil(match, () => Held(match, ShippedGoods.Metal) > before, 20f), "The Bloomery made nothing.");
    }

    private static void AutomaticFactoryStateIs(Match match, EntityId building, float progress, ProductionBlock block)
    {
        AutomaticFactoryState cycle = match.GetBuilding(building).AutomaticFactory!;
        Assert.True(cycle.IsProducing);
        Assert.Equal(progress, cycle.Progress);
        Assert.Equal(block, cycle.Block);
    }

    private static int Held(Match match, DefinitionId good) => TestMatches.GoodsOf(match, SideId.Cyan)[good];

    private static int Ticks(float seconds) => (int)System.MathF.Round(seconds * TickRate.TicksPerSecond);
}
