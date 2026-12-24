using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>
/// Auto-rearm (#136): a Combat unit with Auto-rearm on goes to Rearm by itself when its Magazine
/// runs empty, then carries on with its Orders; with it off (the default) it stops and waits; with
/// no Munitions Factory to go to it stops and drops its queue. The setting is match state.
/// </summary>
public sealed class AutoRearmTests
{
    private static readonly Vector3 _base = new(-8f, 0f, -4f);

    [Fact]
    public void WithAutoRearmOnAUnitRearmsMidAttackMoveThenFinishesIt()
    {
        Match match = TestMatches.OnFlatGround();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 100);
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, _base + new Vector3(-4f, 0f, 6f));
        EntityId attacker = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _base);
        match.SetAmmo(attacker, 2);
        Assert.False(match.GetUnit(attacker).Weapon!.AutoRearm);
        ulong offHash = match.ComputeStateHash();
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [attacker], true)).Succeeded);
        Assert.True(match.GetUnit(attacker).Weapon!.AutoRearm);
        Assert.NotEqual(offHash, match.ComputeStateHash());

        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _base + new Vector3(8f, 0f, 3f));
        TestDamage.Deal(match, station, match.GetBuilding(station).Hp - (4 * 10));
        Vector3 point = _base + new Vector3(16f, 0f, 0f);
        match.Submit(SideId.Cyan, AttackMove(attacker, point));

        bool rearmed = false;
        bool destroyed = false;
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            destroyed |= result.Events.OfType<EntityDestroyed>().Any(e => e.Entity == station);
            rearmed |= match.GetUnit(attacker).Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
            if (destroyed && match.GetUnit(attacker).Weapon!.Order == CombatOrder.Idle && !IsMoving(match, attacker))
            {
                break;
            }
        }

        Assert.True(rearmed);
        Assert.True(destroyed);
        Assert.True(Horizontal(match.GetUnit(attacker).Position, point) <= 2.5f);
        Assert.Equal(CombatOrder.Idle, match.GetUnit(attacker).Weapon!.Order);
    }

    [Fact]
    public void WithNoMunitionsFactoryAnAutoRearmUnitStopsAndDropsItsQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId attacker = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _base);
        match.SetAmmo(attacker, 1);
        match.AddBuilding(SideId.Orange, TestMatches.Station, _base + new Vector3(6f, 0f, 3f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [attacker], true)).Succeeded);
        Vector3 point = _base + new Vector3(14f, 0f, 0f);
        Vector3 after = _base + new Vector3(0f, 0f, 10f);
        // The Move joins the queue behind the Attack-move in the same tick.
        match.Submit(SideId.Cyan, AttackMove(attacker, point));
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [attacker], after, -1f, 0.5f) with { Value = MatchOrder.QueuedFlag });

        List<TickEvent> events = new();
        for (int tick = 0; tick < 10 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            Assert.All(result.Outcomes, outcome => Assert.True(outcome.Succeeded));
            events.AddRange(result.Events);
        }

        Assert.Equal(0, match.GetUnit(attacker).Weapon!.Ammo);
        Assert.Empty(match.GetUnit(attacker).Queue.Entries);
        Assert.Equal(CombatOrder.Idle, match.GetUnit(attacker).Weapon!.Order);
        Assert.False(IsMoving(match, attacker));
        Assert.True(Horizontal(match.GetUnit(attacker).Position, point) > 2.5f);
        Assert.True(Horizontal(match.GetUnit(attacker).Position, after) > 2.5f);
        Assert.Contains(events.OfType<CombatStopped>(), stopped => stopped.Unit == attacker && stopped.Reason == CombatStop.NoReachableMunitionsFactory);
    }

    [Fact]
    public void AnIdleUnitThatEmptiesItsMagazineRearmsOnlyWithAutoRearmOn()
    {
        Match match = TestMatches.OnFlatGround();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 100);
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, _base + new Vector3(-4f, 0f, 6f));
        EntityId off = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _base);
        EntityId on = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _base + new Vector3(0f, 0f, -2f));
        match.SetAmmo(off, 1);
        match.SetAmmo(on, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [on], true)).Succeeded);
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _base + new Vector3(4f, 0f, -1f));

        bool offRearmed = false;
        bool onRearmed = false;
        for (int tick = 0; tick < 3 * TickRate.TicksPerSecond; tick++)
        {
            ScenarioKeyframes.Step(match);
            offRearmed |= match.GetUnit(off).Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
            onRearmed |= match.GetUnit(on).Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
        }

        Assert.Equal(0, match.GetUnit(off).Weapon!.Ammo);
        Assert.False(offRearmed);
        Assert.Equal(CombatOrder.Idle, match.GetUnit(off).Weapon!.Order);
        Assert.True(onRearmed);
    }

    private static MatchOrder AttackMove(EntityId unit, Vector3 point) =>
        MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [unit], point, -1f, 0.5f);

    private static bool IsMoving(Match match, EntityId unit) =>
        Observer.Observe(match, Viewer.Spectator).TryGetUnit(unit, out UnitView view) && view.IsMoving;

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
