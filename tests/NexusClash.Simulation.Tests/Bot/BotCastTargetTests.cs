using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What the Bot's Hero casts on when the ability names a Unit or an enemy building, and which choice it makes.</summary>
public sealed class BotCastTargetTests
{
    private static readonly Vector3 _hero = new(-22f, 0f, -22f);
    private static readonly DefinitionId _factory = new("metal_factory");

    [Fact]
    public void ItHelpsItsSturdiestFighterInAFightOnly()
    {
        Match match = Stage(TargetCaster.Cast(TargetCaster.Haste, AbilityTargeting.FriendlyUnit, AbilityTargetLimits.NoHeroes));
        EntityId hurt = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _hero + new Vector3(2f, 0f, 0f));
        EntityId whole = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, _hero + new Vector3(2f, 0f, 2f));
        TestDamage.Deal(match, hurt, 20);
        Assert.Empty(CastsOf(match));

        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _hero + new Vector3(7f, 0f, 0f));

        Assert.Equal(whole, CastsOf(match)[0].Target);
    }

    [Fact]
    public void ItCastsOnAnEnemyFighterThatIsNoHero()
    {
        Match match = Stage(TargetCaster.Cast(TargetCaster.Drag, AbilityTargeting.EnemyUnit, AbilityTargetLimits.NoHeroes));
        match.SpawnUnit(SideId.Orange, ShippedHeroes.Bulwark, _hero + new Vector3(5f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, _hero + new Vector3(5f, 0f, 2f));
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _hero + new Vector3(5f, 0f, -2f));

        Assert.Equal(robot, CastsOf(match)[0].Target);
    }

    [Fact]
    public void ItCastsOnTheNearestEnemyBuildingTheAbilityTakes()
    {
        Match match = Stage(TargetCaster.Cast(TargetCaster.Halt, AbilityTargeting.EnemyBuilding, AbilityTargetLimits.OnlyGoodsFactories));
        match.AddBuilding(SideId.Orange, new DefinitionId("wood_station"), _hero + new Vector3(0f, 0f, 5f));
        EntityId factory = match.AddBuilding(SideId.Orange, _factory, _hero + new Vector3(7f, 0f, 0f));

        Assert.Equal(factory, CastsOf(match)[0].Target);
    }

    [Theory]
    [InlineData(100, 3)]
    [InlineData(20, 2)]
    [InlineData(0, 0)] // Too little for any: it keeps what it has.
    public void ItSpendsAsLargeAShareAsItsStockpileAllows(int mana, int choice)
    {
        Match match = Stage(TargetCaster.Cast(
            new PiercingLine(1f, 20, 8f, ShippedGoods.Mana, 12, 3f, 0f), AbilityTargeting.Direction) with
        { Choices = [0.25f, 0.5f, 1f] }, ShippedElarans.Id);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(ShippedGoods.Mana, mana)]);
        match.SpawnUnit(SideId.Orange, ShippedElarans.Guard, _hero + new Vector3(4f, 0f, 0f));
        match.SpawnUnit(SideId.Orange, ShippedElarans.Guard, _hero + new Vector3(5.5f, 0f, 0f));

        Assert.Equal(choice, OrdersOf(match).Select(order => order.Choice).FirstOrDefault());
    }

    private static Match Stage(AbilityRecord cast, DefinitionId? faction = null)
    {
        Match match = TestHeroes.Match(faction ?? TestHeroes.Clankers, definitions: TargetCaster.With(cast));
        match.SpawnUnit(SideId.Cyan, TargetCaster.Id, _hero);
        return match;
    }

    private static List<AbilityCast> CastsOf(Match match) =>
        [.. Play(match).SelectMany(result => result.Events).OfType<AbilityCast>().Where(cast => cast.Ability.Value == "test_cast")];

    private static List<MatchOrder> OrdersOf(Match match) =>
        [.. Play(match).SelectMany(result => result.Applied).Select(applied => applied.Order)
            .Where(order => order.Kind == MatchOrderKind.CastAbility && order.Slot == AbilitySlot.FirstCombat)];

    /// <summary>Two seconds in which a Bot plays Cyan.</summary>
    private static List<TickResult> Play(Match match)
    {
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        return [.. Enumerable.Range(0, 2 * TickRate.TicksPerSecond).Select(_ => runner.Step())];
    }
}
