using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>Workers assigned to a Resource Station gather from Deposits in its range, carry the Goods back and unload them, Deposit after Deposit.</summary>
public sealed class WorkerGatherTests
{
    private static readonly Vector3 _stationAt = new(0f, 0f, 0f);

    [Theory]
    [InlineData(RawResourceType.Wood)]
    [InlineData(RawResourceType.Ore)]
    public void AWorkerGathersAndDeliversItsStationsGood(RawResourceType good)
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, good == RawResourceType.Wood ? TestMatches.Station : TestMatches.OreStation, _stationAt);
        match.AddDeposit(good, new Vector3(6f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 2f));
        int before = TestMatches.GoodsOf(match, SideId.Cyan)[good.ToGoodId()];

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.Equal(GatheringPhase.MovingToDeposit, match.GetRobot(worker).Gathering!.Phase);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.Gathering, 10f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.MovingToStation, 10f));
        Assert.Equal(10, match.GetRobot(worker).Gathering!.CargoAmount);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[good.ToGoodId()] == before + 10, 10f));

        GatheringState job = match.GetRobot(worker).Gathering!;
        Assert.Equal(0, job.CargoAmount);
        Assert.Equal(station, job.Station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.Gathering, 10f));
    }

    [Fact]
    public void ADepletedDepositSendsTheWorkerToTheNextOneThenIdleWhenNoneIsLeft()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        EntityId near = match.AddDeposit(RawResourceType.Wood, new Vector3(4f, 0f, 0f), 4);
        EntityId far = match.AddDeposit(RawResourceType.Wood, new Vector3(-7f, 0f, 0f), 3);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(3f, 0f, 3f));
        int before = TestMatches.GoodsOf(match, SideId.Cyan).Wood;

        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        Assert.Equal(near, match.GetRobot(worker).Gathering!.Deposit);

        // The near Deposit runs out with 4 in the cargo: it goes home, then on to the far Deposit.
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Wood == before + 4, 20f));
        Assert.True(match.GetDeposit(near).IsDepleted);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Deposit == far, 5f));

        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Wood == before + 7, 30f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.Idle, 5f));
        Assert.True(match.GetRobot(worker).Gathering!.Deposit.IsNone);
    }

    [Fact]
    public void DeliverCargoUnloadsOnceThenTheWorkerStands()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(RawResourceType.Wood, new Vector3(6f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(5f, 0f, 2f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.CargoAmount >= 3, 10f));
        TestOrders.Move(match, [worker], new Vector3(-8f, 0f, -8f));
        int cargo = match.GetRobot(worker).Gathering!.CargoAmount;
        Assert.True(cargo > 0);
        int before = TestMatches.GoodsOf(match, SideId.Cyan).Wood;

        Assert.True(TestOrders.For(match, MatchOrderKind.DeliverCargo, [worker], station).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Wood == before + cargo, 15f));
        GatheringState job = match.GetRobot(worker).Gathering!;
        Assert.Equal(GatheringPhase.Idle, job.Phase);
        Assert.True(job.Station.IsNone);
    }

    [Fact]
    public void StationOrdersAreRefusedWithTheirReasons()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        EntityId enemyStation = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(8f, 0f, 8f));
        EntityId turret = match.AddBuilding(SideId.Cyan, TestMatches.Turret, new Vector3(-8f, 0f, 8f));
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, -8f), underConstruction: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(3f, 0f, 3f));
        EntityId combat = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-3f, 0f, 3f));

        Assert.Equal(OrderRejection.CannotGather, TestOrders.For(match, MatchOrderKind.AssignWorker, [combat], station).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], enemyStation).Rejection);
        Assert.Equal(OrderRejection.NotAStation, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], turret).Rejection);
        Assert.Equal(OrderRejection.StationUnderConstruction, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], site).Rejection);
        Assert.Equal(OrderRejection.NoReachableDeposit, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Rejection);
        Assert.Equal(OrderRejection.NoCargo, TestOrders.For(match, MatchOrderKind.DeliverCargo, [worker], station).Rejection);
    }

    [Fact]
    public void AWorkerStopsWithItsCargoOnItsNextTickWhenItsStationIsDestroyed()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(RawResourceType.Wood, new Vector3(6f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(5f, 0f, 2f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.CargoAmount >= 2, 10f));

        // The Station falls in its owner's enemy's slot of the tick; the Worker sees it gone on its next one.
        TestDamage.Destroy(match, station);
        TestMatches.RunTicks(match, 1);

        GatheringState job = match.GetRobot(worker).Gathering!;
        Assert.Equal(GatheringPhase.Idle, job.Phase);
        Assert.True(job.CargoAmount >= 2);
        Assert.False(match.GetRobot(worker).Mover.IsMoving);
    }

    [Fact]
    public void WorkersBuildAConstructionSiteToTheEndAndStandTheTickItFinishes()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(6f, 0f, 6f), underConstruction: true);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-6f, 0f, -6f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site).Succeeded);
        Assert.Equal(BuilderPhase.MovingToConstructionSite, match.GetRobot(worker).Builder!.Phase);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Builder!.Phase == BuilderPhase.Building, 10f));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 12f));
        Assert.Equal(BuilderPhase.Idle, match.GetRobot(worker).Builder!.Phase);
        Assert.True(match.GetRobot(worker).Builder!.ConstructionSite.IsNone);
    }

    [Fact]
    public void AWorkerFightsAnEnemyRobotInMelee()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 0f));
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        EntityId ally = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 6f));

        Assert.Equal(OrderRejection.FriendlyTarget, TestOrders.For(match, MatchOrderKind.Attack, [worker], ally).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [worker], enemy).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(enemy).Hp < match.GetRobot(enemy).MaxHp, 10f));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetRobot(enemy, out _), 30f));
        Assert.Equal(CombatOrder.Idle, match.GetRobot(worker).Weapon!.Order);
    }

    [Fact]
    public void AMoveKeepsTheCargoAndReassigningUnloadsItBeforeGatheringAgain()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(RawResourceType.Wood, new Vector3(6f, 0f, 0f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(5f, 0f, 2f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.CargoAmount >= 3, 10f));

        TestOrders.Move(match, [worker], new Vector3(-8f, 0f, -8f));
        GatheringState job = match.GetRobot(worker).Gathering!;
        int cargo = job.CargoAmount;
        Assert.Equal(GatheringPhase.Idle, job.Phase);
        Assert.True(job.Station.IsNone);
        Assert.Equal(RawResourceType.Wood, job.CargoType);
        Assert.True(cargo is > 0 and < 10);

        int before = TestMatches.GoodsOf(match, SideId.Cyan).Wood;
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.Equal(GatheringPhase.MovingToStation, match.GetRobot(worker).Gathering!.Phase);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Wood == before + cargo, 15f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Phase == GatheringPhase.Gathering, 15f));
    }

    [Fact]
    public void SwitchingToAnotherGoodUnloadsAtTheNearestStationOfTheCarriedGoodFirst()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId woodStation = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        EntityId nearWoodStation = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(6f, 0f, 6f));
        EntityId oreStation = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-8f, 0f, 8f));
        match.AddDeposit(RawResourceType.Ore, new Vector3(-10f, 0f, 12f), 100);
        EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(6f, 0f, 2.5f));
        match.SetWorkerCargo(worker, RawResourceType.Wood, 4);
        int before = TestMatches.GoodsOf(match, SideId.Cyan).Wood;

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], oreStation).Succeeded);
        Assert.Equal(nearWoodStation, match.GetRobot(worker).Gathering!.Station);

        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Wood == before + 4, 10f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetRobot(worker).Gathering!.Station == oreStation, 5f));
        Assert.NotEqual(woodStation, match.GetRobot(worker).Gathering!.Station);
    }
}
