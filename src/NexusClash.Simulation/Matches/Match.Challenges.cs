using System.Collections.Generic;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Challenges (<see cref="ChallengeUnit"/>), in which two Units can only attack each other, and what a Hero earns by the
/// enemies it defeats itself (<see cref="DefeatReward"/>). A challenge is a condition on both Units, and holds only while each
/// names the other: when one dies, goes inside or is challenged by someone else, the other is free at once.
/// </summary>
public sealed partial class Match
{
    /// <summary>The only Unit <paramref name="unit"/> may attack now; none when it may attack any.</summary>
    internal EntityId OpponentOf(UnitState unit)
    {
        EntityId opponent = unit.Conditions.Opponent;
        return !opponent.IsNone && _unitsById.TryGetValue(opponent, out UnitState? other) && other.IsAlive && other.Conditions.Opponent == unit.Id
            ? opponent
            : EntityId.None;
    }

    /// <summary>False while a challenge or the ring of a Map event keeps <paramref name="unit"/> from attacking <paramref name="target"/>.</summary>
    private bool MayAttack(UnitState unit, EntityId target) =>
        OpponentOf(unit) is var opponent && (opponent.IsNone || opponent == target) && MayHarm(unit.Id, null, _unitsById.GetValueOrDefault(target));

    private void Challenge(UnitState hero, UnitState unit, float seconds)
    {
        hero.Conditions.Challenge(unit.Id, seconds);
        unit.Conditions.Challenge(hero.Id, seconds);
        TurnToOpponent(hero, unit.Id);
        TurnToOpponent(unit, hero.Id);
    }

    /// <summary>A Unit that attacks someone else, or is on its way to, goes for its opponent instead.</summary>
    private void TurnToOpponent(UnitState unit, EntityId opponent)
    {
        if (unit.Weapon is not WeaponState weapon)
        {
            return;
        }

        weapon.DropCharge();
        if (weapon is { Order: CombatOrder.Attacking, Target.IsLive: true } && weapon.Target.Id != opponent)
        {
            weapon.Target = CombatTarget.Live(opponent);
            unit.RepathCooldown = 0f;
        }
    }

    /// <summary>Drops a challenge whose other Unit no longer takes part.</summary>
    private void TickChallenge(UnitState unit)
    {
        if (!unit.Conditions.Opponent.IsNone && OpponentOf(unit).IsNone)
        {
            unit.Conditions.EndChallenge();
        }
    }

    /// <summary><paramref name="source"/> just defeated <paramref name="unit"/>: a Hero that earns something by that is paid.</summary>
    private void RewardDefeat(EntityId source, UnitState unit)
    {
        if (!_unitsById.TryGetValue(source, out UnitState? hero) || hero.Hero == null || AreAllies(hero.Side, unit.Side)
            || HeroRecordOf(hero).EffectOf<DefeatReward>() is not DefeatReward reward)
        {
            return;
        }

        int amount = unit.Hero != null ? reward.ForHero : unit.IsCombatUnit ? reward.ForCombatUnit : reward.ForOtherUnit;
        Goods.Deposit(hero.Side, GoodsContext.SideWide, reward.Good, amount);
    }
}
