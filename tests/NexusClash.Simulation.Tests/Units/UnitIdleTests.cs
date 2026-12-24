using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>
/// Idle: no Order, an empty Order queue, and not fighting, gathering, building, rearming or
/// recovering health at an HQ. A full-health Unit standing at the HQ is Idle.
/// </summary>
public sealed class UnitIdleTests
{
    private static readonly Vector3 _hq = new(-10f, 0f, -10f);

    [Fact]
    public void ADamagedUnitHealingAtTheHqIsNotIdleUntilItIsBackToFullHealth()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _hq);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _hq + new Vector3(4f, 0f, 0f));
        Assert.True(match.IsUnitIdle(worker));

        TestDamage.Deal(match, worker, 10);
        Assert.False(match.IsUnitIdle(worker));

        // The 5 s recovery delay plus 10 HP at 5 HP/s, with margin.
        TestMatches.RunTicks(match, 9 * TickRate.TicksPerSecond);
        UnitView view = UnitOf(match, worker);
        Assert.Equal(view.MaxHp, view.Hp);
        Assert.True(match.IsUnitIdle(worker));
    }

    [Fact]
    public void ADamagedUnitAwayFromTheHqIsIdle()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _hq);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(10f, 0f, 10f));
        TestDamage.Deal(match, worker, 10);
        Assert.True(match.GetUnit(worker).IsDamaged);

        Assert.True(match.IsUnitIdle(worker));
    }

    [Fact]
    public void AWorkerWhoseStationIsDestroyedBecomesIdle()
    {
        (Match match, EntityId worker, EntityId station) = WorkerAtItsStation();

        TestDamage.Destroy(match, station);
        TestMatches.RunTicks(match, 2);

        Assert.True(match.IsUnitIdle(worker));
    }

    [Fact]
    public void AWorkerKeepsItsStationWhileItIsDeconstructingAndAfterTheDeconstructIsCancelledButIdlesOnceItIsGone()
    {
        (Match match, EntityId worker, EntityId station) = WorkerAtItsStation();

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.IsUnitIdle(worker));
        Assert.NotEqual(GatheringPhase.Idle, UnitOf(match, worker).Detail!.Gathering);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, SideId.Cyan, station).Succeeded);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(match.IsUnitIdle(worker));
        Assert.NotEqual(GatheringPhase.Idle, UnitOf(match, worker).Detail!.Gathering);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, SideId.Cyan, station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(station, out _), 30f));
        TestMatches.RunTicks(match, 2);
        Assert.True(match.IsUnitIdle(worker));
    }

    [Fact]
    public void AnAttackMovingCombatUnitIsNotIdleEvenWhileItHaltsToFight()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 from = new(4f, 0f, 0f);
        EntityId attacker = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, from);
        match.SetAmmo(attacker, 10);
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, from + new Vector3(3f, 0f, 0f));
        Assert.True(match.IsUnitIdle(attacker));

        Assert.True(TestOrders.Move(match, SideId.Cyan, [attacker], from + new Vector3(-12f, 0f, 0f), MatchOrderKind.AttackMove).Succeeded);
        Assert.False(match.IsUnitIdle(attacker));

        // The enemy Worker is in weapon range, so the unit stops walking to fight it.
        TestMatches.RunTicks(match, 2);
        UnitView view = UnitOf(match, attacker);
        Assert.Equal(CombatOrder.AttackMoving, view.Detail!.CombatOrder);
        Assert.False(view.IsMoving);
        Assert.False(match.IsUnitIdle(attacker));
    }

    /// <summary>A Cyan Worker gathering for a finished Wood Station beside a Wood Deposit.</summary>
    private static (Match Match, EntityId Worker, EntityId Station) WorkerAtItsStation()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-8f, 0f, 6f), 1000);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, 4f));
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Cyan, [worker], station).Succeeded);
        TestMatches.RunTicks(match, 5);
        Assert.False(match.IsUnitIdle(worker));
        return (match, worker, station);
    }

    private static UnitView UnitOf(Match match, EntityId unit)
    {
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetUnit(unit, out UnitView view));
        return view;
    }
}
