using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>The conditions any ability, Unit or building can put on a Unit, cast by a test-only Hero.</summary>
public sealed class UnitConditionTests
{
    private static readonly Vector3 _near = new(0f, 0f, 4f);

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void AMoveSpeedChangeHoldsForItsTime(float factor)
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 2f, factor))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);
        UnitState friend = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(2f, 0f, 0f)));

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(3.5f * factor, enemy.Speed, 3);
        Assert.Equal(3.5f, friend.Speed);
        TestHeroes.RunSeconds(match, 1.9f);
        Assert.Equal(3.5f * factor, enemy.Speed, 3);
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.Equal(3.5f, enemy.Speed);
    }

    [Fact]
    public void AnAttackSpeedChangeSpacesOutTheHits()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.AttackSpeed, 6f, 0.5f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = match.GetUnit(TestCaster.Shooter(match, SideId.Orange, _near));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(3, TestCaster.HitsOf(match, enemy.Id, hero.Id, 5.5f).Length);
        TestHeroes.RunSeconds(match, 1f);
        Assert.InRange(TestCaster.HitsBy(match, enemy.Id, 5.5f).Length, 5, 6);
    }

    [Theory]
    [InlineData(UnitConditionKind.DamageDealt, 1.5f, 10, 15)]
    [InlineData(UnitConditionKind.DamageTaken, 0.6f, 6, 10)]
    [InlineData(UnitConditionKind.Marked, 1.2f, 12, 10)]
    public void DamageChangesWorkOnTheHitsTheyAreAbout(UnitConditionKind kind, float factor, int taken, int dealt)
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(kind, 3f, factor))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = match.GetUnit(TestCaster.Shooter(match, SideId.Orange, _near));
        EntityId own = TestCaster.Shooter(match, SideId.Cyan, new Vector3(2f, 0f, 0f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(taken, TestCaster.HitsOf(match, own, enemy.Id, 1.5f)[0]);
        Assert.Equal(dealt, TestCaster.HitsOf(match, enemy.Id, hero.Id, 1f)[0]);
        TestHeroes.RunSeconds(match, 1f);
        Assert.Equal(10, TestCaster.HitsBy(match, own, 1.2f)[0]);
        Assert.Equal(10, TestCaster.HitsBy(match, enemy.Id, 1.2f)[0]);
    }

    [Fact]
    public void AMarkCountsOnlyForTheSideThatMadeItEvenAnAllyOfThatSideGainsNothing()
    {
        UnitConditions conditions = new();
        conditions.Give(new UnitCondition(UnitConditionKind.Marked, 5f, 1.2f), SideId.Cyan);

        Assert.Equal(1.2f, conditions.DamageTakenFactor(SideId.Cyan), 3);
        Assert.Equal(1f, conditions.DamageTakenFactor(SideId.Orange));
        Assert.Equal(1f, conditions.DamageTakenFactor(null));
    }

    [Fact]
    public void AStunnedUnitStandsHoldsItsFireAndThenGoesOn()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Stunned, 2f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState walker = Enemy(match, TestMatches.Worker);
        UnitState shooter = match.GetUnit(TestCaster.Shooter(match, SideId.Orange, new Vector3(3f, 0f, 3f)));
        Assert.True(TestOrders.Move(match, [walker.Id], new Vector3(-12f, 0f, 4f)).Succeeded);
        TestHeroes.RunSeconds(match, 0.3f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        Vector3 stood = walker.Position;

        Assert.Empty(TestCaster.HitsOf(match, shooter.Id, hero.Id, 1.8f));
        Assert.Equal(stood, walker.Position);
        Assert.NotEmpty(TestCaster.HitsBy(match, shooter.Id, 1.5f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(walker.Id), 6f));
        Assert.InRange(Vector3.Distance(walker.Position, new Vector3(-12f, 0f, 4f)), 0f, 0.7f);
    }

    [Fact]
    public void AStunnedWorkerNeitherGathersNorBuilds()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Stunned, 3f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(-6f, 0f, 8f));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-3f, 0f, 4f), 100);
        EntityId station = match.Buildings[^1].Id;
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(4f, 0f, 6f), underConstruction: true);
        UnitState gatherer = match.GetUnit(match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-3f, 0f, 2.3f)));
        UnitState builder = match.GetUnit(match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 3.8f)));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [gatherer.Id], station).Succeeded);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [builder.Id], site).Succeeded);
        TestHeroes.RunSeconds(match, 2f);
        Assert.InRange(gatherer.Gathering!.CargoAmount, 1, 5);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        int cargo = gatherer.Gathering.CargoAmount;
        float built = match.GetBuilding(site).ConstructionElapsed;
        TestHeroes.RunSeconds(match, 2.8f);

        Assert.Equal(cargo, gatherer.Gathering.CargoAmount);
        Assert.Equal(built, match.GetBuilding(site).ConstructionElapsed);
        TestHeroes.RunSeconds(match, 2f);
        Assert.True(gatherer.Gathering.CargoAmount > cargo);
        Assert.True(match.GetBuilding(site).ConstructionElapsed > built);
    }

    [Theory]
    [InlineData(UnitConditionKind.Stunned, OrderRejection.Stunned)]
    [InlineData(UnitConditionKind.Silenced, OrderRejection.Silenced)]
    public void AStunnedOrSilencedHeroCannotCast(UnitConditionKind kind, OrderRejection expected)
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(kind, 1f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = TestCaster.Spawn(match, _near, SideId.Orange);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.Equal(expected, TestHeroes.Cast(match, enemy.Id, AbilitySlot.FirstCombat).Rejection);
        TestHeroes.RunSeconds(match, 1f);
        TestHeroes.MustCast(match, enemy.Id, AbilitySlot.FirstCombat);
    }

    [Fact]
    public void ASilencedUnitStillMovesAndAttacks()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Silenced, 5f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = TestCaster.Spawn(match, _near, SideId.Orange);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        Assert.NotEmpty(TestCaster.HitsOf(match, enemy.Id, hero.Id, 3f));
    }

    [Fact]
    public void ArmourIsUsedUpBeforeHp()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Armour, 10f, 25f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);

        TestDamage.Deal(match, enemy.Id, 20);
        Assert.Equal((80, 5), (enemy.Hp, enemy.Conditions.Armour));
        TestDamage.Deal(match, enemy.Id, 12);
        Assert.Equal((73, 0), (enemy.Hp, enemy.Conditions.Armour));
    }

    [Fact]
    public void ArmourLeavesWithItsTimeAndSavesNobodyFromTheRules()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Armour, 1f, 500f)), TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Armour, UnitCondition.Forever, 500f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.RunSeconds(match, 1.1f);
        Assert.Equal(0, enemy.Conditions.Armour);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        TestHeroes.RunSeconds(match, 5f);
        Assert.Equal(500, enemy.Conditions.Armour);
        match.Submit(SideId.Orange, MatchOrder.Surrender(SideId.Orange));
        TestMatches.RunTicks(match, 1);
        Assert.False(match.TryGetUnit(enemy.Id, out _));
    }

    [Fact]
    public void OfTwoAlikeTheStrongestCountsAndTheOtherOutlastsIt()
    {
        Match match = TestCaster.Match(
        [
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 1f, 0.5f)),
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 3f, 0.8f)),
        ]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);
        Assert.Equal(3.5f * 0.5f, enemy.Speed, 3);
        TestHeroes.RunSeconds(match, 1.1f);
        Assert.Equal(3.5f * 0.8f, enemy.Speed, 3);
        TestHeroes.RunSeconds(match, 2f);
        Assert.Equal(3.5f, enemy.Speed);
    }

    [Fact]
    public void ANewOneRefreshesTheTimeAndDoesNotAdd()
    {
        Match match = TestCaster.Match([TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 2f, 0.5f), new UnitCondition(UnitConditionKind.Stunned, 2f))]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.RunSeconds(match, 1.5f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.RunSeconds(match, 1.8f);
        Assert.Equal(3.5f * 0.5f, enemy.Speed, 3);
        Assert.True(enemy.Conditions.IsStunned);
        TestHeroes.RunSeconds(match, 0.3f);
        Assert.Equal(3.5f, enemy.Speed);
        Assert.False(enemy.Conditions.IsStunned);
    }

    [Fact]
    public void DifferentOnesCombineAndSoDoASlowAndASpeedUp()
    {
        Match match = TestCaster.Match(
        [
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 5f, 0.5f), new UnitCondition(UnitConditionKind.DamageTaken, 5f, 2f)),
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.MoveSpeed, 5f, 1.4f), new UnitCondition(UnitConditionKind.Marked, 5f, 1.5f)),
        ]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = match.GetUnit(TestCaster.Shooter(match, SideId.Orange, _near));
        EntityId own = TestCaster.Shooter(match, SideId.Cyan, new Vector3(2f, 0f, 0f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);

        Assert.Equal(3f * 0.5f * 1.4f, enemy.Speed, 3);
        Assert.Equal(30, TestCaster.HitsOf(match, own, enemy.Id, 1.5f)[0]);
    }

    [Fact]
    public void EveryoneWhoSeesTheUnitSeesItsConditionsOnAGuestToo()
    {
        Match match = TestCaster.Match(
        [
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.Stunned, 5f), new UnitCondition(UnitConditionKind.Silenced, 5f), new UnitCondition(UnitConditionKind.MoveSpeed, 5f, 0.5f)),
            TestCaster.OnEnemies(new UnitCondition(UnitConditionKind.DamageDealt, 5f, 1.5f), new UnitCondition(UnitConditionKind.Armour, 5f, 60f), new UnitCondition(UnitConditionKind.Marked, 5f, 1.2f)),
        ]);
        UnitState hero = TestCaster.Spawn(match, Vector3.Zero);
        UnitState enemy = Enemy(match, TestMatches.Worker);
        Assert.True(TestOrders.Move(match, [enemy.Id], new Vector3(0f, 0f, 12f)).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat);

        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange), Viewer.Spectator })
        {
            MatchView view = Observer.Observe(match, viewer);
            MatchView guest = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
            Assert.Equal(view with { Fog = null }, guest);
            UnitView seen = guest.Units.Single(unit => unit.Id == enemy.Id);
            Assert.Equal(
                UnitConditionFlags.Stunned | UnitConditionFlags.Silenced | UnitConditionFlags.MovesSlower
                | UnitConditionFlags.DealsMoreDamage | UnitConditionFlags.Armoured | UnitConditionFlags.Marked,
                seen.Conditions);
            Assert.Equal(60, seen.Armour);
            Assert.False(seen.IsMoving);
        }
    }

    private static UnitState Enemy(Match match, DefinitionId kind) => match.GetUnit(match.SpawnUnit(SideId.Orange, kind, _near));
}
