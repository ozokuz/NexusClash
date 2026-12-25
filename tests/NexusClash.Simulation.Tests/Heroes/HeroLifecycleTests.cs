using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>A Side's one Hero: how it comes, dies, comes back, and heals in its Hero building.</summary>
public sealed class HeroLifecycleTests
{
    private static readonly Vector3 _home = new(0f, 0f, 0f);
    private static readonly DefinitionId _worker = new("worker");

    [Fact]
    public void AFinishedHeroBuildingBringsItsHeroWhichTakesNoUnitCapPlace()
    {
        Match match = TestHeroes.Match(TestHeroes.Clankers);
        EntityId site = match.AddBuilding(SideId.Cyan, ShippedHeroes.SwitchRoom, _home, underConstruction: true);
        TestHeroes.RunSeconds(match, 1f);
        Assert.Null(TestHeroes.HeroOf(match));

        match.FinishConstruction(site);
        TestHeroes.RunSeconds(match, 1f);

        UnitState hero = Assert.IsType<UnitState>(TestHeroes.HeroOf(match));
        Assert.Equal(ShippedHeroes.Foreman, hero.Definition);
        Assert.Equal(0, match.UnitCountOf(SideId.Cyan));
        Assert.Single(match.Units);
    }

    [Fact]
    public void ASideMayHaveOneHeroBuildingSitesIncluded()
    {
        Match match = Stocked(TestHeroes.Match(TestHeroes.Clankers));
        Assert.True(TestMatches.Place(match, SideId.Cyan, ShippedHeroes.SwitchRoom, _home).Succeeded);

        OrderOutcome other = TestMatches.Place(match, SideId.Cyan, ShippedHeroes.BlastDock, new Vector3(10f, 0f, 0f));
        OrderOutcome same = TestMatches.Place(match, SideId.Cyan, ShippedHeroes.SwitchRoom, new Vector3(10f, 0f, 0f));

        Assert.Equal(OrderRejection.BuildingLimitReached, other.Rejection);
        Assert.Equal(OrderRejection.BuildingLimitReached, same.Rejection);
    }

    [Fact]
    public void TheHeroOutlivesItsBuildingAndOnlyThatOneCanBeRebuiltUntilItDies()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        Stocked(match);
        TestHeroes.Kill(match, home);

        Assert.True(hero.IsAlive);
        Assert.Equal(OrderRejection.OtherHeroAlive, TestMatches.Place(match, SideId.Cyan, ShippedHeroes.BlastDock, _home).Rejection);

        TestHeroes.Kill(match, hero.Id);
        Assert.True(TestMatches.Place(match, SideId.Cyan, ShippedHeroes.BlastDock, _home).Succeeded);
    }

    [Fact]
    public void TheHeroBuildingCanBeRebuiltWhileItsHeroLivesAndBringsNoSecond()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        Stocked(match);
        TestHeroes.Kill(match, home);

        OrderOutcome rebuilt = TestMatches.Place(match, SideId.Cyan, ShippedHeroes.SwitchRoom, _home);
        Assert.True(rebuilt.Succeeded, rebuilt.Rejection.ToString());
        match.FinishConstruction(rebuilt.Created);
        TestHeroes.RunSeconds(match, 1f);

        Assert.Same(hero, TestHeroes.HeroOf(match));
    }

    [Fact]
    public void ADeadHeroComesBackForFreeAfterSixtySeconds()
    {
        (Match match, _, UnitState hero) = WithHero();
        TestHeroes.Kill(match, hero.Id);

        TestHeroes.RunSeconds(match, 59f);
        Assert.Null(TestHeroes.HeroOf(match));
        TestHeroes.RunSeconds(match, 1.5f);
        Assert.Equal(ShippedHeroes.Foreman, TestHeroes.HeroOf(match)?.Definition);
    }

    [Fact]
    public void TheRespawnTimerOutlivesTheBuildingAndHoldsBackAnotherHero()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestHeroes.Kill(match, hero.Id);
        TestHeroes.Kill(match, home);
        TestHeroes.RunSeconds(match, 30f);

        match.AddBuilding(SideId.Cyan, ShippedHeroes.BlastDock, _home);
        TestHeroes.RunSeconds(match, 29f);
        Assert.Null(TestHeroes.HeroOf(match));
        TestHeroes.RunSeconds(match, 1.5f);
        Assert.Equal(ShippedHeroes.Bulwark, TestHeroes.HeroOf(match)?.Definition);
    }

    [Fact]
    public void ABuildingFinishedAfterTheTimerBringsTheHeroAtOnce()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestHeroes.Kill(match, hero.Id);
        TestHeroes.Kill(match, home);
        TestHeroes.RunSeconds(match, 61f);
        Assert.Null(TestHeroes.HeroOf(match));

        match.AddBuilding(SideId.Cyan, ShippedHeroes.SwitchRoom, _home);
        TestMatches.RunTicks(match, 1);
        Assert.NotNull(TestHeroes.HeroOf(match));
    }

    [Theory]
    [InlineData(0f, 16, 8)]
    [InlineData(30f, 8, 4)]
    [InlineData(45f, 4, 2)]
    public void RevivingCostsLessTheLessTimeIsLeft(float waited, int metal, int crystal)
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestHeroes.Kill(match, hero.Id);
        TestHeroes.RunSeconds(match, waited);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 20, crystal: 10));

        OrderOutcome revived = TestOrders.OnBuilding(match, MatchOrderKind.ReviveHero, home);

        Assert.True(revived.Succeeded, revived.Rejection.ToString());
        Assert.NotNull(TestHeroes.HeroOf(match));
        GoodAmounts left = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.Equal((20 - metal, 10 - crystal), (left.Metal, left.Crystal));
    }

    [Fact]
    public void RevivingNeedsADeadHeroAFinishedHeroBuildingAndItsCost()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 1));
        Assert.Equal(OrderRejection.HeroNotDead, TestOrders.OnBuilding(match, MatchOrderKind.ReviveHero, home).Rejection);

        TestHeroes.Kill(match, hero.Id);
        Assert.Equal(OrderRejection.NotAffordable, TestOrders.OnBuilding(match, MatchOrderKind.ReviveHero, home).Rejection);
        EntityId hq = match.StartingHqOf(SideId.Cyan);
        Assert.Equal(OrderRejection.NotAHeroBuilding, TestOrders.OnBuilding(match, MatchOrderKind.ReviveHero, hq).Rejection);

        TestHeroes.Kill(match, home);
        EntityId site = match.AddBuilding(SideId.Cyan, ShippedHeroes.SwitchRoom, _home, underConstruction: true);
        Assert.Equal(OrderRejection.NotOperational, TestOrders.OnBuilding(match, MatchOrderKind.ReviveHero, site).Rejection);
    }

    [Fact]
    public void AnIdleHeroNearItsBuildingHealsAsAtAnHq()
    {
        (Match match, _, UnitState hero) = WithHero();
        TestDamage.Deal(match, hero.Id, 100);
        int hurt = hero.Hp;

        TestHeroes.RunSeconds(match, 4f);
        Assert.Equal(hurt, hero.Hp);
        TestHeroes.RunSeconds(match, 11f);
        Assert.InRange(hero.Hp - hurt, 45, 55);
    }

    [Fact]
    public void AHurtHeroHealsFastInsideAndComesOutWhole()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestDamage.Deal(match, hero.Id, 100);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], home).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !hero.Inside.IsNone, 5f));
        Assert.DoesNotContain(hero, match.Units);
        int hurt = hero.Hp;

        TestHeroes.RunSeconds(match, 1f);
        Assert.InRange(hero.Hp - hurt, 19, 21);

        Assert.True(TestMatches.RunUntil(match, () => hero.Inside.IsNone, 5f));
        Assert.Equal(hero.MaxHp, hero.Hp);
        Assert.Contains(hero, match.Units);
    }

    [Fact]
    public void CooldownsRunOnWhileTheHeroIsInside()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        match.SpawnUnit(SideId.Cyan, _worker, hero.Position + new Vector3(1f, 0f, 1f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat);
        TestDamage.Deal(match, hero.Id, 250);
        GoIn(match, hero, home);
        float before = hero.Hero!.CooldownOf(AbilitySlot.FirstCombat);

        TestHeroes.RunSeconds(match, 5f);

        Assert.False(hero.Inside.IsNone);
        Assert.Equal(before - 5f, hero.Hero.CooldownOf(AbilitySlot.FirstCombat), 1);
    }

    [Fact]
    public void TheHeroLeavesOnAnExitOrderAndWhenTheBuildingEvacuates()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestDamage.Deal(match, hero.Id, 250);
        GoIn(match, hero, home);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ReleaseCrew(SideId.Cyan, home, [])).Succeeded);
        Assert.True(hero.Inside.IsNone);

        GoIn(match, hero, home);
        TestDamage.Deal(match, home, 230);
        Assert.True(hero.Inside.IsNone);
        Assert.True(hero.IsAlive);
    }

    [Theory]
    [InlineData(MatchOrderKind.Deconstruct)]
    [InlineData(MatchOrderKind.Demolish)]
    public void RemovingTheBuildingLetsTheHeroOut(MatchOrderKind removal)
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        TestDamage.Deal(match, hero.Id, 250);
        GoIn(match, hero, home);

        Assert.True(TestOrders.OnBuilding(match, removal, home).Succeeded);

        Assert.True(hero.Inside.IsNone);
        Assert.True(hero.IsAlive);
    }

    [Fact]
    public void OnlyItsOwnHurtHeroMayEnterAHeroBuilding()
    {
        (Match match, EntityId home, UnitState hero) = WithHero();
        EntityId worker = match.SpawnUnit(SideId.Cyan, _worker, new Vector3(6f, 0f, 6f));

        Assert.Equal(OrderRejection.CannotCrew, TestOrders.For(match, MatchOrderKind.Crew, [worker], home).Rejection);
        Assert.Equal(OrderRejection.HeroUnhurt, TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], home).Rejection);
    }

    [Fact]
    public void ADebugOrderBringsNoSecondHero()
    {
        (Match match, _, _) = WithHero();
        EntityId hq = match.StartingHqOf(SideId.Cyan);
        OrderOutcome second = TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugSpawnUnit(SideId.Cyan, hq, ShippedHeroes.Bulwark));
        Assert.Equal(OrderRejection.OtherHeroAlive, second.Rejection);
    }

    private static void GoIn(Match match, UnitState hero, EntityId home)
    {
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hero.Id], home).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !hero.Inside.IsNone, 10f));
    }

    private static Match Stocked(Match match)
    {
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500, crystal: 100, metal: 100));
        return match;
    }

    private static (Match Match, EntityId Home, UnitState Hero) WithHero()
    {
        Match match = TestHeroes.Match(TestHeroes.Clankers);
        EntityId home = match.AddBuilding(SideId.Cyan, ShippedHeroes.SwitchRoom, _home);
        TestMatches.RunTicks(match, 1);
        return (match, home, TestHeroes.HeroOf(match)!);
    }
}
