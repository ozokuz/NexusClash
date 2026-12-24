using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>Retraining: a Unit goes into a building that offers the change, trains there and comes out with the other job.</summary>
public sealed class RetrainTests
{
    private static readonly Vector3 _nearby = new(4f, 0f, 0f);

    [Fact]
    public void AWorkerGoesInAndComesOutAsTheFighterItWasOrderedToBecome()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);

        OrderOutcome outcome = TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestRetraining.AwaitInside(match, unit);

        Assert.Equal(1, outcome.Accepted);
        Assert.False(match.TryGetUnit(unit, out _));
        Assert.DoesNotContain(match.Units, other => other.Id == unit);
        TestMatches.RunTicks(match, Ticks(TestRetraining.PikemanSeconds) - 1);
        Assert.NotNull(TestRetraining.Inside(match, unit));
        TestMatches.RunTicks(match, 2);
        UnitState fighter = match.GetUnit(unit);
        Assert.Equal(TestRetraining.Pikeman, fighter.Definition);
        Assert.Null(fighter.Gathering);
        Assert.Null(fighter.Builder);
        Assert.True(fighter.PicksTargets);
        Assert.Empty(match.UnitsInside);
        Assert.True(match.IsUnitIdle(unit));
    }

    [Fact]
    public void AFighterKeepsItsShareOfHpRoundedDown()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestDamage.Deal(match, unit, 27);

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestRetraining.AwaitJob(match, unit, TestRetraining.Pikeman);

        // 53 of 80 is 66.25 %, which of 110 is 72.875.
        Assert.Equal(72, match.GetUnit(unit).Hp);
        Assert.Equal(110, match.GetUnit(unit).MaxHp);
    }

    [Fact]
    public void ItsGoodsAreTakenWhenTrainingStartsNotWhenItIsOrdered()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(8f, 0f, 0f));

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        int ordered = Wood(match);
        TestRetraining.AwaitInside(match, unit);

        Assert.Equal(100, ordered);
        Assert.Equal(89, Wood(match));
        Assert.Equal(94, Held(match, ShippedGoods.Metal));
    }

    [Fact]
    public void CargoGoesIntoTheStockpileWhenTrainingStarts()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(12f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(12f, 0f, 6f), 40);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(12f, 0f, 4f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [unit], station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Gathering!.CargoAmount == 4, 10f));

        TestRetraining.Retrain(match, yard, TestRetraining.Slinger, unit);
        Assert.Equal(100, Wood(match));
        TestRetraining.AwaitInside(match, unit);

        Assert.Equal(104, Wood(match));
    }

    [Fact]
    public void GoingBackHandsInTheAmmoLeftAndRefundsHalfWhenItIsDone()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Slinger, _nearby);
        match.SetAmmo(unit, 9);

        TestRetraining.Retrain(match, yard, TestRetraining.Villager, unit);
        TestRetraining.AwaitInside(match, unit);
        Assert.Equal(109, Held(match, ShippedGoods.Ammo));
        Assert.Equal(100, Held(match, ShippedGoods.Metal));
        TestRetraining.AwaitJob(match, unit, TestRetraining.Villager);

        // Half of 3 Metal and 5 Crystal, each rounded down.
        Assert.Equal(101, Held(match, ShippedGoods.Metal));
        Assert.Equal(102, Held(match, ShippedGoods.Crystal));
        Assert.NotNull(match.GetUnit(unit).Gathering);
        Assert.NotNull(match.GetUnit(unit).Builder);
    }

    [Fact]
    public void ANewFighterChargesAsItsNewJobAndIgnoresEnemiesOnItsWayBack()
    {
        MatchDefinitions definitions = TestMelee.Definitions(TestRetraining.With(TestMatches.Definitions()));
        definitions = definitions.With(buildings:
        [
            .. definitions.Buildings.Select(building => building.Id != TestRetraining.Yard ? building : building with
            {
                Retrains =
                [
                    new RetrainRecord { From = TestRetraining.Villager, To = TestMelee.Swordsman, Seconds = 1f },
                    new RetrainRecord { From = TestMelee.Swordsman, To = TestRetraining.Villager, Seconds = 1f },
                ],
            }),
        ]);
        Match match = TestRetraining.OnFlatGround(out EntityId yard, definitions: definitions);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestRetraining.Retrain(match, yard, TestMelee.Swordsman, unit);
        TestRetraining.AwaitJob(match, unit, TestMelee.Swordsman);
        var outward = Vector3.Normalize(match.GetUnit(unit).Position);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMelee.Shieldbearer, outward * 16f);
        EntityId second = match.SpawnUnit(SideId.Cyan, TestMelee.Swordsman, outward * 11f);

        Assert.True(TestMatches.RunUntil(match, () => ChargedBy(second) == enemy, 2f));
        TestRetraining.Retrain(match, yard, TestRetraining.Villager, second);
        Assert.Equal(EntityId.None, ChargedBy(second));
        TestRetraining.AwaitJob(match, second, TestRetraining.Villager);
        Assert.True(TestMatches.RunUntil(match, () => ChargedBy(unit) == enemy, 5f));

        EntityId ChargedBy(EntityId id) => match.GetUnit(id).Weapon!.Charge!.Target;
    }

    [Fact]
    public void ANewFighterStartsWithAnEmptyMagazine()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);

        TestRetraining.Retrain(match, yard, TestRetraining.Slinger, unit);
        TestRetraining.AwaitJob(match, unit, TestRetraining.Slinger);

        Assert.Equal(0, match.GetUnit(unit).Weapon!.Ammo);
        Assert.Equal(24, match.GetUnit(unit).Weapon!.MagazineCapacity);
    }

    [Fact]
    public void AUnitWaitsUntilItsSideCanPay()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 50), new GoodAmount(ShippedGoods.Metal, 5)]);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestMatches.RunTicks(match, Ticks(5f));

        Assert.Equal(RetrainPhase.Waiting, match.GetUnit(unit).Retraining!.Phase);
        Assert.False(match.IsUnitIdle(unit));
        Assert.Equal(50, Wood(match));
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Metal, 1);
        TestRetraining.AwaitInside(match, unit, 0.1f);
        Assert.Equal(39, Wood(match));
    }

    [Fact]
    public void AFullBuildingKeepsTheRestWaitingUntilAPlaceIsFree()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId[] units = [.. Enumerable.Range(0, 5).Select(i => match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(5f, 0f, -3f + (i * 1.5f))))];

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, units);
        int most = 0;
        bool done = TestMatches.RunUntil(match, () =>
        {
            most = Math.Max(most, match.UnitsInside.Count);
            return match.Units.Count(unit => unit.Definition == TestRetraining.Pikeman) == units.Length;
        }, 40f);

        Assert.True(done);
        Assert.Equal(TestRetraining.Places, most);
        Assert.Equal(45, Wood(match));
    }

    [Fact]
    public void ACrowdLargerThanTheRoomAroundTheBuildingAllGetsTrained()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new GoodAmount(ShippedGoods.Wood, 200), new GoodAmount(ShippedGoods.Metal, 200)]);
        EntityId[] units = [.. Enumerable.Range(0, 12).Select(i => match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(9f + (i % 3), 0f, -3f + (i / 3 * 1.5f))))];

        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, units);

        Assert.True(TestMatches.RunUntil(match, () => match.Units.Count(unit => unit.Definition == TestRetraining.Pikeman) == units.Length, 60f));
    }

    [Fact]
    public void ANewOrderReleasesAWaitingUnitAndNothingWasTaken()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Wood, 50)]);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestMatches.RunTicks(match, Ticks(3f));

        TestOrders.Move(match, [unit], new Vector3(10f, 0f, 0f));
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Metal, 50);
        TestMatches.RunTicks(match, Ticks(4f));

        Assert.Null(match.GetUnit(unit).Retraining);
        Assert.InRange(match.GetUnit(unit).Position.X, 9f, 11f);
        Assert.Equal(TestRetraining.Villager, match.GetUnit(unit).Definition);
        Assert.Equal(50, Wood(match));
        Assert.Empty(match.UnitsInside);
    }

    [Fact]
    public void ATrainingUnitTakesNoOrder()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestRetraining.AwaitInside(match, unit);

        OrderOutcome move = TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [unit], new Vector3(9f, 0f, 0f), -1f, 0.5f));

        Assert.Equal(OrderRejection.NoUnits, move.Rejection);
        TestRetraining.AwaitJob(match, unit, TestRetraining.Pikeman);
    }

    [Fact]
    public void AFighterBecomesAnotherFighterThroughTheWorker()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Pikeman, _nearby);

        OrderOutcome direct = TestRetraining.Retrain(match, yard, TestRetraining.Slinger, unit);
        TestRetraining.Retrain(match, yard, TestRetraining.Villager, unit);
        OrderOutcome queued = TestMatches.Order(match, SideId.Cyan, Queued(MatchOrder.Retrain(SideId.Cyan, [unit], yard, TestRetraining.Slinger)));

        Assert.Equal(OrderRejection.CannotRetrain, direct.Rejection);
        Assert.Equal(1, queued.Accepted);
        TestRetraining.AwaitJob(match, unit, TestRetraining.Slinger, 30f);
    }

    [Fact]
    public void QueuedOrdersAreCheckedAgainstTheJobTheUnitWillHave()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(12f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(12f, 0f, 6f), 40);
        EntityId fighter = match.SpawnUnit(SideId.Cyan, TestRetraining.Pikeman, _nearby);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, -_nearby);
        TestRetraining.Retrain(match, yard, TestRetraining.Villager, fighter);
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, worker);

        OrderOutcome gather = TestOrders.Queue(match, MatchOrderKind.AssignWorker, [fighter], station);
        OrderOutcome refused = TestOrders.Queue(match, MatchOrderKind.AssignWorker, [worker], station);

        Assert.Equal(1, gather.Accepted);
        Assert.Equal(OrderRejection.CannotGather, refused.Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.TryGetUnit(fighter, out UnitState unit) && unit.Gathering is { CargoAmount: > 0 }, 20f));
    }

    [Fact]
    public void AQueuedRearmIsCheckedAgainstTheWeaponTheUnitWillHave()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId munitions = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(14f, 0f, 0f));
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, new Vector3(8f, 0f, 0f));
        TestRetraining.Retrain(match, yard, TestRetraining.Slinger, unit);

        OrderOutcome elsewhere = TestOrders.Queue(match, MatchOrderKind.Rearm, [unit], yard);
        OrderOutcome rearm = TestOrders.Queue(match, MatchOrderKind.Rearm, [unit], munitions);

        Assert.Equal(OrderRejection.NotAMunitionsFactory, elsewhere.Rejection);
        Assert.Equal(1, rearm.Accepted);
        TestRetraining.AwaitJob(match, unit, TestRetraining.Slinger);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(unit).Weapon!.Ammo > 0, 10f));
    }

    [Theory]
    [InlineData("test_villager", OrderRejection.CannotRetrain)]
    [InlineData("test_archer_nobody_has", OrderRejection.InvalidUnitType)]
    [InlineData("worker", OrderRejection.JobNotTrainedHere)]
    public void AChangeTheBuildingOrTheUnitDoesNotHaveIsRefused(string to, OrderRejection expected)
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);

        OrderOutcome outcome = TestRetraining.Retrain(match, yard, new DefinitionId(to), unit);

        Assert.Equal(expected, outcome.Rejection);
        Assert.Equal(0, outcome.Accepted);
        Assert.True(match.IsUnitIdle(unit));
    }

    [Fact]
    public void ABuildingThatIsNotOwnFinishedOrTrainingIsRefused()
    {
        Match match = TestRetraining.OnFlatGround(out _);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        EntityId site = match.AddBuilding(SideId.Cyan, TestRetraining.Yard, new Vector3(12f, 0f, 0f), underConstruction: true);
        EntityId enemy = match.AddBuilding(SideId.Orange, TestRetraining.Yard, new Vector3(-12f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(0f, 0f, 12f));

        Assert.Equal(OrderRejection.NotOperational, TestRetraining.Retrain(match, site, TestRetraining.Pikeman, unit).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestRetraining.Retrain(match, enemy, TestRetraining.Pikeman, unit).Rejection);
        Assert.Equal(OrderRejection.JobNotTrainedHere, TestRetraining.Retrain(match, station, TestRetraining.Pikeman, unit).Rejection);
    }

    [Fact]
    public void AUnitInsideCountsTowardsTheUnitCap()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        TestRetraining.AwaitInside(match, unit);

        Assert.Equal(1, match.UnitCountOf(SideId.Cyan));
    }

    [Fact]
    public void AnAttackerLosesATargetThatGoesInside()
    {
        Match match = TestRetraining.OnFlatGround(out EntityId yard);
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestRetraining.Villager, _nearby);
        TestRetraining.Retrain(match, yard, TestRetraining.Pikeman, unit);
        EntityId attacker = match.SpawnUnit(SideId.Orange, TestDamage.Striker, new Vector3(12f, 0f, 0f));
        match.SetAmmo(attacker, 1000);
        TestOrders.For(match, MatchOrderKind.Attack, [attacker], unit);

        TestRetraining.AwaitInside(match, unit);
        int hp = TestRetraining.Inside(match, unit)!.Hp;
        TestMatches.RunTicks(match, 10);

        Assert.Equal(hp, TestRetraining.Inside(match, unit)!.Hp);
        Assert.True(match.GetUnit(attacker).Weapon!.Target.Id.IsNone);
    }

    private static MatchOrder Queued(MatchOrder order) => order with { Value = MatchOrder.QueuedFlag };

    private static int Wood(Match match) => Held(match, ShippedGoods.Wood);

    private static int Held(Match match, DefinitionId good) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good);

    private static int Ticks(float seconds) => (int)(seconds * TickRate.TicksPerSecond);
}
