using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Charging: a Unit whose weapon has an engage range goes for visible enemies past its weapon range.
/// While Idle it goes for fighters, gives up once it is further than its leash from where it stood,
/// and walks back there after the fight. On an Attack-move it goes for whatever it would fight there,
/// without a leash, then carries on to its point. It only sets off along a path that stays within the
/// leash, or on an Attack-move within engage range of the enemy, so an enemy on High ground with the
/// Ramp far away is left alone. It looks for enemies once every repath interval, in its own tick of
/// that interval by entity id, which spreads a crowd's scans over the interval's ticks (a crowd larger
/// than the interval shares some), and each scan looks for a path to a few enemies at most.
/// </summary>
public sealed partial class Match
{
    private readonly List<ChargeCandidate> _chargeCandidates = new();

    /// <summary>An Idle Unit with no enemy in weapon range looks for one to charge.</summary>
    private void TryStartCharge(UnitState unit, WeaponState combat, ChargeState charge)
    {
        if (!combat.CanStrike || !IsChargeScanTick(unit, combat))
        {
            return;
        }

        charge.StandAt(
            unit.Mover.IsSteppingAside ? unit.Mover.Destination : unit.Position,
            Definitions.Rules.CombatStoppingDistance + UnitMover.ArrivalTolerance);
        if (TryPickChargeTarget(unit, combat, charge, attackMove: false))
        {
            combat.Order = CombatOrder.Charging;
        }
    }

    /// <summary>An Idle Unit's charge: it closes in, strikes, looks for the next enemy, and walks back once there is none.</summary>
    private void TickCharging(UnitState unit, WeaponState combat, ChargeState charge)
    {
        if (RanDry(unit, combat))
        {
            HandleEmptyMagazine(unit, combat, EntityId.None, resumeAttackMove: false);
            return;
        }

        bool wasFighting = !charge.Target.IsNone;
        bool fighting = TryGetVisibleTarget(unit, charge.Target, out TargetShape shape);
        if (fighting && UnitMover.FlatDistance(unit.Position, charge.Home) > charge.Leash)
        {
            WalkBackFromCharge(unit, combat, charge);
            return;
        }

        if (IsChargeScanTick(unit, combat))
        {
            bool keepsTarget = charge.IsCalled && fighting && TryApproach(unit, combat, shape);
            if (!keepsTarget && !TryPickChargeTarget(unit, combat, charge, attackMove: false) && !(fighting && TryApproach(unit, combat, shape)))
            {
                if (wasFighting)
                {
                    WalkBackFromCharge(unit, combat, charge);
                    return;
                }
            }

            fighting = TryGetVisibleTarget(unit, charge.Target, out shape);
        }
        else if (wasFighting && !fighting)
        {
            StandUntilNextScan(unit);
            return;
        }

        if (fighting)
        {
            StrikeInRange(unit, combat, charge.Target, shape);
        }
        else if (!unit.Mover.IsMoving || unit.Mover.HasReachedDestination())
        {
            unit.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
        }
    }

    /// <summary>The charge of an Attack-moving Unit; false when it has no enemy to charge and walks on.</summary>
    private bool TickAttackMoveCharge(UnitState unit, WeaponState combat, ChargeState charge)
    {
        if (!combat.CanStrike)
        {
            return false;
        }

        bool wasFighting = !charge.Target.IsNone;
        bool fighting = TryGetVisibleTarget(unit, charge.Target, out TargetShape shape) && shape.DistanceToEdge(unit.Position) <= charge.EngageRange;
        if (IsChargeScanTick(unit, combat))
        {
            if (!TryPickChargeTarget(unit, combat, charge, attackMove: true))
            {
                charge.Target = EntityId.None;
            }

            fighting = TryGetVisibleTarget(unit, charge.Target, out shape);
        }
        else if (wasFighting && !fighting)
        {
            combat.AttackMoveHalted = true;
            StandUntilNextScan(unit);
            return true;
        }

        if (!fighting)
        {
            return false;
        }

        combat.AttackMoveHalted = true;
        StrikeInRange(unit, combat, charge.Target, shape);
        if (!combat.IsLoaded)
        {
            StopAttackMoveWithEmptyMagazine(unit, combat);
        }

        return true;
    }

    /// <summary>
    /// True in the one tick of each repath interval in which <paramref name="unit"/> looks for enemies
    /// to charge: Units with consecutive ids look in consecutive ticks.
    /// </summary>
    private bool IsChargeScanTick(UnitState unit, WeaponState combat)
    {
        int interval = SimMath.Max(1, (int)SimMath.Ceiling(AttackRepathSecondsOf(combat) * TickRate.TicksPerSecond));
        return (_tick + unit.Id.Value) % interval == 0;
    }

    /// <summary>The enemy it charged is gone: it stands where it is until it looks for the next.</summary>
    private void StandUntilNextScan(UnitState unit)
    {
        if (unit.Mover.IsMoving)
        {
            unit.Mover.Stop(this);
        }
    }

    /// <summary>Stops and strikes (or fires at) the enemy once it is in weapon range; until then the Unit walks on.</summary>
    private void StrikeInRange(UnitState unit, WeaponState combat, EntityId target, TargetShape shape)
    {
        if (!IsInWeaponRange(unit, combat, shape))
        {
            return;
        }

        if (unit.Mover.IsMoving)
        {
            unit.Mover.Stop(this);
        }

        FaceUnit(unit.Id, shape.Center);
        if (combat.ShotCooldown <= 0f)
        {
            FireShot(unit, combat, target);
        }
    }

    private void WalkBackFromCharge(UnitState unit, WeaponState combat, ChargeState charge)
    {
        charge.Target = EntityId.None;
        if (!unit.Mover.TryMoveTo(this, charge.Home, Definitions.Rules.CombatStoppingDistance, unit.Mover.SampleRadius))
        {
            unit.Mover.Stop(this);
            combat.Order = CombatOrder.Idle;
        }
    }

    /// <summary>
    /// Makes the best enemy in engage range that the Unit can reach its charge's target and sets off
    /// for it: the nearest fighter while Idle, by an Attack-move's priorities on one. One scan looks for
    /// a path to a few enemies, best first; when it finds none, the next scan goes on after them, and the
    /// enemy already charged stays the target while it can be reached, or else it fights one that is in
    /// weapon range already. False when there is none.
    /// </summary>
    private bool TryPickChargeTarget(UnitState unit, WeaponState combat, ChargeState charge, bool attackMove)
    {
        GatherChargeCandidates(unit, charge.EngageRange, attackMove);
        int from = charge.ScanFrom < _chargeCandidates.Count ? charge.ScanFrom : 0;
        int end = from + SimMath.Max(1, Definitions.Rules.ChargeScanPaths);
        charge.ScanFrom = 0;
        TargetShape? charged = null;
        EntityId inReach = EntityId.None;
        for (int i = 0; i < _chargeCandidates.Count; i++)
        {
            EntityId id = _chargeCandidates[i].Id;
            if (!TryGetTarget(id, out TargetShape shape))
            {
                continue;
            }

            bool inRange = IsInWeaponRange(unit, combat, shape);
            if (!inRange && (i < from || i >= end))
            {
                charged = id == charge.Target ? shape : charged;
                continue;
            }

            if (i >= end)
            {
                // Better ones may still be reachable: it fights this one while the next scans look at them.
                inReach = id;
                break;
            }

            if (inRange || TrySetOff(shape))
            {
                charge.Target = id;
                return true;
            }
        }

        charge.ScanFrom = end < _chargeCandidates.Count ? end : 0;
        if (charged is TargetShape current && TrySetOff(current))
        {
            return true;
        }

        charge.Target = inReach.IsNone ? charge.Target : inReach;
        return !inReach.IsNone;

        bool TrySetOff(TargetShape shape) =>
            TryFindChargePath(unit, combat, shape, out Vector3 point, out Vector3[]? path)
            && StaysNear(path, charge, attackMove ? shape : null)
            && unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
    }

    /// <summary>
    /// The path to where <paramref name="unit"/> can hit an enemy, at the cost of a few searches at most.
    /// The first goes to the middle of the enemy, or the ground nearest the middle of a building. When the
    /// Unit can't get to a Unit that way, it is ruled out. Otherwise it goes to its own side of the enemy,
    /// or else to that ground if it can hit the enemy from there.
    /// </summary>
    private bool TryFindChargePath(UnitState unit, WeaponState combat, TargetShape shape, out Vector3 point, [NotNullWhen(true)] out Vector3[]? path)
    {
        float sampleRadius = unit.Mover.SampleRadius + (SimMath.Max(shape.Footprint.X, shape.Footprint.Y) * 0.5f);
        bool reachesMiddle = unit.Mover.TryValidateDestination(this, shape.Center, out Vector3 middle, out Vector3[]? toMiddle, sampleRadius);
        if ((reachesMiddle || shape.IsBox) && TryFindAttackPoint(unit, shape, SureReachOf(combat), out point, out path, maxAngles: 1))
        {
            return true;
        }

        point = middle;
        path = toMiddle;
        return path is not null && shape.DistanceToEdge(middle) <= SureReachOf(combat);
    }

    /// <summary>The visible enemies within <paramref name="range"/> the Unit would fight, best first.</summary>
    private void GatherChargeCandidates(UnitState unit, float range, bool attackMove)
    {
        _chargeCandidates.Clear();
        if (IsInPort(unit.Position))
        {
            return;
        }

        foreach (UnitState candidate in _units)
        {
            if (candidate.CanBeHit && (attackMove || candidate.DrawsFire) && IsHostile(candidate, unit.Side))
            {
                Consider(candidate.Id, AttackMovePriorityOf(candidate), UnitEdgeDistance(candidate, unit.Position));
            }
        }

        if (attackMove)
        {
            foreach (BuildingState candidate in _buildings)
            {
                if (candidate.IsAlive && IsHostile(candidate, unit.Side))
                {
                    Consider(candidate.Id, AttackMovePriorityOf(candidate), DistanceToEdge(candidate, unit.Position));
                }
            }
        }

        _chargeCandidates.Sort(static (a, b) =>
        {
            int order = a.Priority.CompareTo(b.Priority);
            order = order != 0 ? order : a.Distance.CompareTo(b.Distance);
            return order != 0 ? order : a.Id.CompareTo(b.Id);
        });

        void Consider(EntityId id, int priority, float distance)
        {
            if (distance <= range && IsVisibleTo(unit.Side, id) && MayAttack(unit, id))
            {
                _chargeCandidates.Add(new ChargeCandidate(id, priority, distance));
            }
        }
    }

    /// <summary>Sets off for an enemy already charged, wherever it went; false when it can't be reached.</summary>
    private bool TryApproach(UnitState unit, WeaponState combat, TargetShape shape)
    {
        return IsInWeaponRange(unit, combat, shape)
            || (TryFindChargePath(unit, combat, shape, out Vector3 point, out Vector3[]? path)
                && unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat)));
    }

    /// <summary>
    /// True when all of <paramref name="path"/> lies within the leash of the charge's home, or, when
    /// <paramref name="around"/> is given, within engage range of that enemy: checking the corners
    /// covers the straight walks between them.
    /// </summary>
    private static bool StaysNear(Vector3[] path, ChargeState charge, TargetShape? around)
    {
        foreach (Vector3 corner in path)
        {
            bool near = around is TargetShape enemy
                ? enemy.DistanceToEdge(corner) <= charge.EngageRange
                : UnitMover.FlatDistance(corner, charge.Home) <= charge.Leash;
            if (!near)
            {
                return false;
            }
        }

        return true;
    }

    private bool TryGetVisibleTarget(UnitState unit, EntityId id, out TargetShape shape)
    {
        shape = default;
        return !id.IsNone && TryGetTarget(id, out shape) && IsVisibleTo(unit.Side, id) && MayAttack(unit, id);
    }

    private bool IsInWeaponRange(UnitState unit, WeaponState combat, TargetShape shape) =>
        shape.DistanceToEdge(unit.Position) <= ReachOf(unit, combat) + RangeToleranceOf(combat);

    private readonly record struct ChargeCandidate(EntityId Id, int Priority, float Distance);
}
