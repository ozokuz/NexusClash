using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>What the Bot's Hero sticks bombs to and rolls barrels at, and the enemy Construction sites it goes to take apart.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>The enemy in reach without a bomb on it on which <paramref name="bomb"/> does the most damage now, with those beside it; none when there is none.</summary>
    private EntityId UnitToBomb(BotWorld w, UnitState unit, AbilityRecord ability, StickyBomb bomb)
    {
        UnitState? best = null;
        int most = 0;
        foreach (UnitState enemy in _enemies)
        {
            if (!IsNear(unit, enemy, ability.CastRange) || IsBombed(w, enemy.Id))
            {
                continue;
            }

            int damage = SimMath.Min(bomb.Damage, enemy.Hp);
            foreach (UnitState other in _enemies)
            {
                damage += IsNear(enemy, other, bomb.BlastRadius) ? SimMath.Min(bomb.NearDamage, other.Hp) : 0;
            }

            if (damage > most)
            {
                (best, most) = (enemy, damage);
            }
        }

        return best?.Id ?? EntityId.None;
    }

    private static bool IsBombed(BotWorld w, EntityId unit)
    {
        foreach (AbilityArea area in w.Match.AbilityAreas)
        {
            if (area.Carrier == unit)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where to roll <paramref name="barrel"/>: at a crowd, else at the nearest defence building; null without one, or with something else in the way.</summary>
    private Vector3? BarrelAim(BotWorld w, UnitState unit, RollingBarrel barrel)
    {
        if (DensestSpot(w, unit, barrel.Length, barrel.BlastRadius) is Vector3 crowd
            && BotWorld.HorizontalDistance(w.Match.EndOfBarrelWay(unit.Position, crowd, barrel.Radius), crowd) <= barrel.BlastRadius)
        {
            return crowd;
        }

        if (NearestDefence(unit, barrel.Length) is not Vector3 defence)
        {
            return null;
        }

        Vector3 end = w.Match.EndOfBarrelWay(unit.Position, defence, barrel.Radius);
        return _enemyBuildings.Exists(building => Match.DistanceToEdge(building, end) <= barrel.BlastRadius) ? defence : null;
    }

    /// <summary>
    /// Keeps the Hero at the enemy Construction site it takes apart, or sends it to one nearby while its ability for that is ready.
    /// False when there is none, while enemies that fight are near or the HQ is threatened, and in the last push.
    /// </summary>
    private bool SeekSite(BotWorld w, UnitState unit, HeroState hero, HeroRecord record, BotCombatDirector combat)
    {
        if (record.SlotOf<StripSite>() is not AbilitySlot slot || combat.IsLastPush || !combat.HqThreat.IsNone || IsEngaged(w, unit))
        {
            return false;
        }

        if (hero.IsStripping)
        {
            return true;
        }

        if (hero.CooldownOf(slot) > 0f || NearestEnemyBuilding(w, unit, record.AbilityIn(slot)!, w.Tuning.HeroEngageRadius) is not BuildingState site)
        {
            return false;
        }

        WalkTo(w, unit, Match.ClosestEdgePoint(site.Position, site.Footprint, unit.Position), w.Tuning.HeroFollowStoppingDistance);
        return true;
    }
}
