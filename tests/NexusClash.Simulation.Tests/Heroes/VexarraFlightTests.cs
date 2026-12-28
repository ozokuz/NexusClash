using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>Nothing hits Vexarra while she flies by Take Wing: whatever an enemy Hero or fighter throws at her does nothing to her at all.</summary>
public sealed class VexarraFlightTests
{
    /// <summary>What enemy Heroes have for one enemy Unit or for those around them, and what they are told while she is in the air.</summary>
    public static TheoryData<string, string, AbilitySlot, OrderRejection> EnemyCasts => new()
    {
        { ShippedGorrakai.Id.Value, ShippedHeroes.Ursha.Value, AbilitySlot.FirstCombat, OrderRejection.TargetInFlight },
        { ShippedSnaggletooths.Id.Value, ShippedHeroes.Fizz.Value, AbilitySlot.FirstCombat, OrderRejection.TargetInFlight },
        { ShippedCombhold.Id.Value, ShippedHeroes.Bumble.Value, AbilitySlot.FirstCombat, OrderRejection.TargetInFlight },
        { ShippedCombhold.Id.Value, ShippedHeroes.Amberlyn.Value, AbilitySlot.SecondCombat, OrderRejection.TargetInFlight },
        { ShippedGorrakai.Id.Value, ShippedHeroes.Skarn.Value, AbilitySlot.SecondCombat, OrderRejection.NothingToAffect },
        { ShippedBlackquill.Id.Value, ShippedHeroes.JackdawFinch.Value, AbilitySlot.SecondCombat, OrderRejection.NothingToAffect },
        { ShippedBlackquill.Id.Value, ShippedHeroes.Corvina.Value, AbilitySlot.FirstCombat, OrderRejection.None },
        { ShippedBlackquill.Id.Value, ShippedHeroes.Corvina.Value, AbilitySlot.SecondCombat, OrderRejection.None },
    };

    /// <summary>Vexarra just took off over an enemy at the origin of the way, with Goods to steal.</summary>
    private static Match InFlight(DefinitionId faction, DefinitionId enemy, out UnitState vexarra, out EntityId below)
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, faction);
        vexarra = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Vexarra, 0f));
        below = CinderhoardStage.Unit(match, enemy, 1f, 1f, SideId.Orange);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 20));
        TestHeroes.MustCast(match, vexarra.Id, AbilitySlot.SecondCombat, new Vector3(12f, 0f, 0f));
        return match;
    }

    private static void AssertUntouched(Match match, UnitState vexarra, IEnumerable<TickEvent> events)
    {
        Assert.True(vexarra.Forced.IsLeap);
        Assert.Equal(vexarra.MaxHp, vexarra.Hp);
        Assert.Equal(20, CinderhoardStage.Goods(match).Wood);
        Assert.Equal(UnitConditionFlags.Leaping | UnitConditionFlags.Aloft, Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(seen => seen.Id == vexarra.Id).Conditions);
        Assert.DoesNotContain(events, happened => happened is EntityDamaged damaged && damaged.Target == vexarra.Id);
    }

    [Theory]
    [MemberData(nameof(EnemyCasts))]
    public void NoAbilityOfAnEnemyHeroReachesHerInTheAir(string faction, string hero, AbilitySlot slot, OrderRejection answer)
    {
        Match match = InFlight(new DefinitionId(faction), new DefinitionId(hero), out UnitState vexarra, out EntityId enemy);

        EntityId target = ShippedDefinitions.Ability(new DefinitionId(hero), slot).Targeting.NamesTarget() ? vexarra.Id : EntityId.None;
        Assert.Equal(answer, TestHeroes.Cast(match, enemy, slot, vexarra.Position, target).Rejection);

        AssertUntouched(match, vexarra, CinderhoardStage.Events(match, 0.3f));
    }

    [Fact]
    public void EnemiesDontShootAtHerInTheAirAndLoseTheirAttackOnHer()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, ShippedBlackquill.Id);
        UnitState vexarra = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Vexarra, 0f));
        UnitState shooter = match.GetUnit(CinderhoardStage.Unit(match, ShippedHeroes.Corvina, 1f, 1f, SideId.Orange));
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [shooter.Id], vexarra.Id)).Succeeded);
        TestHeroes.MustCast(match, vexarra.Id, AbilitySlot.SecondCombat, new Vector3(12f, 0f, 0f));

        List<TickEvent> events = CinderhoardStage.Events(match, 0.3f);

        Assert.True(vexarra.Forced.IsLeap);
        Assert.DoesNotContain(events, happened => happened is ShotFired shot && shot.Target == vexarra.Id);
        Assert.Equal((CombatOrder.Idle, EntityId.None), (shooter.Weapon!.Order, shooter.Weapon.Target.Id));
        Assert.Equal(OrderRejection.TargetInFlight, TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [shooter.Id], vexarra.Id)).Rejection);
    }
}
