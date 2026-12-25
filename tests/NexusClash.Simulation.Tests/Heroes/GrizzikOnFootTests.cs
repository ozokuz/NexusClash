using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>Boss Grizzik's Eject!, and his life on foot until he has his walker back.</summary>
public sealed class GrizzikOnFootTests
{
    private static readonly LeaveBody _eject = ShippedDefinitions.Effect<LeaveBody>(ShippedHeroes.Grizzik);
    private static readonly AbilityRecord _ejectAbility = ShippedDefinitions.Ability(ShippedHeroes.Grizzik, AbilitySlot.SecondCombat);
    private static readonly UnitRecord _onFoot = ShippedDefinitions.Unit(ShippedHeroes.GrizzikOnFoot);
    private static readonly int _walkerHp = ShippedDefinitions.Unit(ShippedHeroes.Grizzik).MaxHp;
    private static readonly int _armourPerScrap = ShippedDefinitions.Effect<PileArmour>(ShippedHeroes.Grizzik).ArmourPerGood;

    private static readonly Vector3 _landing = new(-8f, 0f, 0f);

    [Fact]
    public void EjectBlowsTheWalkerUpAndLeapsHimToThePointOnFoot()
    {
        (Match match, UnitState hero) = With();
        EntityId close = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 4f, side: SideId.Orange);
        EntityId away = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, 8f, SideId.Orange);
        EntityId own = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, -4f);
        match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, hero.Id, AbilitySlot.SecondCombat, _landing, default));
        List<TickEvent> events = SnaggletoothStage.Events(match, 0.05f);

        Assert.Equal([(close, _eject.Damage)], events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id).Select(hit => (hit.Target, hit.Amount)));
        Assert.All([away, own], building => Assert.False(match.GetBuilding(building).IsDamaged));
        Assert.Equal(_eject.BlastRadius, Assert.Single(events.OfType<AbilityBlast>()).Radius);
        TestHeroes.RunSeconds(match, 1f);
        Assert.InRange(Vector3.Distance(hero.Position, _landing), 0f, 0.1f);
        Assert.Equal((ShippedHeroes.GrizzikOnFoot, _onFoot.MaxHp, _onFoot.MaxHp), (hero.Definition, hero.Hp, hero.MaxHp));
        Assert.Same(hero, TestHeroes.HeroOf(match));
    }

    [Fact]
    public void OnFootHeHitsWithTheWeaponOfThatBody()
    {
        (Match match, UnitState hero) = OnFoot();
        EntityId target = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, -8f, 5f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], target).Succeeded);

        List<TickEvent> events = SnaggletoothStage.Events(match, 5f);

        int[] hits = [.. events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id).Select(hit => hit.Amount)];
        Assert.NotEmpty(hits);
        Assert.All(hits, hit => Assert.Equal(_onFoot.Weapon!.Damage, hit));
    }

    [Fact]
    public void EnoughScrapFromPilesBringsTheWalkerBackAsItWasAndOnlyThenTheCooldownStarts()
    {
        (Match match, UnitState hero) = OnFoot(damage: 100, scrap: 30);
        Assert.Equal(0, hero.Conditions.Armour);
        TestHeroes.RunSeconds(match, 10f);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.SecondCombat));
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, Vector3.Zero).Rejection);

        match.AddPile(ShippedGoods.Scrap, _landing, _eject.RebuildGoods - 10, 120f);
        TestHeroes.RunSeconds(match, 0.1f);
        Assert.Equal((10, 0), (hero.Hero.GoodsToRebuild, hero.Conditions.Armour));
        Assert.Equal(ShippedHeroes.GrizzikOnFoot, hero.Definition);

        match.AddPile(ShippedGoods.Scrap, _landing, 15, 120f);
        TestHeroes.RunSeconds(match, 0.1f);

        // The 5 left over are armour for the new walker.
        Assert.Equal((ShippedHeroes.Grizzik, _walkerHp - 100, 5 * _armourPerScrap), (hero.Definition, hero.Hp, hero.Conditions.Armour));
        Assert.InRange(hero.Hero.CooldownOf(AbilitySlot.SecondCombat), _ejectAbility.CooldownSeconds - 0.2f, _ejectAbility.CooldownSeconds);
        TestHeroes.RunSeconds(match, _ejectAbility.CooldownSeconds);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, Vector3.Zero);
    }

    [Fact]
    public void InTheWalkerShedHeTakesTheScrapFromTheStockpile()
    {
        (Match match, UnitState hero) = OnFoot(damage: 40);
        EntityId shed = SnaggletoothStage.Building(match, ShippedHeroes.WalkerShed, -14f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 12));

        // He is whole, but he has no walker.
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], shed).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => SnaggletoothStage.Goods(match).Scrap == 0, 10f));
        Assert.Equal(_eject.RebuildGoods - 12, hero.Hero!.GoodsToRebuild);

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 50));
        if (hero.Inside.IsNone)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], shed).Succeeded);
        }

        Assert.True(TestMatches.RunUntil(match, () => hero.Hero.LostBody == null, 10f));
        Assert.Equal(50 - (_eject.RebuildGoods - 12), SnaggletoothStage.Goods(match).Scrap);
        Assert.InRange(hero.Hp, _walkerHp - 40, _walkerHp - 38);
        Assert.InRange(hero.Hero.CooldownOf(AbilitySlot.SecondCombat), _ejectAbility.CooldownSeconds - 0.5f, _ejectAbility.CooldownSeconds);

        // The walker is hurt, so it is mended before he leaves.
        Assert.True(TestMatches.RunUntil(match, () => hero.Inside.IsNone, 5f));
        Assert.Equal((_walkerHp, ShippedHeroes.Grizzik), (hero.Hp, hero.Definition));
    }

    [Fact]
    public void DyingOnFootIsAHerosDeath()
    {
        (Match match, UnitState hero) = OnFoot();
        SnaggletoothStage.Building(match, ShippedHeroes.WalkerShed, -14f, 10f);

        TestHeroes.Kill(match, hero.Id);
        TestHeroes.RunSeconds(match, 0.1f);

        Assert.False(match.HeroOf(SideId.Cyan).IsAlive);
        Assert.Empty(match.Piles);
        Assert.True(TestMatches.RunUntil(match, () => match.HeroOf(SideId.Cyan).IsAlive, match.Definitions.Rules.HeroRespawnSeconds + 1f));
        UnitState back = TestHeroes.HeroOf(match)!;
        Assert.Equal((ShippedHeroes.Grizzik, _walkerHp, null), (back.Definition, back.Hp, back.Hero!.LostBody));
        Assert.Equal(0f, back.Hero.CooldownOf(AbilitySlot.SecondCombat));
    }

    [Fact]
    public void OnFootHeStillFiresHisRocketsDrawsScrapAndKicksCranks()
    {
        (Match match, UnitState hero) = OnFoot();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, -14f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(-8f, 0f, 6f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);
        match.AddPile(ShippedGoods.Scrap, new Vector3(-8f, 0f, -6f), _eject.RebuildGoods, 120f);

        TestHeroes.RunSeconds(match, 2f);

        Assert.Equal(ShippedHeroes.Grizzik, hero.Definition);
    }

    [Fact]
    public void EjectNeedsAPointInReachWhereHeCanStand()
    {
        (Match match, UnitState hero) = With();
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(_ejectAbility.CastRange + 0.6f, 0f, 0f)).Rejection);
        Assert.Equal(ShippedHeroes.Grizzik, hero.Definition);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.SecondCombat));
    }

    [Fact]
    public void HisOrdersOutliveTheChangeOfBody()
    {
        (Match match, UnitState hero) = With();
        TestOrders.Move(match, [hero.Id], new Vector3(-20f, 0f, 10f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(-7f, 0f, 0f));

        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(hero.Position, new Vector3(-20f, 0f, 10f)) < 1f, 15f));
        Assert.Equal(ShippedHeroes.GrizzikOnFoot, hero.Definition);
    }

    private static (Match Match, UnitState Hero) With()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        return (match, match.GetUnit(SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f)));
    }

    /// <summary>Grizzik after an Eject from the middle of the map to <see cref="_landing"/>, his walker having lost <paramref name="damage"/> and had the armour of <paramref name="scrap"/>.</summary>
    private static (Match Match, UnitState Hero) OnFoot(int damage = 0, int scrap = 0)
    {
        (Match match, UnitState hero) = With();
        if (damage > 0)
        {
            TestDamage.Deal(match, hero.Id, damage, from: new Vector3(0f, 0f, 6.8f)); // So far off that he doesn't get the attacker's wreck.
        }

        if (scrap > 0)
        {
            match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, scrap, 120f);
            TestHeroes.RunSeconds(match, 0.1f);
            Assert.Equal(scrap * _armourPerScrap, hero.Conditions.Armour);
        }

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, _landing);
        TestHeroes.RunSeconds(match, 1f);
        return (match, hero);
    }
}
