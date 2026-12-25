using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Neutrals;

/// <summary>What a neutral Unit does for each goal, and what it does when something comes between.</summary>
public sealed class NeutralGoalTests
{
    /// <summary>How far from its point a Unit may stop.</summary>
    private const float Near = 1.2f;
    private static readonly Vector3 _west = new(-10f, 0f, 0f);
    private static readonly Vector3 _east = new(10f, 0f, 0f);

    [Fact]
    public void AStandingUnitGoesToItsPostAndDoesNotAnswerAnAttack()
    {
        Match match = TestMatches.OnFlatGround();
        UnitState unit = Spawn(match, _west, NeutralGoal.Stand(Vector3.Zero));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        UnitState attacker = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-6f, 0f, 3f)));
        match.SetAmmo(attacker.Id, 3);
        TestOrders.For(match, MatchOrderKind.Attack, [attacker.Id], unit.Id);

        Assert.True(TestMatches.RunUntil(match, () => IsNear(unit, Vector3.Zero), 10f));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.True(unit.Hp < unit.MaxHp);
        Assert.Equal(attacker.MaxHp, attacker.Hp);
        Assert.True(IsNear(unit, Vector3.Zero));
    }

    [Fact]
    public void ARoutePassesOverABlockedPointAndStartsAgainAtItsEnd()
    {
        // One building leaves ground beside the point to walk to; a cross of five leaves none in reach.
        Match match = TestMatches.OnFlatGround();
        Vector3 middle = new(0f, 0f, 8f);
        UnitState unit = Spawn(match, _west, NeutralGoal.WalkRoute([_west, middle, _east], loops: true));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        match.AddBuilding(SideId.Orange, TestMatches.Hq, middle);
        Assert.True(TestMatches.RunUntil(match, () => IsNear(unit, _east), 20f));

        foreach (Vector3 side in (Vector3[])[new(-4f, 0f, 0f), new(4f, 0f, 0f), new(0f, 0f, -4f), new(0f, 0f, 4f)])
        {
            match.AddBuilding(SideId.Orange, TestMatches.Hq, middle + side);
        }

        Assert.True(TestMatches.RunUntil(match, () => IsNear(unit, _west), 20f));
        Assert.True(TestMatches.RunUntil(match, () => IsNear(unit, _east), 20f));
    }

    [Fact]
    public void AWanderingUnitKeepsToItsAreaWhenABuildingGoesUpInIt()
    {
        const float Radius = 6f;
        Match match = TestMatches.OnFlatGround();
        UnitState unit = Spawn(match, Vector3.Zero, NeutralGoal.Wander(Radius, pauseSeconds: 0.5f));
        List<Vector3> after = [];

        for (int second = 0; second < 60; second++)
        {
            if (second == 10)
            {
                match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(3f, 0f, 3f));
            }

            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            Assert.True(unit.Position.Length() <= Radius + Near);
            if (second > 12)
            {
                after.Add(unit.Position);
            }
        }

        Assert.True(after.Max(spot => spot.X) - after.Min(spot => spot.X) > Radius / 2f, "It stopped wandering.");
    }

    [Fact]
    public void AGuardAttacksWhoComesNearAndReturnsWhenTheyGetAway()
    {
        Match match = TestMatches.OnFlatGround();
        UnitState guard = Spawn(match, _west, NeutralGoal.Guard(radius: 8f, reach: 12f));
        UnitState intruder = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.Runner, _east));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(intruder.MaxHp, intruder.Hp);

        TestOrders.WalkTo(match, intruder.Id, _west + new Vector3(7f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => intruder.Hp < intruder.MaxHp, 5f));
        TestOrders.WalkTo(match, intruder.Id, new Vector3(1f, 0f, 0f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        TestOrders.WalkTo(match, intruder.Id, _east);

        Assert.True(TestMatches.RunUntil(match, () => IsNear(guard, _west) && !guard.Mover.IsMoving, 10f));
        int hp = intruder.Hp;
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(hp, intruder.Hp);
    }

    [Fact]
    public void AFleeingUnitRunsFromWhoComesNearAndSidewaysWhenItsBackIsToTheWall()
    {
        Match match = TestMatches.OnFlatGround();
        UnitState unit = Spawn(match, Vector3.Zero, NeutralGoal.Flee(radius: 5f, reach: 6f));
        UnitState hunter = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.Runner, _east));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(Vector3.Zero, unit.Position);

        TestOrders.WalkTo(match, hunter.Id, new Vector3(4f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => unit.Position.X < -4f, 5f));

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        match.AddBuilding(SideId.Orange, TestMatches.Hq, unit.Position + new Vector3(-4f, 0f, 0f));
        Vector3 cornered = unit.Position;
        TestOrders.WalkTo(match, hunter.Id, cornered + new Vector3(4f, 0f, 0f));

        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(unit.Position, cornered) > 3f, 5f));
        Assert.True(Vector3.Distance(unit.Position, hunter.Position) > 4f);
    }

    [Fact]
    public void ACarrierPutsItsGoodsDownAtItsPointOrWhereItDies()
    {
        Match match = TestMatches.OnFlatGround();
        NeutralGoal goal = NeutralGoal.Carry(ShippedGoods.Crystal, 12, _east, pileSeconds: 60f);
        UnitState arrives = Spawn(match, Vector3.Zero, goal);
        UnitState dies = Spawn(match, _west, goal);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        TestDamage.Destroy(match, dies.Id, by: SideId.Cyan);

        Assert.True(TestMatches.RunUntil(match, () => IsNear(arrives, _east), 10f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Equal([12, 12], match.Piles.Select(pile => pile.Amount));
        Assert.All(match.Piles, pile => Assert.Equal(ShippedGoods.Crystal, pile.Good));
        Assert.Contains(match.Piles, pile => Vector3.Distance(pile.Position, _east) < Near);
        Assert.Contains(match.Piles, pile => pile.Position.X < 0f);
    }

    [Fact]
    public void ARetaliatingUnitAttacksOnlyWhatAttackedItAndReturnsWhenThatIsGone()
    {
        Match match = TestMatches.OnFlatGround();
        UnitState unit = Spawn(match, Vector3.Zero, NeutralGoal.Retaliate(reach: 14f));
        UnitState bystander = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.Runner, new Vector3(0f, 0f, 3f)));
        UnitState attacker = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(6f, 0f, 0f)));
        match.SetAmmo(attacker.Id, 2);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(attacker.MaxHp, attacker.Hp);

        Assert.Equal(1, TestOrders.For(match, MatchOrderKind.Attack, [attacker.Id], unit.Id).Accepted);
        Assert.True(TestMatches.RunUntil(match, () => attacker.Hp < attacker.MaxHp, 5f));
        TestOrders.Move(match, [attacker.Id], new Vector3(11f, 0f, 0f));

        Assert.True(TestMatches.RunUntil(match, () => !attacker.IsAlive, 30f));
        Assert.False(IsNear(unit, Vector3.Zero));
        Assert.True(TestMatches.RunUntil(match, () => IsNear(unit, Vector3.Zero), 10f));
        Assert.Equal(bystander.MaxHp, bystander.Hp);
    }

    private static UnitState Spawn(Match match, Vector3 at, NeutralGoal goal) => match.GetUnit(match.SpawnNeutral(TestMatches.CombatRobot, at, goal));

    private static bool IsNear(UnitState unit, Vector3 point) => Vector3.Distance(unit.Position, point) < Near;
}
