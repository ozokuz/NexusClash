using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>Units without a weapon that strengthen those near them, and how they go along on an Attack-move.</summary>
public sealed class AuraTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    private static EntityId Spawn(Match match, DefinitionId unit, float x, float z, SideId side = Cyan) =>
        match.SpawnUnit(side, unit, new Vector3(x, 0f, z));

    private static (float Damage, float Speed) FactorsOf(Match match, EntityId unit) =>
        (match.GetUnit(unit).Conditions.DamageDealtFactor, match.GetUnit(unit).Conditions.MoveFactor);

    [Fact]
    public void ItStrengthensTheNamedUnitsOfItsTeamNearIt()
    {
        // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
        Match match = TestSwearers.OnFlatGround(MatchFormat.TwoVsTwo);
        EntityId piper = Spawn(match, TestSwearers.Piper, 0f, 0f);
        EntityId near = Spawn(match, TestSwearers.Brawler, 5f, 0f);
        EntityId far = Spawn(match, TestSwearers.Brawler, 0f, 8f);
        EntityId allied = Spawn(match, TestSwearers.Brawler, 0f, -3f, Orange);
        EntityId other = Spawn(match, TestMatches.CombatRobot, -4f, 0f);

        TestMatches.RunTicks(match, 1);

        Assert.Equal((1.5f, 1.1f), FactorsOf(match, near));
        Assert.Equal((1.5f, 1.1f), FactorsOf(match, allied));
        Assert.All(new[] { piper, far, other }, unit => Assert.Equal((1f, 1f), FactorsOf(match, unit)));
    }

    [Fact]
    public void AnEnemyGetsNothing()
    {
        Match match = TestSwearers.OnFlatGround();
        Spawn(match, TestSwearers.Piper, 0f, 0f);
        EntityId enemy = Spawn(match, TestMatches.Worker, 5f, 0f, Orange);

        TestMatches.RunTicks(match, 1);

        Assert.Equal((1f, 1f), FactorsOf(match, enemy));
    }

    [Fact]
    public void TwoDontAddUpAndItEndsWithThem()
    {
        Match match = TestSwearers.OnFlatGround();
        EntityId first = Spawn(match, TestSwearers.Piper, 0f, 0f);
        EntityId second = Spawn(match, TestSwearers.Piper, 0f, 3f);
        EntityId brawler = Spawn(match, TestSwearers.Brawler, 3f, 0f);
        TestMatches.RunTicks(match, 5);
        Assert.Equal((1.5f, 1.1f), FactorsOf(match, brawler));
        Assert.Equal((1.5f, 1.1f), FactorsOf(match, first));

        TestDamage.Destroy(match, first);
        TestMatches.RunTicks(match, 2);
        Assert.Equal((1.5f, 1.1f), FactorsOf(match, brawler));
        TestDamage.Destroy(match, second);
        TestMatches.RunTicks(match, 2);
        Assert.Equal((1f, 1f), FactorsOf(match, brawler));
    }

    [Fact]
    public void ItGoesAlongOnAnAttackMoveBehindTheFightersItHelps()
    {
        Match match = TestSwearers.OnFlatGround();
        List<EntityId> brawlers = TestSwearers.Spawn(match, Cyan, TestSwearers.Brawler, new Vector3(-8f, 0f, -1f), 3);
        EntityId piper = Spawn(match, TestSwearers.Piper, -7f, 2f);

        OrderOutcome outcome = TestOrders.Move(match, [.. brawlers, piper], new Vector3(4f, 0f, 0f), MatchOrderKind.AttackMove);
        Assert.Equal(4, outcome.Accepted);

        int ahead = 0;
        for (int i = 0; i < 15 * TickRate.TicksPerSecond; i++)
        {
            TestMatches.RunTicks(match, 1);
            float foremost = brawlers.Max(id => match.GetUnit(id).Position.X);
            ahead += i > 60 && match.GetUnit(piper).Position.X > foremost - 1f ? 1 : 0;
        }

        Assert.Equal(0, ahead);
        Assert.True(match.GetUnit(piper).Position.X > -2f, "The Piper stayed behind altogether.");
        Assert.True(match.IsUnitIdle(piper));
        Assert.Contains(brawlers, id => FactorsOf(match, id).Damage > 1f);
    }

    [Fact]
    public void ItWaitsBehindFightersHeldUpByAnEnemyAndGoesOnWithThem()
    {
        Match match = TestSwearers.OnFlatGround();
        List<EntityId> brawlers = TestSwearers.Spawn(match, Cyan, TestSwearers.Brawler, new Vector3(-8f, 0f, -1f), 3);
        EntityId piper = Spawn(match, TestSwearers.Piper, -8f, 3f);
        EntityId enemy = Spawn(match, TestSwearers.Piper, -2f, 0f, Orange);
        TestOrders.Move(match, [.. brawlers, piper], new Vector3(8f, 0f, 0f), MatchOrderKind.AttackMove);

        while (match.TryGetUnit(enemy, out _))
        {
            TestMatches.RunTicks(match, 1);
            Assert.True(match.GetUnit(piper).Position.X < brawlers.Max(id => match.GetUnit(id).Position.X));
        }

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(piper), 15f));
        Assert.True(match.GetUnit(piper).Position.X > 2f, "The Piper did not go on.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AloneItGoesWhereItIsSentAndThenHasNothingToDo(bool queued)
    {
        Match match = TestSwearers.OnFlatGround();
        EntityId piper = Spawn(match, TestSwearers.Piper, -8f, 0f);
        Vector3 goal = new(-2f, 0f, 5f);
        if (queued)
        {
            TestOrders.Move(match, [piper], new Vector3(-6f, 0f, 3f));
            Assert.True(TestOrders.Queue(match, MatchOrderKind.AttackMove, [piper], point: goal).Succeeded);
        }
        else
        {
            TestOrders.Move(match, [piper], goal, MatchOrderKind.AttackMove);
        }

        Assert.False(match.IsUnitIdle(piper));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(piper), 15f));
        Assert.True(Vector3.Distance(goal, match.GetUnit(piper).Position) < 1f);
    }

    [Fact]
    public void AMoveEndsItsAttackMove()
    {
        Match match = TestSwearers.OnFlatGround();
        List<EntityId> brawlers = TestSwearers.Spawn(match, Cyan, TestSwearers.Brawler, new Vector3(-8f, 0f, 0f));
        EntityId piper = Spawn(match, TestSwearers.Piper, -6f, 2f);
        TestOrders.Move(match, [.. brawlers, piper], new Vector3(6f, 0f, 0f), MatchOrderKind.AttackMove);
        TestMatches.RunTicks(match, 10);
        Assert.True(match.GetUnit(piper).Escort!.IsUnderWay);

        TestOrders.WalkTo(match, piper, new Vector3(-10f, 0f, -6f));
        Assert.False(match.GetUnit(piper).Escort!.IsUnderWay);
    }

    [Fact]
    public void EnemiesFireAtItByThemselves()
    {
        Match match = TestSwearers.OnFlatGround();
        EntityId worker = Spawn(match, TestMatches.Worker, 0f, 2f);
        EntityId piper = Spawn(match, TestSwearers.Piper, 0f, -4f);
        match.SetAmmo(Spawn(match, TestMatches.CombatRobot, 3f, 0f, Orange), 20);

        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);

        Assert.True(!match.TryGetUnit(piper, out UnitState hurt) || hurt.Hp < hurt.MaxHp);
        Assert.Equal(match.GetUnit(worker).MaxHp, match.GetUnit(worker).Hp);
    }
}
