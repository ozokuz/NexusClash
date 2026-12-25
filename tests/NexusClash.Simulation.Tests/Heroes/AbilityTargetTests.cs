using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What a cast may name: a friendly Unit, an enemy Unit, an enemy building or a Deposit, and every reason one is refused.</summary>
public sealed class AbilityTargetTests
{
    private static readonly DefinitionId _robot = TestMatches.CombatRobot;
    private static readonly DefinitionId _factory = new("metal_factory");
    private static readonly DefinitionId _hq = new("hq");
    private static readonly EntityId _unused = new(9_999);

    private static readonly AbilityRecord _onFriend = TargetCaster.Cast(TargetCaster.Haste, AbilityTargeting.FriendlyUnit, AbilityTargetLimits.NoHeroes);
    private static readonly AbilityRecord _onEnemy = TargetCaster.Cast(TargetCaster.Drag, AbilityTargeting.EnemyUnit, AbilityTargetLimits.NoHeroes);
    private static readonly AbilityRecord _onEnemyBuilding = TargetCaster.Cast(TargetCaster.Halt, AbilityTargeting.EnemyBuilding);

    [Fact]
    public void ACastOnAFriendlyUnitReachesThatUnitAlone()
    {
        (Match match, UnitState hero) = Stage(_onFriend);
        EntityId named = match.SpawnUnit(SideId.Cyan, _robot, new Vector3(3f, 0f, 0f));
        EntityId other = match.SpawnUnit(SideId.Cyan, _robot, new Vector3(3f, 0f, 2f));

        AbilityCast cast = MustCast(match, hero, named);

        Assert.Equal((named, match.GetUnit(named).Position), (cast.Target, cast.Point));
        Assert.True(match.GetUnit(named).Conditions.HasFactor(UnitConditionKind.MoveSpeed, above: true));
        Assert.False(match.GetUnit(other).Conditions.HasFactor(UnitConditionKind.MoveSpeed, above: true));
        Assert.True(hero.Hero!.CooldownOf(AbilitySlot.FirstCombat) > 0f);
    }

    [Fact]
    public void ACastOnAnEnemyUnitReachesThatUnitAlone()
    {
        (Match match, UnitState hero) = Stage(_onEnemy);
        EntityId named = match.SpawnUnit(SideId.Orange, _robot, new Vector3(6f, 0f, 0f));
        EntityId other = match.SpawnUnit(SideId.Orange, _robot, new Vector3(6f, 0f, 2f));

        MustCast(match, hero, named);

        Assert.Equal(hero.Id, match.GetUnit(named).Forced.Puller);
        Assert.Equal(EntityId.None, match.GetUnit(other).Forced.Puller);
    }

    [Fact]
    public void ConditionsAndAPushReachTheNamedUnitAlone()
    {
        AffectUnits stunAndPush = new(AffectedUnits.Enemies, 8f, [], [new UnitCondition(UnitConditionKind.Stunned, 2f)], PushMetres: 3f, PushSpeed: 10f);
        (Match match, UnitState hero) = Stage(TargetCaster.Cast(stunAndPush, AbilityTargeting.EnemyUnit));
        EntityId named = match.SpawnUnit(SideId.Orange, _robot, new Vector3(4f, 0f, 0f));
        EntityId other = match.SpawnUnit(SideId.Orange, _robot, new Vector3(4f, 0f, 3f));

        MustCast(match, hero, named);

        Assert.True(match.GetUnit(named).Conditions.IsStunned);
        Assert.False(match.GetUnit(other).Conditions.IsStunned);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.InRange(match.GetUnit(named).Position.X, 6.5f, 7.5f);
    }

    [Fact]
    public void ConditionsForSomeKindsOfUnitRefuseAnother()
    {
        AffectUnits forWorkers = new(AffectedUnits.Enemies, 0f, [TestMatches.Worker], [new UnitCondition(UnitConditionKind.Stunned, 2f)]);
        (Match match, UnitState hero) = Stage(TargetCaster.Cast(forWorkers, AbilityTargeting.EnemyUnit));
        AssertRefused(match, hero, match.SpawnUnit(SideId.Orange, _robot, new Vector3(4f, 0f, 0f)), OrderRejection.InvalidTarget);
    }

    [Fact]
    public void ACastOnAnEnemyBuildingReachesThatBuilding()
    {
        (Match match, UnitState hero) = Stage(_onEnemyBuilding);
        EntityId named = match.AddBuilding(SideId.Orange, _factory, new Vector3(6f, 0f, 0f));

        MustCast(match, hero, named);

        Assert.True(match.GetBuilding(named).Conditions.IsBraced);
    }

    [Fact]
    public void AnEffectThatWorksAtAPointWorksWhereItsTargetStands()
    {
        (Match match, UnitState hero) = Stage(TargetCaster.Cast(new DamageStorm(2f, 3f, 0.5f, 5), AbilityTargeting.EnemyUnit));
        EntityId named = match.SpawnUnit(SideId.Orange, _robot, new Vector3(6f, 0f, 0f));

        MustCast(match, hero, named);

        Assert.Equal(new Vector2(6f, 0f), FlatOf(Assert.Single(match.AbilityAreas).Position));
    }

    [Fact]
    public void ACastWithoutARangeReachesADepositAnywhereInSightOfTheTeam()
    {
        (Match match, UnitState hero) = Stage(
            TargetCaster.Cast(new DamageStorm(2f, 3f, 0.5f, 5), AbilityTargeting.Deposit) with { CastRange = 0f }, fogOfWar: true);
        EntityId far = match.AddDeposit(ShippedGoods.Wood, new Vector3(24f, 0f, -24f), 50);
        match.Fog.Refresh();
        AssertRefused(match, hero, far, OrderRejection.TargetNotVisible);
        AssertRefused(match, hero, _unused, OrderRejection.TargetNotVisible);

        match.SpawnUnit(SideId.Cyan, _robot, new Vector3(20f, 0f, -24f));
        TestMatches.RunTicks(match, 1);
        MustCast(match, hero, far);

        Assert.Equal(FlatOf(match.Deposits.Single(deposit => deposit.Id == far).Position), FlatOf(Assert.Single(match.AbilityAreas).Position));
    }

    [Theory]
    [InlineData(AbilityTargeting.FriendlyUnit)]
    [InlineData(AbilityTargeting.EnemyUnit)]
    [InlineData(AbilityTargeting.EnemyBuilding)]
    public void ATargetBeyondTheRangeIsRefused(AbilityTargeting targeting)
    {
        (Match match, UnitState hero) = Stage(OfKind(targeting));
        AssertRefused(match, hero, Target(match, targeting, new Vector3(TargetCaster.Range + 4f, 0f, 0f)), OrderRejection.OutOfCastRange);
    }

    [Theory]
    [InlineData(AbilityTargeting.FriendlyUnit, OrderRejection.InvalidTarget)]
    [InlineData(AbilityTargeting.EnemyUnit, OrderRejection.FriendlyTarget)]
    [InlineData(AbilityTargeting.EnemyBuilding, OrderRejection.FriendlyTarget)]
    public void ATargetOfTheWrongSideIsRefused(AbilityTargeting targeting, OrderRejection expected)
    {
        (Match match, UnitState hero) = Stage(OfKind(targeting));
        SideId wrong = targeting == AbilityTargeting.FriendlyUnit ? SideId.Orange : SideId.Cyan;
        AssertRefused(match, hero, Target(match, targeting, new Vector3(4f, 0f, 0f), wrong), expected);
    }

    [Theory]
    [InlineData(AbilityTargeting.FriendlyUnit)]
    [InlineData(AbilityTargeting.EnemyUnit)]
    public void AnAbilityForOrdinaryUnitsRefusesAHero(AbilityTargeting targeting)
    {
        (Match match, UnitState hero) = Stage(OfKind(targeting));
        SideId side = targeting == AbilityTargeting.FriendlyUnit ? SideId.Cyan : SideId.Orange;
        EntityId named = side == SideId.Cyan ? hero.Id : match.SpawnUnit(side, ShippedHeroes.Bulwark, new Vector3(4f, 0f, 0f));
        AssertRefused(match, hero, named, OrderRejection.HeroNotAllowed);
    }

    [Fact]
    public void AnAbilityForAnyUnitTakesAnEnemyHero()
    {
        (Match match, UnitState hero) = Stage(_onEnemy with { TargetLimits = AbilityTargetLimits.None });
        EntityId enemy = match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(4f, 0f, 0f));

        MustCast(match, hero, enemy);

        Assert.Equal(hero.Id, match.GetUnit(enemy).Forced.Puller);
    }

    /// <summary>The answer to an id the Side can't see is the one to an id nothing has, so it tells nothing of what the fog hides.</summary>
    [Theory]
    [InlineData(AbilityTargeting.FriendlyUnit)]
    [InlineData(AbilityTargeting.EnemyUnit)]
    [InlineData(AbilityTargeting.EnemyBuilding)]
    public void AHiddenEnemyIsRefusedLikeNothing(AbilityTargeting targeting)
    {
        (Match match, UnitState hero) = Stage(OfKind(targeting), fogOfWar: true);
        EntityId unit = match.SpawnUnit(SideId.Orange, _robot, new Vector3(24f, 0f, 0f));
        EntityId building = match.AddBuilding(SideId.Orange, _factory, new Vector3(24f, 0f, 8f));
        match.Fog.Refresh();
        OrderRejection onNothing = Cast(match, hero, _unused).Rejection;

        Assert.NotEqual(OrderRejection.None, onNothing);
        AssertRefused(match, hero, unit, onNothing);
        AssertRefused(match, hero, building, onNothing);
    }

    [Fact]
    public void AnEnemyBuildingOnlyRememberedIsRefused()
    {
        (Match match, UnitState hero) = Stage(_onEnemyBuilding with { CastRange = 0f }, fogOfWar: true);
        EntityId building = match.AddBuilding(SideId.Orange, _factory, new Vector3(20f, 0f, 0f));
        EntityId scout = match.SpawnUnit(SideId.Cyan, _robot, new Vector3(14f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        TestHeroes.Kill(match, scout);
        TestMatches.RunTicks(match, 2);
        Assert.True(match.Fog.HasDiscovered(SideId.Cyan, building));

        AssertRefused(match, hero, building, OrderRejection.TargetNotVisible);
    }

    /// <summary>The Order waits for the next tick, and its target dies in the one that applies it, just before.</summary>
    [Theory]
    [InlineData(AbilityTargeting.FriendlyUnit, OrderRejection.InvalidTarget)]
    [InlineData(AbilityTargeting.EnemyUnit, OrderRejection.TargetNotVisible)]
    [InlineData(AbilityTargeting.EnemyBuilding, OrderRejection.TargetNotVisible)]
    public void ATargetDestroyedBeforeTheOrderAppliesRefusesTheCast(AbilityTargeting targeting, OrderRejection expected)
    {
        (Match match, UnitState hero) = Stage(OfKind(targeting));
        EntityId target = Target(match, targeting, new Vector3(4f, 0f, 0f));
        SideId owner = targeting == AbilityTargeting.FriendlyUnit ? SideId.Cyan : SideId.Orange;
        match.Submit(owner, MatchOrder.DebugDestroy(owner, target));
        match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.FirstCombat, target: target));

        TickResult result = match.Step();

        Assert.Equal([OrderRejection.None, expected], result.Outcomes.Select(outcome => outcome.Rejection));
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.FirstCombat));
        Assert.DoesNotContain(result.Events, happened => happened is AbilityCast);
    }

    [Fact]
    public void AUnitIsNoBuildingAndABuildingIsNoUnit()
    {
        (Match match, UnitState hero) = Stage(_onEnemy);
        AssertRefused(match, hero, match.AddBuilding(SideId.Orange, _factory, new Vector3(6f, 0f, 0f)), OrderRejection.InvalidTarget);

        (match, hero) = Stage(_onEnemyBuilding);
        AssertRefused(match, hero, match.SpawnUnit(SideId.Orange, _robot, new Vector3(4f, 0f, 0f)), OrderRejection.InvalidTarget);
    }

    [Fact]
    public void AnAbilityMayTakeSomeBuildingsOnly()
    {
        AssertTakes(AbilityTargetLimits.NoHqs, takes: [_factory, _robotFactory], refuses: [_hq]);
        AssertTakes(AbilityTargetLimits.OnlyGoodsFactories, takes: [_factory], refuses: [_hq, _robotFactory]);
        AssertTakes(AbilityTargetLimits.OnlySites, takes: [], refuses: [_factory, _hq]);

        (Match match, UnitState hero) = Stage(_onEnemyBuilding with { TargetLimits = AbilityTargetLimits.OnlySites });
        MustCast(match, hero, match.AddBuilding(SideId.Orange, _factory, new Vector3(6f, 0f, 0f), underConstruction: true));
    }

    [Fact]
    public void AnAbilityMayLeaveOutTheBuildingsOfAnAlly()
    {
        AbilityRecord onOwn = TargetCaster.Cast(TargetCaster.Halt, AbilityTargeting.Building, AbilityTargetLimits.OnlyOwnSide);
        MatchStartSettings settings = new(MatchFormat.TwoVsTwo, 7)
        {
            FogOfWar = false,
            MapSize = new Vector2(64f, 64f),
            Factions = [TestHeroes.Clankers, TestHeroes.Clankers, TestHeroes.Clankers, TestHeroes.Clankers],
        };
        Match match = new(settings, TargetCaster.With(onOwn), new DotRecastPathfinder(MapTerrain.CreateFlat(64, 64)));
        SideId ally = MatchFormats.AlliesOf(settings.Format, SideId.Cyan).Single(side => side != SideId.Cyan);
        UnitState hero = match.GetUnit(match.SpawnUnit(SideId.Cyan, TargetCaster.Id, Vector3.Zero));

        AssertRefused(match, hero, match.AddBuilding(ally, _factory, new Vector3(6f, 0f, 0f)), OrderRejection.InvalidTarget);
        MustCast(match, hero, match.AddBuilding(SideId.Cyan, _factory, new Vector3(-6f, 0f, 0f)));
    }

    private static readonly DefinitionId _robotFactory = new("robot_factory");

    private static void AssertTakes(AbilityTargetLimits limits, DefinitionId[] takes, DefinitionId[] refuses)
    {
        foreach (DefinitionId id in (DefinitionId[])[.. takes, .. refuses])
        {
            (Match match, UnitState hero) = Stage(_onEnemyBuilding with { TargetLimits = limits });
            OrderRejection expected = takes.Contains(id) ? OrderRejection.None : OrderRejection.InvalidTarget;
            Assert.Equal((id, expected), (id, Cast(match, hero, match.AddBuilding(SideId.Orange, id, new Vector3(6f, 0f, 0f))).Rejection));
        }
    }

    private static AbilityRecord OfKind(AbilityTargeting targeting) => targeting switch
    {
        AbilityTargeting.FriendlyUnit => _onFriend,
        AbilityTargeting.EnemyUnit => _onEnemy,
        _ => _onEnemyBuilding,
    };

    /// <summary>A Unit or building as <paramref name="targeting"/> takes one, at <paramref name="at"/>, of the Side it is for unless another is given.</summary>
    private static EntityId Target(Match match, AbilityTargeting targeting, Vector3 at, SideId? side = null) => targeting switch
    {
        AbilityTargeting.FriendlyUnit => match.SpawnUnit(side ?? SideId.Cyan, _robot, at),
        AbilityTargeting.EnemyUnit => match.SpawnUnit(side ?? SideId.Orange, _robot, at),
        _ => match.AddBuilding(side ?? SideId.Orange, _factory, at),
    };

    private static (Match Match, UnitState Hero) Stage(AbilityRecord cast, bool fogOfWar = false)
    {
        Match match = TestHeroes.Match(TestHeroes.Clankers, fogOfWar: fogOfWar, definitions: TargetCaster.With(cast));
        return (match, match.GetUnit(match.SpawnUnit(SideId.Cyan, TargetCaster.Id, Vector3.Zero)));
    }

    private static OrderOutcome Cast(Match match, UnitState hero, EntityId target) => TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, target: target);

    private static AbilityCast MustCast(Match match, UnitState hero, EntityId target)
    {
        match.Submit(hero.Side, MatchOrder.CastAbility(hero.Side, hero.Id, AbilitySlot.FirstCombat, target: target));
        TickResult result = match.Step();
        Assert.Equal(OrderRejection.None, result.Outcomes[0].Rejection);
        return Assert.Single(result.Events.OfType<AbilityCast>());
    }

    /// <summary>A refused cast costs nothing: it can be cast again at once.</summary>
    private static void AssertRefused(Match match, UnitState hero, EntityId target, OrderRejection expected)
    {
        Assert.Equal(expected, Cast(match, hero, target).Rejection);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.FirstCombat));
    }

    private static Vector2 FlatOf(Vector3 point) => new(point.X, point.Z);
}
