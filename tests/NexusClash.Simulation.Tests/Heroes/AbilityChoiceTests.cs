using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>A cast that comes with a choice: here, to spend a quarter, half or all of 12 Mana on a line.</summary>
public sealed class AbilityChoiceTests
{
    private static readonly AbilityRecord _spend = TargetCaster.Cast(
        new PiercingLine(1f, 20, 8f, ShippedGoods.Mana, 12, 3f, 0f), AbilityTargeting.Direction) with
    { Choices = [0.25f, 0.5f, 1f] };

    [Theory]
    [InlineData(1, 3, 29)] // 20, and 3 for each Mana.
    [InlineData(2, 6, 38)]
    [InlineData(3, 12, 56)]
    public void TheChoiceDecidesWhatTheCastSpendsAndDoes(int choice, int spent, int damage)
    {
        (Match match, UnitState hero, EntityId enemy) = Stage(_spend);
        int hp = match.GetUnit(enemy).Hp;

        Assert.Equal(OrderRejection.None, Cast(match, hero, choice).Rejection);

        Assert.Equal(damage, hp - match.GetUnit(enemy).Hp);
        Assert.Equal(40 - spent, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Mana]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(MatchOrder.MaxChoice)]
    public void AChoiceThatIsNotOfferedIsRefusedAtNoCost(int choice)
    {
        (Match match, UnitState hero, EntityId enemy) = Stage(_spend);
        int hp = match.GetUnit(enemy).Hp;

        Assert.Equal(OrderRejection.InvalidChoice, Cast(match, hero, choice).Rejection);

        Assert.Equal(hp, match.GetUnit(enemy).Hp);
        Assert.Equal(40, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Mana]);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.FirstCombat));
    }

    [Fact]
    public void AnAbilityWithoutAChoiceRefusesOne()
    {
        (Match match, UnitState hero, _) = Stage(_spend with { Choices = [] });
        Assert.Equal(OrderRejection.InvalidChoice, Cast(match, hero, 1).Rejection);
        Assert.Equal(OrderRejection.None, Cast(match, hero, 0).Rejection);
    }

    [Fact]
    public void DefinitionsRefuseAChoiceOfOneAndLimitsOnWhatIsNotNamed()
    {
        Assert.Throws<ArgumentException>(() => TargetCaster.With(_spend with { Choices = [1f] }));
        Assert.Throws<ArgumentException>(() => TargetCaster.With(_spend with { TargetLimits = AbilityTargetLimits.NoHeroes }));
        Assert.Throws<ArgumentException>(() => TargetCaster.With(
            TargetCaster.Cast(TargetCaster.Drag, AbilityTargeting.EnemyUnit, AbilityTargetLimits.NoHeroes | AbilityTargetLimits.NoHqs)));
        Assert.Throws<ArgumentException>(() => TargetCaster.With(
            TargetCaster.Cast(TargetCaster.Halt, AbilityTargeting.EnemyBuilding, AbilityTargetLimits.OnlyOwnSide)));
    }

    private static (Match Match, UnitState Hero, EntityId Enemy) Stage(AbilityRecord cast)
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, definitions: TargetCaster.With(cast));
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Mana, 40)]);
        UnitState hero = match.GetUnit(match.SpawnUnit(SideId.Cyan, TargetCaster.Id, Vector3.Zero));
        // On the line, but out of reach of the caster's own weapon.
        return (match, hero, match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, new Vector3(7.8f, 0f, 0f)));
    }

    private static OrderOutcome Cast(Match match, UnitState hero, int choice) => TestMatches.Order(
        match, hero.Side, MatchOrder.CastAbility(hero.Side, hero.Id, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f), choice: choice));
}
