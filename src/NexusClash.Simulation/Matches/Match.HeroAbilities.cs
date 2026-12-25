using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Order that casts a Hero's ability (ADR 0020), and what each kind of effect does at that
/// moment. A cast leaves the Hero's current Order alone, except where an effect says otherwise. The
/// Hero never walks to its target: one out of range is refused. A cast that would do nothing is
/// refused too, so it costs no cooldown.
/// </summary>
public sealed partial class Match
{
    private OrderOutcome SubmitCastAbility(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = CastAbility(units[0], order.Slot, order.Point, order.Target, order.Choice);
        }

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);
    }

    private OrderRejection CastAbility(UnitState unit, AbilitySlot slot, Vector3 point, EntityId targetId, int choice)
    {
        if (unit.Hero is not HeroState hero
            || Definitions.GetUnit(unit.HeroDefinition).Hero?.AbilityIn(slot) is not { Kind: not AbilityKind.Passive } ability)
        {
            return OrderRejection.NotCastable;
        }

        if (Mode.IsCombatOff && ability.IsForCombat(slot))
        {
            return OrderRejection.CombatIsOff;
        }

        if (!Mode.Allows(ability, slot))
        {
            return OrderRejection.NotCastable;
        }

        if (unit.Conditions.IsStunned || unit.Conditions.IsSilenced)
        {
            return unit.Conditions.IsStunned ? OrderRejection.Stunned : OrderRejection.Silenced;
        }

        AbilityArea? sent = AreaToSend(unit.Side, ability);
        if ((hero.CooldownOf(slot) > 0f && sent == null) || unit.Forced.IsLeap)
        {
            return OrderRejection.AbilityNotReady;
        }

        if (ability.Choices.Count == 0 ? choice != 0 : choice < 1 || choice > ability.Choices.Count)
        {
            return OrderRejection.InvalidChoice;
        }

        float? chosen = choice > 0 ? ability.Choices[choice - 1] : null;

        point.Y = GroundHeightAt(point);
        if (ability.Targeting == AbilityTargeting.Point && !IsInCastRange(ability, UnitMover.FlatDistance(unit.Position, point)))
        {
            return OrderRejection.OutOfCastRange;
        }

        CastTarget target = default;
        if (ability.Targeting.NamesTarget())
        {
            OrderRejection refused = FindCastTarget(unit, ability, targetId, out target);
            if (refused != OrderRejection.None)
            {
                return refused;
            }
        }

        bool turnsOff = ability.Kind == AbilityKind.Active && (hero.IsWall || hero.IsDrumming);
        Rhythm? rhythm = turnsOff ? null : HeroRecordOf(unit).EffectOf<Rhythm>();
        float bonus = rhythm == null ? 0f : hero.BonusOf(slot, rhythm);
        if (bonus > 0f)
        {
            ability = ability with { Effect = ability.Effect.StrongerBy(bonus) };
        }

        OrderRejection rejection = !target.Id.IsNone
            ? CastOn(unit, ability, target, chosen)
            : ability.Targeting == AbilityTargeting.Self ? CastAround(unit, hero, ability, choice) : CastAt(unit, ability, ref point, chosen);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        // A Hero that left its body gets the cooldown with it.
        if ((ability.Kind == AbilityKind.Castable && ability.Effect is not LeaveBody && sent == null) || turnsOff)
        {
            hero.StartCooldown(slot, ability.CooldownSeconds);
        }

        if (rhythm != null)
        {
            hero.NoteCast(slot, bonus, rhythm);
        }

        // Only a line's end and a target show in the event: a storm or a portal shows by itself, to whoever sees it.
        Vector3 at = !target.Id.IsNone ? target.Position : ability.Targeting == AbilityTargeting.Direction ? point : unit.Position;
        _tickEvents.Add(new AbilityCast(_tick, unit.Side, unit.Position, unit.Id, ability.Id, at, target.Id, IsSecret: ability.Effect is LayTrap or SpoilBatch));
        return OrderRejection.None;
    }

    private OrderRejection CastAround(UnitState unit, HeroState hero, AbilityRecord ability, int choice)
    {
        switch (ability.Effect)
        {
            case OverclockBurst burst:
                return ForEachOwnUnitNear(unit, burst.Radius, burst.Units, other => other.Conditions.Overclock(burst, unit.Side));
            case BlockShots block:
                return ForEachOwnUnitNear(unit, block.Radius, block.Units, other => GiveBlock(other, block, unit.Side));
            case TemporaryJob job:
                return ForEachOwnUnitNear(unit, job.Radius, [job.From], other => Muster(other, job));
            case MagnetPull pull:
                return PullEnemies(unit, pull);
            case AffectUnits affect:
                return Affect(unit, affect, unit.Position);
            case KickCranks kick:
                return KickCranksNear(unit, kick);
            case ChangeOath:
                return ChangeSwornOath(unit.Side, choice);
            case CallCombatUnits call:
                return CallFighters(unit, ability.Id, call);
            case SpendForArmour spend:
                return SpendOnArmour(unit, spend, ability.Choices[choice - 1]);
            case BladeFlurry flurry:
                return Flurry(unit, flurry);
            case TaxBuildings tax:
                return CollectTax(unit, tax);
            case PostponeContract postpone:
                return PostponeContractOf(unit.Side, postpone.Seconds);
            case TaxSales tax:
                return TaxSalesFor(unit.Side, tax.PerMille);
            case DrumBeat beat:
                SwitchDrum(unit, hero, beat);
                return OrderRejection.None;
            case StandAsWall wall:
                SwitchWall(unit, hero, wall);
                return OrderRejection.None;
            default:
                return OrderRejection.NotCastable;
        }
    }

    private static void GiveBlock(UnitState unit, BlockShots block, SideId side)
    {
        unit.Conditions.Give(new UnitCondition(UnitConditionKind.BlocksShots, block.Seconds), side);
        unit.Conditions.Give(new UnitCondition(UnitConditionKind.MoveSpeed, block.Seconds, block.MoveFactor), side);
    }

    /// <param name="point">Where it is cast at; for a line, moved to where that ends.</param>
    /// <param name="chosen">What the choice made is worth; null for an ability without one.</param>
    private OrderRejection CastAt(UnitState unit, AbilityRecord ability, ref Vector3 point, float? chosen)
    {
        switch (ability.Effect)
        {
            case DeployBuilding deploy:
                return Deploy(unit.Side, deploy, point);
            case PiercingLine line:
                point = FireLine(unit, line, point, chosen ?? 1f);
                return OrderRejection.None;
            case DamageStorm storm:
                if (!IsExplored(unit.Side, point))
                {
                    return OrderRejection.TargetNotVisible;
                }

                if (AreaToSend(unit.Side, ability) is AbilityArea sent)
                {
                    sent.SendTo(point);
                    return OrderRejection.None;
                }

                AddArea(unit, ability.Id, point, point, storm.Seconds);
                return OrderRejection.None;
            case PortalPair portal:
                return OpenPortals(unit, ability.Id, portal, point);
            case LeapToPoint leap:
                return Leap(unit, leap, point);
            case FlyToPoint flight:
                return FlyTo(unit, flight, point);
            case BladeFan fan:
                point = ThrowBlades(unit, fan, point);
                return OrderRejection.None;
            case SwingToEdge swing:
                return SwingTo(unit, swing, point);
            case BurningLine line:
                point = BreatheFire(unit, ability.Id, line, point);
                return OrderRejection.None;
            case RocketVolley volley:
                return FireRockets(unit, volley, point);
            case RollingBarrel barrel:
                StartBarrel(unit, ability.Id, barrel, ref point);
                return OrderRejection.None;
            case LayTrap trap:
                return LayTrapAt(unit, ability.Id, trap, point);
            case LeaveBody leave:
                return LeaveBodyBehind(unit, leave, point);
            case AffectUnits affect:
                return IsExplored(unit.Side, point) ? Affect(unit, affect, point) : OrderRejection.TargetNotVisible;
            default:
                return OrderRejection.NotCastable;
        }
    }

    /// <summary>Does <paramref name="affect"/> to each of the Side's own <paramref name="kinds"/> near the Hero, in entity-id order.</summary>
    private OrderRejection ForEachOwnUnitNear(UnitState hero, float radius, ValueList<DefinitionId> kinds, System.Action<UnitState> affect)
    {
        bool any = false;
        foreach (UnitState other in _units)
        {
            if (other.Side == hero.Side && IsUnitNear(hero, other, radius, kinds))
            {
                affect(other);
                any = true;
            }
        }

        return any ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    /// <summary>True when <paramref name="other"/> is another live Unit, one of <paramref name="kinds"/>, with its edge within <paramref name="radius"/> of <paramref name="hero"/>.</summary>
    private static bool IsUnitNear(UnitState hero, UnitState other, float radius, ValueList<DefinitionId> kinds) =>
        other != hero && other.IsAlive && kinds.Contains(other.Definition) && UnitEdgeDistance(other, hero.Position) <= radius;

    private bool IsExplored(SideId side, Vector3 point) => !Fog.Enabled || Fog.CellAt(side, point) != VisibilityState.Unexplored;

    private OrderRejection PullEnemies(UnitState hero, MagnetPull pull)
    {
        bool any = false;
        foreach (UnitState other in _units)
        {
            if (other.CanBeForced && !AreAllies(other.Side, hero.Side)
                && UnitEdgeDistance(other, hero.Position) <= pull.Radius && IsVisibleTo(hero.Side, other.Id))
            {
                other.Forced.Drag(hero.Id, pull.Speed, pull.Seconds);
                any = true;
            }
        }

        return any ? OrderRejection.None : OrderRejection.NothingToAffect;
    }

    /// <summary>True for a building that makes, trains or shoots something: what working faster helps.</summary>
    private bool DoesWork(BuildingState building) =>
        building.ProductionBuilding != null || building.AutomaticFactory != null || building.Turret != null
        || Definitions.GetBuilding(building.Definition).Retrains.Count > 0;

    /// <summary>Puts the building of <paramref name="deploy"/> up at once on free ground the Side sees; no Unit may stand there.</summary>
    private OrderRejection Deploy(SideId side, DeployBuilding deploy, Vector3 point)
    {
        BuildingRecord record = Definitions.GetBuilding(deploy.Building);
        BuildPlacement placement = BuildGrid.Near(record, point);
        Vector3 position = GroundCenterOf(record, placement);
        PlacementRejection room = Reject(side, record with { Buildable = true, MaxPerSide = 0, Cost = default }, placement, position, PlacementPurpose.Cell);
        if (room == PlacementRejection.None && _unitsToStepOff.Count > 0)
        {
            room = PlacementRejection.BlockedByUnit;
        }

        if (room == PlacementRejection.None)
        {
            room = CheckPhysicalRoom(record, placement, position);
        }

        if (room != PlacementRejection.None)
        {
            return OrderRejections.From(room);
        }

        CreateBuilding(side, record, placement, underConstruction: false).Conditions.StandFor(deploy.Seconds);
        Pathfinder.ApplyChanges();
        return OrderRejection.None;
    }

    /// <summary>
    /// Fires a line from <paramref name="hero"/> towards <paramref name="point"/> that hits every enemy
    /// on it, up to the first enemy Hero standing as a wall, which it hits last. It takes what the Side has of its Good, up to <paramref name="goodsShare"/> of the most it can. Returns its end.
    /// </summary>
    private Vector3 FireLine(UnitState hero, PiercingLine line, Vector3 point, float goodsShare)
    {
        var at = GoodsContext.At(hero.Position);
        int spent = SimMath.Min((int)SimMath.Floor(line.MaxGoods * goodsShare), Goods.Available(hero.Side, at, line.Good));
        if (spent > 0 && !Goods.TryCharge(hero.Side, at, line.Good, spent))
        {
            spent = 0;
        }

        return HitLine(hero, point, line.Length + (line.LengthPerGood * spent), line.Width, line.Damage + (int)SimMath.Floor(line.DamagePerGood * spent));
    }

    /// <summary>
    /// Deals <paramref name="damage"/> to every enemy on a line from <paramref name="hero"/> towards <paramref name="point"/>, up to the first enemy Hero
    /// standing as a wall, which it hits last. Returns where the line ends.
    /// </summary>
    private Vector3 HitLine(UnitState hero, Vector3 point, float length, float width, int damage)
    {
        FaceUnit(hero.Id, point);
        Vector3 from = hero.Position;
        Vector3 to = from + (HeadingOf(hero.Yaw) * length);
        foreach (EntityId target in EnemiesUpToWall(hero.Side, from, ref to, width))
        {
            DealDamage(target, damage, hero.Id);
        }

        return to;
    }

    /// <summary>The enemies on a line, up to the first enemy Hero standing as a wall, which comes last.</summary>
    /// <param name="to">Where the line ends; moved to where such a wall stops it.</param>
    private List<EntityId> EnemiesUpToWall(SideId side, Vector3 from, ref Vector3 to, float width)
    {
        UnitState? wall = WallAcross(side, from, to, EntityId.None, out Vector3 crossing);
        if (wall != null)
        {
            to = crossing;
        }

        List<EntityId> hit = EnemiesOnLine(side, from, to, width);
        if (wall != null)
        {
            hit.Remove(wall.Id);
            hit.Add(wall.Id);
        }

        return hit;
    }

    /// <summary>The living enemies of <paramref name="side"/> on a line <paramref name="width"/> metres wide: Units, then buildings, by id.</summary>
    private List<EntityId> EnemiesOnLine(SideId side, Vector3 from, Vector3 to, float width)
    {
        List<EntityId> hit = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !AreAllies(unit.Side, side)
                && UnitMover.FlatDistanceToSegment(unit.Position, from, to) <= (width * 0.5f) + unit.CollisionRadius)
            {
                hit.Add(unit.Id);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && !AreAllies(building.Side, side) && LineTouches(building, from, to, width * 0.5f))
            {
                hit.Add(building.Id);
            }
        }

        return hit;
    }

    /// <summary>True when the line from <paramref name="from"/> to <paramref name="to"/> passes within <paramref name="reach"/> of the building's footprint, looked at every quarter metre.</summary>
    private static bool LineTouches(BuildingState building, Vector3 from, Vector3 to, float reach)
    {
        int steps = SimMath.Max(1, (int)SimMath.Ceiling(UnitMover.FlatDistance(from, to) * 4f));
        for (int i = 0; i <= steps; i++)
        {
            if (DistanceToEdge(building, Vector3.Lerp(from, to, i / (float)steps)) <= reach)
            {
                return true;
            }
        }

        return false;
    }
}
