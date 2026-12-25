using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Whom the Bot's Hero challenges, and when it keeps the Units around it from dying.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>
    /// In a fight beside own fighters, the enemy in reach that deals the most damage, as those are spared it; the sturdier of
    /// two alike. None that is in a challenge already.
    /// </summary>
    private EntityId UnitToChallenge(BotWorld w, UnitState unit, AbilityRecord ability)
    {
        if (CountOwnNear(w, unit, w.Tuning.HeroEngageRadius) == 0)
        {
            return EntityId.None;
        }

        UnitState? worst = null;
        foreach (UnitState enemy in _enemies)
        {
            if (IsNear(unit, enemy, ability.CastRange) && enemy.Conditions.Opponent.IsNone && (worst == null || IsWorse(enemy, worst)))
            {
                worst = enemy;
            }
        }

        return worst?.Id ?? EntityId.None;
    }

    private static bool IsWorse(UnitState enemy, UnitState than)
    {
        float damage = DamagePerSecond(enemy);
        float other = DamagePerSecond(than);
        return damage > other || (damage == other && enemy.Hp > than.Hp);
    }

    private static float DamagePerSecond(UnitState unit) => unit.Weapon is { ShotInterval: > 0f } weapon ? weapon.DamagePerShot / weapon.ShotInterval : 0f;

    /// <summary>True when <paramref name="affect"/> keeps Units from dying, and enough of those it reaches are badly hurt and under attack; the Hero is one.</summary>
    private static bool AreDying(BotWorld w, UnitState unit, AffectUnits affect)
    {
        bool saves = false;
        foreach (UnitCondition condition in affect.Conditions)
        {
            saves |= condition.Kind == UnitConditionKind.Undying;
        }

        if (!saves)
        {
            return false;
        }

        int dying = 0;
        foreach (UnitState other in w.Units)
        {
            dying += (other == unit || IsNear(unit, other, affect.Radius)) && affect.Units.Contains(other.Definition)
                && other.Hp < other.MaxHp * w.Tuning.HeroRetreatHpShare && other.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds ? 1 : 0;
        }

        return dying >= w.Tuning.HeroUnitsToHelp;
    }
}
