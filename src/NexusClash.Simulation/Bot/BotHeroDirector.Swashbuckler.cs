using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot's Hero swings on its rope, when it cuts at everyone near it, and which enemy buildings it goes to break.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>How many ways round the straight one home it looks for something to swing to, and how far apart those are, as parts of a circle.</summary>
    private const int WaysHome = 5;
    private const int WaysInACircle = 24;

    /// <summary>What holds the rope on a way through the most enemies, two at least; null when there is nothing there or no such way.</summary>
    private Vector3? SwingThroughEnemies(BotWorld w, UnitState unit, AbilityRecord ability, SwingToEdge swing)
    {
        Vector3? best = null;
        int most = w.Tuning.HeroEnemiesOnALine - 1;
        foreach (UnitState aim in _enemies)
        {
            float distance = BotWorld.HorizontalDistance(aim.Position, unit.Position);
            if (distance < 0.1f || distance > ability.CastRange)
            {
                continue;
            }

            Vector3 way = (aim.Position - unit.Position) / distance;
            for (float reach = ability.CastRange - 0.1f; reach >= distance && CountKicked(unit, unit.Position + (way * reach), swing) > most; reach -= swing.EdgeReach)
            {
                Vector3 point = unit.Position + (way * reach);
                if (IsGoodToSwingTo(w, unit, swing, point))
                {
                    (best, most) = (point, CountKicked(unit, point, swing));
                    break;
                }
            }
        }

        return best;
    }

    private int CountKicked(UnitState unit, Vector3 end, SwingToEdge swing)
    {
        int hit = 0;
        foreach (UnitState enemy in _enemies)
        {
            hit += UnitMover.FlatDistanceToSegment(enemy.Position, unit.Position, end) <= swing.PathRadius + enemy.CollisionRadius ? 1 : 0;
        }

        return hit;
    }

    /// <summary>True when the rope holds at <paramref name="point"/> and there is a way from there to the HQ.</summary>
    private static bool IsGoodToSwingTo(BotWorld w, UnitState unit, SwingToEdge swing, Vector3 point) =>
        w.Match.HoldsRope(unit, swing, point) && w.Match.TrySampleNavMesh(point, 1.5f, out Vector3 ground)
        && w.Hq is BuildingState hq && !float.IsInfinity(w.FromHq(hq, ground));

    /// <summary>Under fire on its way home, swings the first part of it: to whatever holds the rope and is at least half its length nearer to home.</summary>
    private void TrySwingHome(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (record.SlotOf<SwingToEdge>() is not AbilitySlot slot || record.AbilityIn(slot) is not { Effect: SwingToEdge swing } ability
            || hero.CooldownOf(slot) > 0f || !unit.CanAct || unit.Conditions.IsSilenced
            || unit.SecondsSinceLastDamage > w.Tuning.HeroUnderFireSeconds || !IsEngaged(w, unit))
        {
            return;
        }

        Vector3 home = w.GetHqRallyPoint(w.RequiredHq);
        float distance = BotWorld.HorizontalDistance(unit.Position, home);
        float straight = BotWorld.Atan2(home.Z - unit.Position.Z, home.X - unit.Position.X);
        for (float reach = SimMath.Min(distance, ability.CastRange - 0.1f); reach >= ability.CastRange * 0.5f; reach -= swing.EdgeReach)
        {
            for (int way = 0; way < WaysHome; way++)
            {
                Vector3 point = BotWorld.OnRing(unit.Position, BotWorld.GetAlternatingRingAngle(straight, way, WaysInACircle), reach);
                if (distance - BotWorld.HorizontalDistance(point, home) >= ability.CastRange * 0.5f
                    && IsGoodToSwingTo(w, unit, swing, point) && Cast(w, unit, slot, point))
                {
                    return;
                }
            }
        }
    }

    /// <summary>True with two enemies in reach of the blades, or one that they would finish.</summary>
    private bool IsWorthAFlurry(BotWorld w, UnitState unit, BladeFlurry flurry) =>
        CountEnemiesNear(unit.Position, flurry.Radius) >= w.Tuning.HeroEnemiesOnALine
        || _enemies.Exists(enemy => IsNear(unit, enemy, flurry.Radius) && enemy.Hp <= flurry.Damage + flurry.WeakestDamage);

    /// <summary>
    /// The working enemy building within <paramref name="reach"/> to break: a defence building first, then one that makes something, the
    /// nearest of those. None while enemy Units that fight are near, as it takes a while.
    /// </summary>
    private BuildingState? BuildingToBreak(BotWorld w, UnitState unit, AbilityRecord ability, float reach)
    {
        if (CountEnemiesNear(unit.Position, w.Tuning.HeroEngageRadius) > 0)
        {
            return null;
        }

        w.GetVisibleEnemyBuildings(_seenBuildings);
        BuildingState? best = null;
        (int Rank, float Distance) lowest = (int.MaxValue, 0f);
        foreach (BuildingState building in _seenBuildings)
        {
            (int Rank, float Distance) rank = (w.IsDefensive(building) ? 0 : w.IsFactory(building) ? 1 : 2, Match.DistanceToEdge(building, unit.Position));
            if (building.IsOperational && !building.Conditions.IsBraced && rank.Distance <= reach && rank.CompareTo(lowest) < 0
                && w.Match.Definitions.Allows(ability.TargetLimits, building.Definition, building.IsUnderConstruction))
            {
                (best, lowest) = (building, rank);
            }
        }

        return best;
    }

    /// <summary>
    /// Keeps the Hero at the enemy building it breaks, or sends it to one nearby while its ability for that is ready. False when there
    /// is none, while the HQ is threatened and in the last push.
    /// </summary>
    private bool SeekBuildingToBreak(BotWorld w, UnitState unit, HeroState hero, HeroRecord record, BotCombatDirector combat)
    {
        if (record.SlotOf<GutBuilding>() is not AbilitySlot slot || combat.IsLastPush || !combat.HqThreat.IsNone)
        {
            return false;
        }

        if (hero.IsStripping)
        {
            return true;
        }

        if (hero.CooldownOf(slot) > 0f || BuildingToBreak(w, unit, record.AbilityIn(slot)!, w.Tuning.HeroEngageRadius) is not BuildingState building)
        {
            return false;
        }

        WalkTo(w, unit, Match.ClosestEdgePoint(building.Position, building.Footprint, unit.Position), w.Tuning.HeroFollowStoppingDistance);
        return true;
    }
}
