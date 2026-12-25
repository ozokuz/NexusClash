using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>When the Bot's Hero uses each kind of ability. It knows abilities by what they do, not by Hero, and only by what the Side sees.</summary>
internal sealed partial class BotHeroDirector
{
    private readonly List<EntityId> _travellers = new();
    private float _travelSeconds;

    /// <summary>True for a Unit on its way through a portal, which nobody else may send elsewhere.</summary>
    public bool IsTravelling(EntityId unit) => _travellers.Contains(unit);

    private void UseAbilities(BotWorld w, UnitState unit, HeroState hero, HeroRecord record, BotCombatDirector combat)
    {
        if (!unit.CanAct || unit.Conditions.IsSilenced)
        {
            return;
        }

        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (record.AbilityIn(slot) is not { Kind: not AbilityKind.Passive } ability)
            {
                continue;
            }

            if (w.Match.AreaToSend(w.Side, ability) is AbilityArea flock)
            {
                SendOn(w, unit, slot, ability, flock);
                continue;
            }

            if (hero.CooldownOf(slot) > 0f)
            {
                continue;
            }

            if (ChoiceFor(w, unit, ability, combat) is not int choice)
            {
                continue;
            }

            if (ability.Targeting.NamesTarget() && ability.Targeting != AbilityTargeting.Building)
            {
                if (TargetFor(w, unit, ability, combat) is { IsNone: false } target)
                {
                    Cast(w, unit, slot, target: target, choice: choice);
                }

                continue;
            }

            switch (ability.Effect)
            {
                case OverclockBurst burst when IsEngaged(w, unit) && CountOwnNear(w, unit, burst.Radius, burst.Units) >= w.Tuning.HeroUnitsToSpeedUp:
                case BlockShots block when AreUnderRangedFire(w, unit, block):
                case TemporaryJob job when AreThreatened(w, unit, job):
                case StandAsWall when ShouldStandAsWall(w, unit) && unit.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds:
                case MagnetPull pull when IsWorthPulling(w, unit, pull):
                case AffectUnits affect when AreDying(w, unit, affect) || IsWorthDrivingOff(w, unit, affect) || IsWorthTaunting(w, unit, affect):
                case DrumBeat beat when !hero.IsDrumming && CountStriking(w, unit, beat) >= w.Tuning.HeroUnitsToSpeedUp:
                case CallCombatUnits when ShouldCallFighters(w, unit, combat):
                case BladeFlurry flurry when IsWorthAFlurry(w, unit, flurry):
                case TaxBuildings when IsWorthTaxing(w, unit):
                case ChangeOath or SpendForArmour:
                    Cast(w, unit, slot, choice: choice);
                    break;
                case DeployBuilding when NearestEnemy(unit, w.Tuning.HeroEngageRadius) is Vector3 enemy:
                    DeployTowards(w, unit, slot, ability, enemy);
                    break;
                case PiercingLine line when (choice > 0 || CanSpare(w, line, 1f)) && BestLine(w, unit, line.Length + (line.LengthPerGood * line.MaxGoods), line.Width) is Vector3 through:
                    Cast(w, unit, slot, through, choice: choice);
                    break;
                case BurningLine line when BestLine(w, unit, line.Length, line.Width) is Vector3 along:
                    Cast(w, unit, slot, along, choice: choice);
                    break;
                case BladeFan fan when FanAim(w, unit, fan) is Vector3 middle:
                    Cast(w, unit, slot, middle, choice: choice);
                    break;
                case FlyToPoint flight when DensestSpot(w, unit, ability.CastRange, flight.BlastRadius) is Vector3 crowd:
                    Cast(w, unit, slot, crowd, choice: choice);
                    break;
                case SwingToEdge swing when SwingThroughEnemies(w, unit, ability, swing) is Vector3 edge:
                    Cast(w, unit, slot, edge, choice: choice);
                    break;
                case DamageStorm storm when DensestSpot(w, unit, ability.CastRange, storm.Radius) is Vector3 spot:
                    Cast(w, unit, slot, spot, choice: choice);
                    break;
                case RocketVolley volley when (DensestSpot(w, unit, ability.CastRange, volley.SpreadRadius) ?? NearestDefence(unit, ability.CastRange)) is Vector3 aim:
                    Cast(w, unit, slot, aim, choice: choice);
                    break;
                case RollingBarrel barrel when BarrelAim(w, unit, barrel) is Vector3 target:
                    Cast(w, unit, slot, target, choice: choice);
                    break;
                case LayTrap trap when TrapSpot(w, unit, ability, trap) is Vector3 spot:
                    Cast(w, unit, slot, spot, choice: choice);
                    break;
                case LeaveBody:
                    TryLeaveBody(w, unit, hero, record);
                    break;
                case KickCranks kick when CountToCrank(w, unit.Position, kick.Radius) >= w.Tuning.HeroBuildingsToCrank:
                    Cast(w, unit, slot, choice: choice);
                    break;
                case PortalPair:
                    TryOpenWay(w, unit, hero, record, combat);
                    break;
                case WorkBurst or BraceBuilding or CallBuilders or ExtraNeighbours when BuildingToHelp(w, unit, ability, ability.CastRange) is BuildingState building:
                    Cast(w, unit, slot, target: building.Id, choice: choice);
                    break;
            }
        }
    }

    private static bool Cast(BotWorld w, UnitState unit, AbilitySlot slot, Vector3 point = default, EntityId target = default, int choice = 0) =>
        w.Submit(MatchOrder.CastAbility(w.Side, unit.Id, slot, point, target, choice)).Applied;

    private static void PackUp(BotWorld w, UnitState unit, HeroRecord record)
    {
        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (record.AbilityIn(slot)?.Effect is StandAsWall)
            {
                Cast(w, unit, slot);
            }
        }
    }

    // --- Fighting -----------------------------------------------------------------------------

    private bool IsEngaged(BotWorld w, UnitState unit) => NearestEnemy(unit, w.Tuning.HeroEngageRadius) != null;

    /// <summary>Where the nearest enemy that fights stands, a Unit or a defensive building; null with none within <paramref name="radius"/>.</summary>
    private Vector3? NearestEnemy(UnitState unit, float radius)
    {
        Vector3? nearest = null;
        float best = radius;
        foreach (UnitState enemy in _enemies)
        {
            if (BotWorld.HorizontalDistance(enemy.Position, unit.Position) is float distance && distance <= best)
            {
                (nearest, best) = (enemy.Position, distance);
            }
        }

        foreach (BuildingState enemy in _enemyBuildings)
        {
            if (BotWorld.HorizontalDistance(enemy.Position, unit.Position) is float distance && distance <= best)
            {
                (nearest, best) = (enemy.Position, distance);
            }
        }

        return nearest;
    }

    /// <summary>True while enemies shoot from near the Hero and there are own Units beside it to shield.</summary>
    private bool ShouldStandAsWall(BotWorld w, UnitState unit) =>
        CountOwnNear(w, unit, w.Tuning.HeroLeashRadius) >= w.Tuning.HeroUnitsToHelp && IsShotAtFrom(w, unit.Position, w.Tuning.HeroEngageRadius);

    private bool AreUnderRangedFire(BotWorld w, UnitState unit, BlockShots block)
    {
        int near = 0;
        bool isHit = false;
        foreach (UnitState other in w.Units)
        {
            if (IsNear(unit, other, block.Radius) && block.Units.Contains(other.Definition))
            {
                near++;
                isHit |= other.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds;
            }
        }

        return near >= w.Tuning.HeroUnitsToHelp && isHit && IsShotAtFrom(w, unit.Position, w.Tuning.HeroEngageRadius + block.Radius);
    }

    private bool AreThreatened(BotWorld w, UnitState unit, TemporaryJob job)
    {
        int near = 0;
        bool isThreatened = false;
        foreach (UnitState other in w.Units)
        {
            if (IsNear(unit, other, job.Radius) && other.Definition == job.From)
            {
                near++;
                isThreatened |= CountEnemiesNear(other.Position, job.Radius) > 0;
            }
        }

        return near >= w.Tuning.HeroUnitsToHelp && isThreatened;
    }

    /// <summary>True when enough enemies stand together near the Hero, or one near own Units turns away from it.</summary>
    private bool IsWorthPulling(BotWorld w, UnitState unit, MagnetPull pull)
    {
        if (CountEnemiesNear(unit.Position, pull.Radius) >= w.Tuning.HeroClusterSize)
        {
            return true;
        }

        return CountOwnNear(w, unit, pull.Radius) >= w.Tuning.HeroUnitsToHelp && _enemies.Exists(enemy =>
            enemy.Mover.IsMoving && BotWorld.HorizontalDistance(enemy.Position, unit.Position) is float distance
            && distance <= pull.Radius && distance > 2f && IsTurnedAway(enemy, unit.Position));
    }

    private static bool IsTurnedAway(UnitState enemy, Vector3 from)
    {
        Vector3 away = enemy.Position - from;
        float ahead = ((float)SimMath.Sin(enemy.Yaw) * away.X) + ((float)SimMath.Cos(enemy.Yaw) * away.Z);
        return ahead > 0.7f * BotWorld.HorizontalDistance(enemy.Position, from);
    }

    /// <summary>Puts the building up between the Hero and <paramref name="enemy"/>, at the first of a few spots with room.</summary>
    private static void DeployTowards(BotWorld w, UnitState unit, AbilitySlot slot, AbilityRecord ability, Vector3 enemy)
    {
        Vector3 toEnemy = enemy - unit.Position;
        float angle = BotWorld.Atan2(toEnemy.Z, toEnemy.X);
        float reach = SimMath.Clamp(BotWorld.HorizontalDistance(enemy, unit.Position) * 0.5f, 2f, ability.CastRange);
        for (int step = 0; step < 5; step++)
        {
            if (Cast(w, unit, slot, BotWorld.OnRing(unit.Position, BotWorld.GetAlternatingRingAngle(angle, step, 12), reach)))
            {
                return;
            }
        }
    }

    /// <summary>The enemy to aim a line at so that it goes through the most, two at least; null when none does.</summary>
    private Vector3? BestLine(BotWorld w, UnitState unit, float length, float width)
    {
        Vector3? best = null;
        int most = w.Tuning.HeroEnemiesOnALine - 1;
        foreach (UnitState aim in _enemies)
        {
            float distance = BotWorld.HorizontalDistance(aim.Position, unit.Position);
            if (distance < 0.1f || distance > length)
            {
                continue;
            }

            Vector3 end = unit.Position + ((aim.Position - unit.Position) * (length / distance));
            int hit = 0;
            foreach (UnitState enemy in _enemies)
            {
                hit += UnitMover.FlatDistanceToSegment(enemy.Position, unit.Position, end) <= (width * 0.5f) + enemy.CollisionRadius ? 1 : 0;
            }

            if (hit > most)
            {
                (best, most) = (aim.Position, hit);
            }
        }

        return best;
    }

    /// <summary>The enemy in reach with the most others within <paramref name="radius"/>; null when that makes no cluster.</summary>
    private Vector3? DensestSpot(BotWorld w, UnitState unit, float reach, float radius)
    {
        Vector3? best = null;
        int most = w.Tuning.HeroClusterSize - 1;
        foreach (UnitState enemy in _enemies)
        {
            if (BotWorld.HorizontalDistance(enemy.Position, unit.Position) <= reach && CountEnemiesNear(enemy.Position, radius) is int count && count > most)
            {
                (best, most) = (enemy.Position, count);
            }
        }

        return best;
    }

    // --- Portals ------------------------------------------------------------------------------

    /// <summary>
    /// Opens a way for the Units around the Hero and sends them through: back towards the HQ when they or
    /// the Hero are badly hurt under fire, else on towards the attack group's target while it is far off.
    /// </summary>
    private void TryOpenWay(BotWorld w, UnitState unit, HeroState hero, HeroRecord record, BotCombatDirector combat)
    {
        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if (record.AbilityIn(slot) is not { Effect: PortalPair } ability || hero.CooldownOf(slot) > 0f)
            {
                continue;
            }

            if (IsEngaged(w, unit))
            {
                List<EntityId> hurt = OwnFightersAround(w, unit, other => other.Hp < other.MaxHp * w.Tuning.HeroRetreatHpShare);
                if (_isRetreating || hurt.Count >= w.Tuning.HeroUnitsToHelp)
                {
                    SendThrough(w, unit, slot, ability.CastRange, w.GetHqRallyPoint(w.RequiredHq), hurt, withHero: _isRetreating);
                }
            }
            else if (combat.WaveDestination is Vector3 destination && !_isRetreating)
            {
                List<EntityId> wave = OwnFightersAround(w, unit, other => combat.IsInAttackGroup(other.Id));
                if (wave.Count >= w.Tuning.HeroUnitsToHelp)
                {
                    SendThrough(w, unit, slot, ability.CastRange, destination, wave, withHero: true);
                }
            }

            return;
        }
    }

    private void SendThrough(BotWorld w, UnitState unit, AbilitySlot slot, float range, Vector3 goal, List<EntityId> units, bool withHero)
    {
        // Only where it saves a real walk, and lands short of the goal.
        float distance = BotWorld.HorizontalDistance(unit.Position, goal);
        float reach = range - 1f;
        if (distance < reach + w.Tuning.HeroEngageRadius)
        {
            return;
        }

        Vector3 exit = unit.Position + ((goal - unit.Position) * (reach / distance));
        if (!w.Match.TrySampleNavMesh(exit, 1.5f, out exit) || w.Hq is not BuildingState hq || float.IsInfinity(w.FromHq(hq, exit))
            || !Cast(w, unit, slot, exit))
        {
            return;
        }

        if (withHero)
        {
            units.Add(unit.Id);
        }

        // The near mouth is where the Hero stands.
        if (units.Count > 0 && w.Move(units, unit.Position, 0.1f).Applied)
        {
            _travellers.Clear();
            _travellers.AddRange(units);
            _travelSeconds = w.Tuning.HeroTravelMaxSeconds;
        }
    }

    /// <summary>Lets the Units go that came out of the portal, stopped or took too long.</summary>
    private void ForgetTravellers(BotWorld w, float deltaTime)
    {
        _travelSeconds -= deltaTime;
        _travellers.RemoveAll(id => _travelSeconds <= 0f || w.Unit(id) is not { IsAlive: true, Mover.IsMoving: true });
    }

    private static List<EntityId> OwnFightersAround(BotWorld w, UnitState unit, Predicate<UnitState> fits)
    {
        List<EntityId> around = [];
        foreach (UnitState other in w.Units)
        {
            if (IsNear(unit, other, w.Tuning.HeroTravellerRadius) && w.IsFighter(other) && fits(other))
            {
                around.Add(other.Id);
            }
        }

        return around;
    }

    // --- Buildings ----------------------------------------------------------------------------

    /// <summary>A building near the HQ the Hero could help but is too far from; null when there is none or its ability isn't ready.</summary>
    private BuildingState? BuildingToVisit(BotWorld w, UnitState unit, HeroRecord record)
    {
        AbilityRecord? ability = record.AbilityIn(AbilitySlot.Support);
        return ability != null && unit.Hero is HeroState hero && hero.CooldownOf(AbilitySlot.Support) <= 0f
            && (ability.Effect is KickCranks kick ? BuildingToCrankAround(w, unit, kick.Radius) : BuildingToHelp(w, unit, ability, float.PositiveInfinity)) is BuildingState building
            && BotWorld.HorizontalDistance(building.Position, w.RequiredHq.Position) <= w.Tuning.HqDefenseRadius
            ? building
            : null;
    }

    /// <summary>The nearest own building within <paramref name="reach"/> that <paramref name="ability"/> would do some good now.</summary>
    private BuildingState? BuildingToHelp(BotWorld w, UnitState unit, AbilityRecord ability, float reach)
    {
        BuildingState? nearest = null;
        float best = reach;
        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsAlive || building.IsDeconstructing || building.Conditions.IsTemporary)
            {
                continue;
            }

            bool helps = ability.Effect switch
            {
                WorkBurst => IsWorking(w, building) && building.Conditions is { IsBursting: false, IsResting: false },
                ExtraNeighbours => GainsFromNeighbours(w, building),
                BraceBuilding => building.SecondsSinceLastDamage <= w.Tuning.HeroUnderFireSeconds && building.Hp < building.MaxHp * w.Tuning.HeroHurtBuildingShare,
                CallBuilders call => NeedsBuilders(w, building)
                    && CountBuildersNear(w, unit, call.Radius) >= w.Tuning.HeroUnitsToHelp
                    && CountEnemiesNear(building.Position, w.Tuning.HeroEngageRadius) == 0,
                _ => false,
            };
            float distance = Match.DistanceToEdge(building, unit.Position);
            if (helps && distance <= best && (nearest == null || distance < best))
            {
                (nearest, best) = (building, distance);
            }
        }

        return nearest;
    }

    /// <summary>True for a building that is making fighters or a Good right now.</summary>
    private static bool IsWorking(BotWorld w, BuildingState building) =>
        building.IsOperational && w.IsFactory(building)
        && (building.ProductionBuilding is ProductionBuildingState { HasActiveBuild: true, IsPaused: false }
            || building.AutomaticFactory is AutomaticFactoryState { IsProducing: true, IsPaused: false });

    private static bool NeedsBuilders(BotWorld w, BuildingState building) => building.IsUnderConstruction
        ? building.ConstructionProgress < 1f - w.Tuning.HeroSiteWorkLeft
        : building.Hp < building.MaxHp * w.Tuning.HeroHurtBuildingShare;

    // --- Counting -----------------------------------------------------------------------------

    private static int CountBuildersNear(BotWorld w, UnitState unit, float radius)
    {
        int count = 0;
        foreach (UnitState other in w.Units)
        {
            count += other.Builder != null && IsNear(unit, other, radius) ? 1 : 0;
        }

        return count;
    }

    /// <summary>The own Units near the Hero that are one of <paramref name="kinds"/>, or that fight when none are given.</summary>
    private static int CountOwnNear(BotWorld w, UnitState unit, float radius, ValueList<DefinitionId>? kinds = null)
    {
        int count = 0;
        foreach (UnitState other in w.Units)
        {
            count += IsNear(unit, other, radius) && (kinds == null ? other.PicksTargets : kinds.Contains(other.Definition)) ? 1 : 0;
        }

        return count;
    }

    /// <summary>True while an enemy that shoots, a Unit or a defence building, stands within <paramref name="radius"/> of <paramref name="point"/>.</summary>
    private bool IsShotAtFrom(BotWorld w, Vector3 point, float radius) =>
        _enemies.Exists(enemy => enemy.Weapon is { IsRanged: true } && BotWorld.HorizontalDistance(enemy.Position, point) <= radius)
        || _enemyBuildings.Exists(building => building.IsOperational && w.Match.Definitions.GetBuilding(building.Definition).WeaponDamage > 0
            && BotWorld.HorizontalDistance(building.Position, point) <= radius);

    private int CountEnemiesNear(Vector3 point, float radius)
    {
        int count = 0;
        foreach (UnitState enemy in _enemies)
        {
            count += BotWorld.HorizontalDistance(enemy.Position, point) <= radius ? 1 : 0;
        }

        return count;
    }

    private static bool IsNear(UnitState unit, UnitState other, float radius) =>
        other != unit && other.IsAlive && BotWorld.HorizontalDistance(unit.Position, other.Position) <= radius;
}
