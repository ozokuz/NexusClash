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
/// Auto-rearm (#136): a Combat robot with Auto-rearm on goes to Rearm by itself when its Magazine
/// runs empty, then carries on with its Orders; with it off (the default) it stops and waits; with
/// no Munitions Factory to go to it stops and drops its queue. The setting is match state.
/// </summary>
public sealed class AutoRearmTests
{
    private static readonly Vector3 _base = new(-8f, 0f, -4f);

    [Fact]
    public void WithAutoRearmOnARobotRearmsMidAttackMoveThenFinishesIt()
    {
        Match match = TestMatches.OnFlatGround();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 100);
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, _base + new Vector3(-4f, 0f, 6f));
        EntityId attacker = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _base);
        match.SetAmmo(attacker, 2);
        Assert.False(match.GetRobot(attacker).Combat!.AutoRearm);
        ulong offHash = match.ComputeStateHash();
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [attacker.Value], true)).Succeeded);
        Assert.True(match.GetRobot(attacker).Combat!.AutoRearm);
        Assert.NotEqual(offHash, match.ComputeStateHash());

        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _base + new Vector3(8f, 0f, 3f));
        match.DamageBuilding(station, match.GetBuilding(station).Hp - (4 * 10));
        Vector3 point = _base + new Vector3(16f, 0f, 0f);
        match.Submit(SideId.Cyan, AttackMove(attacker, point));

        bool rearmed = false;
        bool destroyed = false;
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            destroyed |= result.Events.OfType<EntityDestroyed>().Any(e => e.Entity == station);
            rearmed |= match.GetRobot(attacker).Combat!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
            if (destroyed && match.GetRobot(attacker).Combat!.Order == CombatOrder.Idle && !IsMoving(match, attacker))
            {
                break;
            }
        }

        Assert.True(rearmed);
        Assert.True(destroyed);
        Assert.True(Horizontal(match.GetRobot(attacker).Position, point) <= 2.5f);
        Assert.Equal(CombatOrder.Idle, match.GetRobot(attacker).Combat!.Order);
    }

    [Fact]
    public void WithNoMunitionsFactoryAnAutoRearmRobotStopsAndDropsItsQueue()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId attacker = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _base);
        match.SetAmmo(attacker, 1);
        match.AddBuilding(SideId.Orange, TestMatches.Station, _base + new Vector3(6f, 0f, 3f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [attacker.Value], true)).Succeeded);
        Vector3 point = _base + new Vector3(14f, 0f, 0f);
        Vector3 after = _base + new Vector3(0f, 0f, 10f);
        // The Move joins the queue behind the Attack-move in the same tick.
        match.Submit(SideId.Cyan, AttackMove(attacker, point));
        match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [attacker.Value], after, -1f, 0.5f) with { Value = MatchOrder.QueuedFlag });

        List<TickEvent> events = new();
        for (int tick = 0; tick < 10 * TickRate.TicksPerSecond; tick++)
        {
            TickResult result = ScenarioKeyframes.Step(match);
            Assert.All(result.Outcomes, outcome => Assert.True(outcome.Succeeded));
            events.AddRange(result.Events);
        }

        Assert.Equal(0, match.GetRobot(attacker).Combat!.Ammo);
        Assert.Empty(match.GetRobot(attacker).Queue.Entries);
        Assert.Equal(CombatOrder.Idle, match.GetRobot(attacker).Combat!.Order);
        Assert.False(IsMoving(match, attacker));
        Assert.True(Horizontal(match.GetRobot(attacker).Position, point) > 2.5f);
        Assert.True(Horizontal(match.GetRobot(attacker).Position, after) > 2.5f);
        Assert.Contains(events.OfType<CombatStopped>(), stopped => stopped.Robot == attacker && stopped.Reason == CombatStop.NoReachableMunitionsFactory);
    }

    [Fact]
    public void AnIdleRobotThatEmptiesItsMagazineRearmsOnlyWithAutoRearmOn()
    {
        Match match = TestMatches.OnFlatGround();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 100);
        match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, _base + new Vector3(-4f, 0f, 6f));
        EntityId off = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _base);
        EntityId on = match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, _base + new Vector3(0f, 0f, -2f));
        match.SetAmmo(off, 1);
        match.SetAmmo(on, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [on.Value], true)).Succeeded);
        match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, _base + new Vector3(4f, 0f, -1f));

        bool offRearmed = false;
        bool onRearmed = false;
        for (int tick = 0; tick < 3 * TickRate.TicksPerSecond; tick++)
        {
            ScenarioKeyframes.Step(match);
            offRearmed |= match.GetRobot(off).Combat!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
            onRearmed |= match.GetRobot(on).Combat!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;
        }

        Assert.Equal(0, match.GetRobot(off).Combat!.Ammo);
        Assert.False(offRearmed);
        Assert.Equal(CombatOrder.Idle, match.GetRobot(off).Combat!.Order);
        Assert.True(onRearmed);
    }

    private static MatchOrder AttackMove(EntityId robot, Vector3 point) =>
        MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [robot.Value], point, -1f, 0.5f);

    private static bool IsMoving(Match match, EntityId robot) =>
        Observer.Observe(match, Viewer.Spectator).TryGetRobot(robot, out RobotView view) && view.IsMoving;

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
