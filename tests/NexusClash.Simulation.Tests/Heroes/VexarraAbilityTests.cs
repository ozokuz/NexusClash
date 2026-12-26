using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Vexarra, the Waking Dream does, on the definitions the game ships. Her nose is in <see cref="VexarraNoseTests"/>.</summary>
public sealed class VexarraAbilityTests
{
    private const AbilitySlot Dragonfire = AbilitySlot.FirstCombat;
    private const AbilitySlot TakeWing = AbilitySlot.SecondCombat;
    private const AbilitySlot Airlift = AbilitySlot.Support;

    private static readonly HoardRecord _hoard = ShippedDefinitions.Create().GetFaction(ShippedCinderhoard.Id).Hoard!;
    private static readonly int _maxHp = ShippedDefinitions.Unit(ShippedHeroes.Vexarra).MaxHp;
    private static readonly int _hpPerLevel = ShippedDefinitions.Effect<HoardHealth>(ShippedHeroes.Vexarra).HpPerLevel;
    private static readonly BurningLine _fire = ShippedDefinitions.Effect<BurningLine>(ShippedHeroes.Vexarra);
    private static readonly FlyToPoint _flight = ShippedDefinitions.Effect<FlyToPoint>(ShippedHeroes.Vexarra);
    private static readonly FetchFromDeposit _airlift = ShippedDefinitions.Effect<FetchFromDeposit>(ShippedHeroes.Vexarra);

    private static Match WithVexarra(out UnitState vexarra)
    {
        Match match = CinderhoardStage.OnFlatGround();
        vexarra = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Vexarra, 0f));
        return match;
    }

    /// <summary>An enemy of <paramref name="match"/> that neither moves nor fights: a building.</summary>
    private static EntityId Target(Match match, float x, float z) => CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole, x, z, SideId.Orange);

    private static void SetLevel(Match match, int level) => TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: level * _hoard.WeightPerLevel));

    // --- Greed --------------------------------------------------------------------------------

    [Fact]
    public void GreedFollowsTheHoardAndKeepsHerShareOfHp()
    {
        Match match = WithVexarra(out UnitState vexarra);
        TestDamage.Deal(match, vexarra.Id, _maxHp / 3);
        int hurt = vexarra.Hp;

        SetLevel(match, 3);
        match.Step();
        Assert.Equal(_maxHp + (3 * _hpPerLevel), vexarra.MaxHp);
        Assert.Equal(hurt / (float)_maxHp, vexarra.Hp / (float)vexarra.MaxHp, 0.01f);

        SetLevel(match, _hoard.MaxLevel + 2);
        match.Step();
        Assert.Equal(_maxHp + (_hoard.MaxLevel * _hpPerLevel), vexarra.MaxHp);

        // Up and down again neither heals nor hurts.
        SetLevel(match, 0);
        match.Step();
        Assert.Equal((_maxHp, hurt), (vexarra.MaxHp, vexarra.Hp));
    }

    // --- Dragonfire ---------------------------------------------------------------------------

    [Fact]
    public void DragonfireHitsEveryEnemyOnTheLineAndTheGroundBurnsWhoeverIsOnIt()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId near = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 2f, side: SideId.Orange);
        EntityId far = Target(match, 8f, 0f);
        EntityId beside = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f, 2.5f, SideId.Orange);
        EntityId own = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 4f, -0.5f);

        var cast = MatchOrder.CastAbility(SideId.Cyan, vexarra.Id, Dragonfire, new Vector3(3f, 0f, 0f));
        match.Submit(SideId.Cyan, cast);
        TickResult first = match.Step();
        Assert.True(first.Outcomes[0].Succeeded);
        List<EntityDamaged> hits = [.. first.Events.OfType<EntityDamaged>(), .. CinderhoardStage.Events(match, _fire.Seconds + 2f).OfType<EntityDamaged>()];

        int pulses = (int)System.MathF.Round(_fire.Seconds / _fire.PulseSeconds);
        int[] expected = [_fire.Damage, .. Enumerable.Repeat(_fire.PulseDamage, pulses)];
        int shot = ShippedDefinitions.Unit(ShippedHeroes.Vexarra).Weapon!.Damage;
        Assert.Equal(expected, FireOn(far, hits, shot));
        Assert.Equal(_fire.Damage, FireOn(near, hits, shot)[0]);
        Assert.DoesNotContain(hits, hit => hit.Target == beside && hit.Amount != shot);
        Assert.DoesNotContain(hits, hit => hit.Target == own);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, vexarra.Id, Dragonfire, new Vector3(3f, 0f, 0f)).Rejection);
    }

    private static int[] FireOn(EntityId target, List<EntityDamaged> hits, int shot) => [.. hits.Where(hit => hit.Target == target && hit.Amount != shot).Select(hit => hit.Amount)];

    [Fact]
    public void WhoeverWalksOffTheBurningGroundStopsBurningAndItOutlivesHer()
    {
        Match match = WithVexarra(out UnitState vexarra);
        TestHeroes.MustCast(match, vexarra.Id, Dragonfire, new Vector3(0f, 0f, 5f));
        TestHeroes.Kill(match, vexarra.Id);
        EntityId late = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 0f, 5f, SideId.Orange);
        CinderhoardStage.Seconds(match, _fire.PulseSeconds + 0.1f);
        int burnt = match.GetUnit(late).Hp;
        Assert.True(burnt < match.GetUnit(late).MaxHp);

        TestOrders.Move(match, SideId.Orange, [late], new Vector3(4f, 0f, 5f));
        CinderhoardStage.Seconds(match, 1f);
        int after = match.GetUnit(late).Hp;
        CinderhoardStage.Seconds(match, 2f);
        Assert.Equal(after, match.GetUnit(late).Hp);
    }

    // --- Take Wing ----------------------------------------------------------------------------

    [Fact]
    public void TakeWingCarriesHerOverBuildingsAndStrikesWhereSheLands()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId below = Target(match, 5f, 0f);
        EntityId there = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 11.5f, 0f, SideId.Orange);
        EntityId away = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 11f, 5f, SideId.Orange);
        TestHeroes.MustCast(match, vexarra.Id, TakeWing, new Vector3(10f, 0f, 0f));
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, vexarra.Id, Dragonfire, new Vector3(20f, 0f, 0f)).Rejection);
        CinderhoardStage.Seconds(match, 0.4f);
        Assert.True(vexarra.Forced.IsLeap);
        Assert.Equal(match.GetUnit(there).MaxHp, match.GetUnit(there).Hp);

        CinderhoardStage.SecondsUntil(match, () => !vexarra.Forced.IsLeap, 3f);

        Assert.Equal(new Vector2(10f, 0f), new Vector2(vexarra.Position.X, vexarra.Position.Z));
        Assert.Equal(match.GetUnit(there).MaxHp - _flight.Damage, match.GetUnit(there).Hp);
        Assert.Equal(match.GetUnit(away).MaxHp, match.GetUnit(away).Hp);
        Assert.Equal(match.GetBuilding(below).MaxHp, match.GetBuilding(below).Hp);
        int landed = vexarra.Hp;
        TestDamage.Deal(match, vexarra.Id, 10);
        Assert.InRange(vexarra.Hp, 1, landed - 10);
    }

    [Fact]
    public void LandingBesideACrewedBuildingAboutToFallLetsItsCrewOut()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId pit = CinderhoardStage.Building(match, ShippedCinderhoard.MeltingPit, 12f, 0f, SideId.Orange);
        EntityId worker = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 15f, 0f, SideId.Orange);
        TestCrews.Crew(match, pit, worker);
        TestRetraining.AwaitInside(match, worker);
        TestDamage.Deal(match, pit, match.GetBuilding(pit).MaxHp * 3 / 4);
        Assert.Single(match.UnitsInside);

        TestHeroes.MustCast(match, vexarra.Id, TakeWing, new Vector3(9f, 0f, 0f));
        CinderhoardStage.SecondsUntil(match, () => match.UnitsInside.Count == 0, 3f);

        Assert.True(match.GetUnit(worker).IsAlive);
    }

    [Fact]
    public void ACrankedBuildingSheLandsOnExplodesBeforeTheTickEnds()
    {
        Match match = CinderhoardStage.OnFlatGroundAgainst(ShippedSnaggletooths.Id);
        UnitState vexarra = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Vexarra, 0f));
        EntityId hovel = CinderhoardStage.Building(match, ShippedSnaggletooths.Hovel, 12f, 0f, SideId.Orange);
        EntityId bystander = CinderhoardStage.Unit(match, ShippedSnaggletooths.Worker, 14.5f, 0f, SideId.Orange);
        TestDamage.Deal(match, hovel, match.GetBuilding(hovel).Hp - _flight.Damage);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, hovel, 1).Succeeded);

        TestHeroes.MustCast(match, vexarra.Id, TakeWing, new Vector3(9f, 0f, 0f));
        CinderhoardStage.SecondsUntil(match, () => match.Buildings.All(building => building.Id != hovel), 3f);

        Assert.False(vexarra.Forced.IsLeap);
        Assert.True(match.GetUnit(bystander).Hp < match.GetUnit(bystander).MaxHp, "The explosion should not wait for the next tick.");

        // A pending explosion would be missing from the keyframe.
        Match resumed = CinderhoardStage.OnFlatGroundAgainst(ShippedSnaggletooths.Id);
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        CinderhoardStage.Seconds(match, 1f);
        CinderhoardStage.Seconds(resumed, 1f);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    [Fact]
    public void TakeWingNeedsAPointInReachThatHerTeamSeesNow()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, fogOfWar: true);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, Vector3.Zero);
        TestHeroes.RunSeconds(match, 0.2f);
        float range = ShippedDefinitions.Ability(ShippedHeroes.Vexarra, TakeWing).CastRange;
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, vexarra, TakeWing, new Vector3(range + 0.5f, 0f, 0f)).Rejection);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, vexarra, TakeWing, new Vector3(range - 0.5f, 0f, 0f)).Rejection);

        // Explored a moment ago isn't enough either.
        EntityId scout = match.SpawnUnit(SideId.Cyan, ShippedCinderhoard.Worker, new Vector3(range, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.Kill(match, scout);
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, vexarra, TakeWing, new Vector3(range - 0.5f, 0f, 0f)).Rejection);
        TestHeroes.MustCast(match, vexarra, TakeWing, new Vector3(6f, 0f, 0f));
    }

    // --- Airlift ------------------------------------------------------------------------------

    [Fact]
    public void AirliftTakesHerAwayAndBringsTheDepositsGoodToTheStockpile()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, -20f), 100);
        TestOrders.Move(match, [vexarra.Id], new Vector3(0f, 0f, 9f));
        CinderhoardStage.Seconds(match, 0.5f);
        Vector3 left = vexarra.Position;
        TestHeroes.MustCast(match, vexarra.Id, Airlift, target: deposit);
        Assert.False(match.TryGetUnit(vexarra.Id, out _));
        Assert.Equal(100 - _airlift.Amount, match.GetDeposit(deposit).RemainingYield);
        Assert.True(match.HeroOf(SideId.Cyan).IsAlive);

        CinderhoardStage.Seconds(match, _airlift.AwaySeconds - 0.5f);
        Assert.Equal(0, CinderhoardStage.Goods(match).Ore);
        Assert.False(match.TryGetUnit(vexarra.Id, out _));

        CinderhoardStage.Seconds(match, 0.6f);
        Assert.Equal(_airlift.Amount, CinderhoardStage.Goods(match).Ore);
        Assert.Equal(left, match.GetUnit(vexarra.Id).Position);
        CinderhoardStage.Seconds(match, 0.5f);
        Assert.Equal(left, match.GetUnit(vexarra.Id).Position);
        float cooldown = ShippedDefinitions.Ability(ShippedHeroes.Vexarra, Airlift).CooldownSeconds;
        Assert.InRange(vexarra.Hero!.CooldownOf(Airlift), cooldown - _airlift.AwaySeconds - 2f, cooldown - _airlift.AwaySeconds);
    }

    [Fact]
    public void AirliftBringsWhatIsLeftAndIsRefusedOnAnEmptyDeposit()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId empty = match.AddDeposit(ShippedGoods.Ore, new Vector3(10f, 0f, 0f), 1);
        match.ExtractFromDeposit(empty, 1);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, vexarra.Id, Airlift, target: empty).Rejection);

        EntityId small = match.AddDeposit(ShippedGoods.Wood, new Vector3(-10f, 0f, 0f), 7);
        TestHeroes.MustCast(match, vexarra.Id, Airlift, target: small);
        CinderhoardStage.Seconds(match, _airlift.AwaySeconds + 0.1f);
        Assert.Equal(7, CinderhoardStage.Goods(match).Wood);
        Assert.True(match.GetDeposit(small).IsDepleted);
    }

    [Fact]
    public void AirliftNeedsADepositInSight()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, fogOfWar: true);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, Vector3.Zero);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, -20f), 100);
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.Equal(OrderRejection.TargetNotVisible, TestHeroes.Cast(match, vexarra, Airlift, target: deposit).Rejection);

        match.SpawnUnit(SideId.Cyan, ShippedCinderhoard.Worker, new Vector3(16f, 0f, -20f));
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, vexarra, Airlift, target: deposit);
    }

    [Fact]
    public void AfterAnAirliftShePutsDownBesideWhatStandsWhereSheLeft()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, -20f), 100);
        TestHeroes.MustCast(match, vexarra.Id, Airlift, target: deposit);
        BuildingAt(match, out EntityId built);
        CinderhoardStage.Seconds(match, _airlift.AwaySeconds + 0.1f);

        float gap = Match.DistanceToEdge(match.GetBuilding(built), match.GetUnit(vexarra.Id).Position);
        Assert.InRange(gap, 0.3f, 3f);
        TestOrders.WalkTo(match, vexarra.Id, new Vector3(0f, 0f, 9f));

        static void BuildingAt(Match match, out EntityId built) => built = CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole);
    }

    [Fact]
    public void ASideDefeatedDuringAnAirliftHasNoHeroLeft()
    {
        Match match = WithVexarra(out UnitState vexarra);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, -20f), 100);
        TestHeroes.MustCast(match, vexarra.Id, Airlift, target: deposit);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Cyan)).Succeeded);
        CinderhoardStage.Seconds(match, 0.2f);

        Assert.False(vexarra.IsAlive);
        Assert.DoesNotContain(match.UnitsInside, unit => unit.Side == SideId.Cyan);
    }
}
