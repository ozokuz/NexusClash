using System.Collections.Generic;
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
/// Ramp far away is left alone. It looks for enemies once every repath interval.
/// </summary>
public sealed partial class Match
{
    private readonly List<ChargeCandidate> _chargeCandidates = new();

    /// <summary>An Idle Unit with no enemy in weapon range looks for one to charge.</summary>
    private void TryStartCharge(UnitState unit, WeaponState combat, ChargeState charge)
    {
        if (!combat.IsLoaded || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = AttackRepathSecondsOf(combat);
        charge.Home = unit.Mover.IsSteppingAside ? unit.Mover.Destination : unit.Position;
        if (TryPickChargeTarget(unit, combat, charge, attackMove: false))
        {
            combat.Order = CombatOrder.Charging;
        }
    }

    /// <summary>An Idle Unit's charge: it closes in, strikes, looks for the next enemy, and walks back once there is none.</summary>
    private void TickCharging(UnitState unit, WeaponState combat, ChargeState charge)
    {
        if (!combat.IsLoaded)
        {
            HandleEmptyMagazine(unit, combat, EntityId.None, resumeAttackMove: false);
            return;
        }

        bool wasFighting = !charge.Target.IsNone;
        bool fighting = TryGetVisibleTarget(unit, charge.Target, out TargetShape shape);
        if (fighting && UnitMover.FlatDistance(unit.Position, charge.Home) > charge.Leash)
        {
            unit.RepathCooldown = AttackRepathSecondsOf(combat);
            WalkBackFromCharge(unit, combat, charge);
            return;
        }

        if (MustLookAgain(unit, combat, wasFighting, fighting, shape))
        {
            unit.RepathCooldown = AttackRepathSecondsOf(combat);
            if (!TryPickChargeTarget(unit, combat, charge, attackMove: false) && !(fighting && TryApproach(unit, combat, shape)))
            {
                if (wasFighting)
                {
                    WalkBackFromCharge(unit, combat, charge);
                    return;
                }
            }

            fighting = TryGetVisibleTarget(unit, charge.Target, out shape);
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
        if (!combat.IsLoaded)
        {
            return false;
        }

        bool wasFighting = !charge.Target.IsNone;
        bool fighting = TryGetVisibleTarget(unit, charge.Target, out TargetShape shape) && shape.DistanceToEdge(unit.Position) <= charge.EngageRange;
        if (MustLookAgain(unit, combat, wasFighting, fighting, shape))
        {
            unit.RepathCooldown = AttackRepathSecondsOf(combat);
            if (!TryPickChargeTarget(unit, combat, charge, attackMove: true))
            {
                charge.Target = EntityId.None;
            }

            fighting = TryGetVisibleTarget(unit, charge.Target, out shape);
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

    /// <summary>True when the repath interval is up, its enemy is gone, or it arrived and the enemy moved out of reach.</summary>
    private bool MustLookAgain(UnitState unit, WeaponState combat, bool wasFighting, bool fighting, TargetShape shape) =>
        unit.RepathCooldown <= 0f
        || (wasFighting && !fighting)
        || (fighting && !unit.Mover.IsMoving && !IsInWeaponRange(unit, combat, shape));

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
    /// for it: the nearest fighter while Idle, by an Attack-move's priorities on one. False, changing
    /// nothing, when there is none.
    /// </summary>
    private bool TryPickChargeTarget(UnitState unit, WeaponState combat, ChargeState charge, bool attackMove)
    {
        GatherChargeCandidates(unit, charge.EngageRange, attackMove);
        foreach (ChargeCandidate candidate in _chargeCandidates)
        {
            if (!TryGetTarget(candidate.Id, out TargetShape shape))
            {
                continue;
            }

            if (!IsInWeaponRange(unit, combat, shape))
            {
                // A path to where an enemy Unit stands rules out most of those it can't reach at the cost of one search.
                if ((!shape.IsBox && !unit.Mover.TryValidateDestination(this, shape.Center, out _, out _))
                    || !TryFindAttackPoint(unit, shape, combat.WeaponRange, out Vector3 point, out Vector3[]? path)
                    || !StaysNear(path!, charge, attackMove ? shape : null))
                {
                    continue;
                }

                unit.Mover.TryMoveToValidated(this, point, path, AttackStoppingDistanceOf(combat));
            }

            charge.Target = candidate.Id;
            return true;
        }

        return false;
    }

    /// <summary>The visible enemies within <paramref name="range"/> the Unit would fight, best first.</summary>
    private void GatherChargeCandidates(UnitState unit, float range, bool attackMove)
    {
        _chargeCandidates.Clear();
        foreach (UnitState candidate in _units)
        {
            if (candidate.IsAlive && (attackMove || candidate.PicksTargets) && !MatchFormats.AreAllies(Settings.Format, candidate.Side, unit.Side))
            {
                Consider(candidate.Id, AttackMovePriorityOf(candidate), UnitEdgeDistance(candidate, unit.Position));
            }
        }

        if (attackMove)
        {
            foreach (BuildingState candidate in _buildings)
            {
                if (candidate.IsAlive && !MatchFormats.AreAllies(Settings.Format, candidate.Side, unit.Side))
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
            if (distance <= range && IsVisibleTo(unit.Side, id))
            {
                _chargeCandidates.Add(new ChargeCandidate(id, priority, distance));
            }
        }
    }

    /// <summary>Sets off for an enemy already charged, wherever it went; false when it can't be reached.</summary>
    private bool TryApproach(UnitState unit, WeaponState combat, TargetShape shape)
    {
        return IsInWeaponRange(unit, combat, shape)
            || (TryFindAttackPoint(unit, shape, combat.WeaponRange, out Vector3 point, out Vector3[]? path)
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
        return !id.IsNone && TryGetTarget(id, out shape) && IsVisibleTo(unit.Side, id);
    }

    private bool IsInWeaponRange(UnitState unit, WeaponState combat, TargetShape shape) =>
        shape.DistanceToEdge(unit.Position) <= combat.WeaponRange + RangeToleranceOf(combat);

    private readonly record struct ChargeCandidate(EntityId Id, int Priority, float Distance);
}
