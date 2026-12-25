using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Madam Corvina does, on the definitions the game ships.</summary>
public sealed class CorvinaAbilityTests
{
    private const AbilitySlot Knives = AbilitySlot.FirstCombat;
    private const AbilitySlot Crows = AbilitySlot.SecondCombat;
    private const AbilitySlot Counterfeit = AbilitySlot.Support;

    private static readonly UnitCondition _mark = ShippedDefinitions.Effect<ConditionsOnHit>(ShippedHeroes.Corvina).Conditions[0];
    private static readonly BladeFan _fan = ShippedDefinitions.Effect<BladeFan>(ShippedHeroes.Corvina);
    private static readonly DamageStorm _crows = ShippedDefinitions.Effect<DamageStorm>(ShippedHeroes.Corvina);
    private static readonly float _crowsCooldown = ShippedDefinitions.Ability(ShippedHeroes.Corvina, Crows).CooldownSeconds;
    private static readonly int _shot = ShippedDefinitions.Unit(ShippedHeroes.Corvina).Weapon!.Damage;

    private static Match WithCorvina(out UnitState corvina, bool fogOfWar = false)
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, fogOfWar: fogOfWar);
        corvina = Spawn(match, ShippedHeroes.Corvina, 0f);
        return match;
    }

    private static UnitState Spawn(Match match, DefinitionId unit, float x, float z = 0f, SideId side = SideId.Cyan) => match.GetUnit(BlackquillStage.Unit(match, unit, x, z, side));

    /// <summary>An enemy that stands still and does nothing.</summary>
    private static UnitState Enemy(Match match, float x, float z = 0f)
    {
        UnitState enemy = Spawn(match, ShippedHeroes.Bulwark, x, z, SideId.Orange);
        match.SetAmmo(enemy.Id, 0);
        return enemy;
    }

    private static int LostBy(UnitState unit) => unit.MaxHp - unit.Hp;

    private static int Marked(int damage) => (int)System.MathF.Round(damage * _mark.Strength);

    // --- Evil Eye -----------------------------------------------------------------------------

    [Fact]
    public void WhomSheHitsTakesMoreDamageFromHerSideForAWhile()
    {
        Match match = WithCorvina(out UnitState corvina);
        UnitState enemy = Spawn(match, TestDamage.Striker, 5f, 0f, SideId.Orange);
        match.SetAmmo(enemy.Id, 0);
        int maxHp = enemy.Hp;

        TestOrders.For(match, MatchOrderKind.Attack, [corvina.Id], enemy.Id);
        Assert.True(TestMatches.RunUntil(match, () => enemy.Hp < maxHp, 3f));
        Assert.Equal(_shot, maxHp - enemy.Hp); // The mark comes after the hit that puts it there.
        Assert.True(TestMatches.RunUntil(match, () => enemy.Hp < maxHp - _shot, 3f));
        Assert.Equal(_shot + Marked(_shot), maxHp - enemy.Hp);

        TestOrders.Move(match, [corvina.Id], new Vector3(-20f, 0f, 0f));
        BlackquillStage.Seconds(match, 0.5f);
        Assert.Equal(_mark.Strength, enemy.Conditions.DamageTakenFactor(SideId.Cyan), 3);
        Assert.Equal(1f, enemy.Conditions.DamageTakenFactor(SideId.Orange), 3);
        BlackquillStage.Seconds(match, _mark.Seconds);
        Assert.Equal(1f, enemy.Conditions.DamageTakenFactor(SideId.Cyan), 3);
    }

    // --- Feather Knives -----------------------------------------------------------------------

    [Fact]
    public void ThreeBladesHitAnEnemyCloseByOneHitsThoseFurtherOffAndAllAreMarked()
    {
        Match match = WithCorvina(out UnitState corvina);
        UnitState close = Enemy(match, 1.5f);
        UnitState behind = Enemy(match, 5f);
        UnitState aside = Enemy(match, 0f, 4f);
        UnitState beyond = Enemy(match, _fan.Length + 1.5f);
        UnitState friend = Spawn(match, ShippedBlackquill.Worker, 3f);
        corvina.Weapon!.ShotCooldown = 5f;

        TestHeroes.MustCast(match, corvina.Id, Knives, new Vector3(20f, 0f, 0f));

        Assert.Equal((3 * _fan.Damage, _fan.Damage), (LostBy(close), LostBy(behind)));
        Assert.Equal((0, 0, 0), (LostBy(aside), LostBy(beyond), LostBy(friend)));
        Assert.All(new[] { close, behind }, hit => Assert.Equal(_mark.Strength, hit.Conditions.DamageTakenFactor(SideId.Cyan), 3));
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, corvina.Id, Knives, new Vector3(20f, 0f, 0f)).Rejection);
    }

    [Fact]
    public void AHitThatIsTurnedAwayLeavesNoMark()
    {
        Match match = WithCorvina(out UnitState corvina);
        UnitState guarded = Spawn(match, ShippedHeroes.JackdawFinch, 5f, 0f, SideId.Orange);
        corvina.Weapon!.ShotCooldown = 1f;

        TestHeroes.MustCast(match, corvina.Id, Knives, guarded.Position);
        Assert.Equal((0, 1f), (LostBy(guarded), guarded.Conditions.DamageTakenFactor(SideId.Cyan)));
        BlackquillStage.Seconds(match, 3f);
        Assert.True(LostBy(guarded) > 0);
        Assert.Equal(_mark.Strength, guarded.Conditions.DamageTakenFactor(SideId.Cyan), 3);
    }

    // --- Murder of Crows ----------------------------------------------------------------------

    [Fact]
    public void AFlockHurtsAndSlowsTheAttacksOfEnemiesInItForItsTimeEvenAfterHerDeath()
    {
        Match match = WithCorvina(out UnitState corvina);
        UnitState inside = Enemy(match, 11f);
        UnitState outside = Enemy(match, 11f, 6f);
        UnitState friend = Spawn(match, ShippedBlackquill.Worker, 10f, 1f);
        TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(10f, 0f, 0f));
        TestHeroes.Kill(match, corvina.Id);
        BlackquillStage.Seconds(match, 1f);

        Assert.Equal(_crows.AttackFactor, inside.Conditions.AttackFactor, 3);
        Assert.Equal((1f, 1f), (outside.Conditions.AttackFactor, friend.Conditions.AttackFactor));

        BlackquillStage.Seconds(match, _crows.Seconds);
        Assert.Equal((40, 0, 0), (LostBy(inside), LostBy(outside), LostBy(friend))); // 4 per second for 10 seconds.
        Assert.Equal(1f, inside.Conditions.AttackFactor);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void AFlockSlowsATurretToo()
    {
        Assert.InRange(ShotsIn(withCrows: true) / (float)ShotsIn(withCrows: false), _crows.AttackFactor - 0.1f, _crows.AttackFactor + 0.1f);

        static int ShotsIn(bool withCrows)
        {
            Match match = WithCorvina(out UnitState corvina);
            EntityId turret = BlackquillStage.Building(match, TestMatches.Turret, 10f, 0f, SideId.Orange);
            TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(ammo: 100));
            Spawn(match, ShippedHeroes.Bulwark, 10f, 7f);
            if (withCrows)
            {
                TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(9f, 0f, 0f));
            }

            TestHeroes.Kill(match, corvina.Id);
            return BlackquillStage.Events(match, 9.5f).OfType<ShotFired>().Count(shot => shot.Shooter == turret);
        }
    }

    [Fact]
    public void AnotherCastSendsTheFlockOnWithoutTouchingItsTimeOrTheCooldown()
    {
        Match match = WithCorvina(out UnitState corvina);
        TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(10f, 0f, 0f));
        AbilityArea flock = Assert.Single(match.AbilityAreas);
        BlackquillStage.Seconds(match, 4f);

        TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(-10f, 0f, 0f));
        Assert.Equal(_crowsCooldown - 4f, corvina.Hero!.CooldownOf(Crows), 0.2f);
        BlackquillStage.Seconds(match, 1f);
        Assert.InRange(flock.Position.X, -1f, 1f); // Halfway: 10 of 20 m.
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, corvina.Id, Crows, new Vector3(13f, 0f, 0f)).Rejection);
        BlackquillStage.Seconds(match, 1.5f);
        Assert.Equal(new Vector3(-10f, 0f, 0f), Assert.Single(match.AbilityAreas).Position);

        BlackquillStage.Seconds(match, _crows.Seconds - 6.5f + 0.2f);
        Assert.Empty(match.AbilityAreas);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, corvina.Id, Crows, new Vector3(10f, 0f, 0f)).Rejection);
    }

    [Fact]
    public void AFlockSeesForHerTeamWhereItIs()
    {
        Match match = WithCorvina(out UnitState corvina, fogOfWar: true);
        UnitState enemy = Enemy(match, 16f);
        BlackquillStage.Seconds(match, 0.2f);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy.Id));

        TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(11f, 0f, 0f));
        BlackquillStage.Seconds(match, 0.2f);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, enemy.Id));

        TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(0f, 0f, 11f));
        BlackquillStage.Seconds(match, 2f);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy.Id));
    }

    // --- Counterfeit --------------------------------------------------------------------------

    private static readonly FactoryRecipeRecord _recipe = ShippedDefinitions.Recipe(TestMatches.MetalFactory);

    /// <summary>An Orange Metal factory near her with all it needs for a few batches.</summary>
    private static EntityId Factory(Match match)
    {
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 100, ore: 100));
        return BlackquillStage.Building(match, TestMatches.MetalFactory, 6f, 0f, SideId.Orange);
    }

    private static int MetalOf(Match match) => TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Metal];

    [Fact]
    public void ACounterfeitSpoilsOneBatchAndTheOwnerIsToldWhenItIsDone()
    {
        Match match = WithCorvina(out UnitState corvina);
        EntityId factory = Factory(match);
        BlackquillStage.Seconds(match, 1f);
        TestHeroes.MustCast(match, corvina.Id, Counterfeit, target: factory);
        TestHeroes.Kill(match, corvina.Id); // What she did stays done.

        BatchSpoiled told = Assert.Single(BlackquillStage.Events(match, _recipe.CycleSeconds + 1f).OfType<BatchSpoiled>());
        Assert.Equal((SideId.Orange, factory, _recipe.MainGood, _recipe.Outputs[_recipe.MainGood]), (told.Side, told.Building, told.Good, told.Amount));
        Assert.Equal(0, MetalOf(match));

        Assert.Empty(BlackquillStage.Events(match, _recipe.CycleSeconds).OfType<BatchSpoiled>());
        Assert.Equal(_recipe.Outputs[_recipe.MainGood], MetalOf(match));
    }

    [Fact]
    public void ACounterfeitIsRefusedWhereItMakesNoGoodsIsHiddenOrWouldAddNothing()
    {
        Match match = WithCorvina(out UnitState corvina, fogOfWar: true);
        EntityId factory = Factory(match);
        TestMatches.SetGoods(match, SideId.Orange, []); // It never finishes a batch.
        EntityId station = BlackquillStage.Building(match, TestMatches.Station, 0f, 6f, SideId.Orange);
        EntityId own = BlackquillStage.Building(match, TestMatches.MetalFactory, -6f);
        EntityId far = BlackquillStage.Building(match, TestMatches.MetalFactory, 0f, -11.5f, SideId.Orange);
        EntityId hidden = BlackquillStage.Building(match, TestMatches.MetalFactory, 25f, 0f, SideId.Orange);
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(5f, 0f, 5f), underConstruction: true);
        BlackquillStage.Seconds(match, 0.2f);

        Assert.All(
            new[]
            {
                (station, OrderRejection.InvalidTarget), (own, OrderRejection.FriendlyTarget), (far, OrderRejection.OutOfCastRange),
                (hidden, OrderRejection.TargetNotVisible), (site, OrderRejection.InvalidTarget),
            },
            each => Assert.Equal(each.Item2, TestHeroes.Cast(match, corvina.Id, Counterfeit, target: each.Item1).Rejection));
        Assert.Equal(0f, corvina.Hero!.CooldownOf(Counterfeit));

        TestHeroes.MustCast(match, corvina.Id, Counterfeit, target: factory);
        BlackquillStage.Seconds(match, ShippedDefinitions.Ability(ShippedHeroes.Corvina, Counterfeit).CooldownSeconds + 0.2f);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, corvina.Id, Counterfeit, target: factory).Rejection);
    }

    [Fact]
    public void AKeyframeKeepsHerMarksHerFlocksWayAndWhatSheSpoiled()
    {
        Match match = Staged();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match resumed = Staged();
        BlackquillStage.Seconds(resumed, 3f);
        resumed.RestoreKeyframe(keyframe);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        BlackquillStage.Seconds(match, 22f);
        BlackquillStage.Seconds(resumed, 22f);

        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());

        static Match Staged()
        {
            Match match = WithCorvina(out UnitState corvina);
            Enemy(match, 0f, 3f);
            EntityId factory = Factory(match);
            TestHeroes.MustCast(match, corvina.Id, Knives, new Vector3(0f, 0f, 5f));
            TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(0f, 0f, 10f));
            TestHeroes.MustCast(match, corvina.Id, Counterfeit, target: factory);
            TestHeroes.MustCast(match, corvina.Id, Crows, new Vector3(0f, 0f, -10f));
            BlackquillStage.Seconds(match, 0.5f);
            return match;
        }
    }
}
