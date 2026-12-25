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

        Assert.Equal([(close, 60)], events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id).Select(hit => (hit.Target, hit.Amount)));
        Assert.Equal(130, match.GetBuilding(away).Hp);
        Assert.Equal(130, match.GetBuilding(own).Hp);
        Assert.Equal(3.5f, Assert.Single(events.OfType<AbilityBlast>()).Radius);
        TestHeroes.RunSeconds(match, 1f);
        Assert.InRange(Vector3.Distance(hero.Position, _landing), 0f, 0.1f);
        Assert.Equal((ShippedHeroes.GrizzikOnFoot, 120, 120), (hero.Definition, hero.Hp, hero.MaxHp));
        Assert.Same(hero, TestHeroes.HeroOf(match));
    }

    [Fact]
    public void OnFootHeHitsForEight()
    {
        (Match match, UnitState hero) = OnFoot();
        EntityId target = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, -8f, 5f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], target).Succeeded);

        List<TickEvent> events = SnaggletoothStage.Events(match, 5f);

        int[] hits = [.. events.OfType<EntityDamaged>().Where(hit => hit.Source == hero.Id).Select(hit => hit.Amount)];
        Assert.InRange(hits.Length, 3, 6);
        Assert.All(hits, hit => Assert.Equal(8, hit));
    }

    [Fact]
    public void ThirtyScrapFromPilesBringTheWalkerBackAsItWasAndOnlyThenTheCooldownStarts()
    {
        (Match match, UnitState hero) = OnFoot(damage: 100, armour: 90);
        Assert.Equal(0, hero.Conditions.Armour);
        TestHeroes.RunSeconds(match, 10f);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.SecondCombat));
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, Vector3.Zero).Rejection);

        match.AddPile(ShippedGoods.Scrap, _landing, 20, 120f);
        TestHeroes.RunSeconds(match, 0.1f);
        Assert.Equal((10, 0), (hero.Hero.GoodsToRebuild, hero.Conditions.Armour));
        Assert.Equal(ShippedHeroes.GrizzikOnFoot, hero.Definition);

        match.AddPile(ShippedGoods.Scrap, _landing, 15, 120f);
        TestHeroes.RunSeconds(match, 0.1f);

        // The 5 left over are armour for the new walker.
        Assert.Equal((ShippedHeroes.Grizzik, 240, 15), (hero.Definition, hero.Hp, hero.Conditions.Armour));
        Assert.InRange(hero.Hero.CooldownOf(AbilitySlot.SecondCombat), 59.8f, 60f);
        TestHeroes.RunSeconds(match, 60f);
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
        Assert.Equal(18, hero.Hero!.GoodsToRebuild);

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(scrap: 50));
        if (hero.Inside.IsNone)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], shed).Succeeded);
        }

        Assert.True(TestMatches.RunUntil(match, () => hero.Hero.LostBody == null, 10f));
        Assert.Equal(32, SnaggletoothStage.Goods(match).Scrap);
        Assert.InRange(hero.Hp, 300, 302);
        Assert.InRange(hero.Hero.CooldownOf(AbilitySlot.SecondCombat), 59.5f, 60f);

        // The walker is hurt, so it is mended before he leaves.
        Assert.True(TestMatches.RunUntil(match, () => hero.Inside.IsNone, 5f));
        Assert.Equal((340, ShippedHeroes.Grizzik), (hero.Hp, hero.Definition));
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
        Assert.Equal((ShippedHeroes.Grizzik, 340, null), (back.Definition, back.Hp, back.Hero!.LostBody));
        Assert.Equal(0f, back.Hero.CooldownOf(AbilitySlot.SecondCombat));
    }

    [Fact]
    public void OnFootHeStillFiresHisFourRocketsDrawsScrapAndKicksCranks()
    {
        (Match match, UnitState hero) = OnFoot();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, -14f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(-8f, 0f, 6f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);
        match.AddPile(ShippedGoods.Scrap, new Vector3(-8f, 0f, -6f), 30, 120f);

        TestHeroes.RunSeconds(match, 2f);

        Assert.Equal(ShippedHeroes.Grizzik, hero.Definition);
    }

    [Fact]
    public void EjectNeedsAPointInReachWhereHeCanStand()
    {
        (Match match, UnitState hero) = With();
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero.Id, AbilitySlot.SecondCombat, new Vector3(8.6f, 0f, 0f)).Rejection);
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

    /// <summary>Grizzik after an Eject from the middle of the map to <see cref="_landing"/>, his walker having lost <paramref name="damage"/> and had <paramref name="armour"/>.</summary>
    private static (Match Match, UnitState Hero) OnFoot(int damage = 0, int armour = 0)
    {
        (Match match, UnitState hero) = With();
        if (damage > 0)
        {
            TestDamage.Deal(match, hero.Id, damage, from: new Vector3(0f, 0f, 6.8f)); // So far off that he doesn't get the attacker's wreck.
        }

        if (armour > 0)
        {
            match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, armour / 3, 120f);
            TestHeroes.RunSeconds(match, 0.1f);
            Assert.Equal(armour, hero.Conditions.Armour);
        }

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.SecondCombat, _landing);
        TestHeroes.RunSeconds(match, 1f);
        return (match, hero);
    }
}
