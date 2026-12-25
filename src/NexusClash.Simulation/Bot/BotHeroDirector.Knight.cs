using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Whom the Bot's Hero flies at, and when it draws the enemies to itself.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>
    /// Beside own fighters, the enemy in reach that deals the most damage, as it can't while it is stunned; the sturdier of two alike.
    /// None that is stunned already or that the Hero can't get to.
    /// </summary>
    private EntityId UnitToFlyAt(BotWorld w, UnitState unit, AbilityRecord ability)
    {
        if (CountOwnNear(w, unit, w.Tuning.HeroEngageRadius) == 0)
        {
            return EntityId.None;
        }

        UnitState? worst = null;
        foreach (UnitState enemy in _enemies)
        {
            if (IsNear(unit, enemy, ability.CastRange) && !enemy.Conditions.IsStunned && (worst == null || IsWorse(enemy, worst)) && w.Match.CanFlyAt(unit, enemy))
            {
                worst = enemy;
            }
        }

        return worst?.Id ?? EntityId.None;
    }

    /// <summary>True when <paramref name="affect"/> makes enemies attack the Hero, a cluster of them is in reach, and own Units beside it are spared by that.</summary>
    private bool IsWorthTaunting(BotWorld w, UnitState unit, AffectUnits affect) =>
        affect.Conditions.Any(static condition => condition.Kind == UnitConditionKind.Taunting)
        && CountEnemiesNear(unit.Position, affect.Radius) >= w.Tuning.HeroClusterSize
        && CountOwnNear(w, unit, w.Tuning.HeroEngageRadius) >= w.Tuning.HeroUnitsToHelp;
}
