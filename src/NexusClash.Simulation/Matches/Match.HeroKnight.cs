using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero that ignores a hit now and then (<see cref="IgnoreHit"/>), flies at an enemy (<see cref="FlyAtUnit"/>), makes enemies
/// attack it (<see cref="UnitConditionKind.Taunting"/>) and shows its Side's Units the way (<see cref="KnownWays"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>True when the next hit on <paramref name="unit"/> will do nothing.</summary>
    internal bool IgnoresNextHit(UnitState unit) =>
        !Mode.IsCombatOff && unit.Hero != null && HeroRecordOf(unit).EffectOf<IgnoreHit>() is IgnoreHit ignore && unit.SecondsSinceLastDamage >= ignore.AfterSeconds;

    /// <summary>What is left of a hit of <paramref name="amount"/> on <paramref name="unit"/> outside: all of it, or nothing. One that is ignored still ends its time without damage.</summary>
    private int AfterIgnoredHit(UnitState unit, int amount)
    {
        if (amount <= 0 || !IgnoresNextHit(unit))
        {
            return amount;
        }

        unit.NoteHit();
        return 0;
    }

    /// <summary>True when <paramref name="hero"/> could fly at <paramref name="target"/> now: nothing it can't cross is on the way to a free place beside it.</summary>
    internal bool CanFlyAt(UnitState hero, UnitState target) => TryFindLanding(hero, target, out _);

    private OrderRejection FlyAt(UnitState hero, UnitState target, FlyAtUnit fly)
    {
        if (!TryFindLanding(hero, target, out Vector3 landing))
        {
            return OrderRejection.DestinationUnreachable;
        }

        hero.Hero!.FlyAt(target.Id, hero.Position);
        hero.Forced.Leap(landing, fly.Speed);
        return OrderRejection.None;
    }

    private bool TryFindLanding(UnitState hero, UnitState target, out Vector3 landing)
    {
        Vector3 back = (hero.Position - target.Position) with { Y = 0f };
        float room = RadiusOf(hero) + RadiusOf(target) + Definitions.Rules.StepAsideClearance;
        landing = hero.Position;
        if (SimMath.Length(back) <= room)
        {
            return true;
        }

        // The near side first, then further and further round to the far one.
        int steps = Definitions.Rules.StepAsideAngleSteps;
        double near = SimMath.Atan2(back.Z, back.X);
        for (int i = 0; i < steps; i++)
        {
            double angle = near + ((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 2.0 * SimMath.Pi / steps);
            Vector3 beside = target.Position + (new Vector3((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle)) * room);
            if (TrySampleNavMesh(beside, StepAsideOnNavMesh, out landing) && IsBodyClear(landing, RadiusOf(hero)) && IsClearOfStandingUnits(hero, landing)
                && !LeadsOverCliff(hero.Position, landing) && !LeadsOverFootprint(hero.Position, landing))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsClearOfStandingUnits(UnitState unit, Vector3 point) =>
        !_units.Exists(other => other != unit && other.IsAlive && UnitMover.FlatDistance(other.Position, point) < RadiusOf(unit) + RadiusOf(other));

    /// <summary>Turns a Hero in the air after the Unit it flies at, and has it strike that once it landed.</summary>
    private void TickFlight(UnitState unit, HeroState hero)
    {
        if (hero.FlightTarget.IsNone || HeroRecordOf(unit).EffectOf<FlyAtUnit>() is not FlyAtUnit fly)
        {
            return;
        }

        bool isThere = _unitsById.TryGetValue(hero.FlightTarget, out UnitState? target) && target.CanBeHit && MayHarm(unit.Id, null, target);
        if (unit.Forced.IsLeap)
        {
            if (isThere && IsVisibleTo(unit.Side, target!.Id) && TryFindLanding(unit, target, out Vector3 landing))
            {
                unit.Forced.Redirect(landing);
            }

            return;
        }

        Vector3 from = hero.FlightStart;
        hero.EndFlight();
        if (isThere && UnitEdgeDistance(target!, unit.Position) <= fly.Reach)
        {
            FaceUnit(unit.Id, target!.Position);
            DealDamage(target.Id, fly.DamageAfter(UnitMover.FlatDistance(from, unit.Position)), unit.Id);
            GiveConditions(target, fly.Conditions, unit.Side);
        }
    }

    /// <summary>Makes each Unit that can attack go for the nearest enemy that taunts it, for this tick.</summary>
    private void TickTaunts()
    {
        List<UnitState> taunters = _units.FindAll(static unit => unit.IsAlive && unit.Conditions.TauntRadius > 0f);
        if (taunters.Count == 0)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            UnitState? nearest = null;
            float best = float.MaxValue;
            foreach (UnitState taunter in taunters)
            {
                float distance = UnitEdgeDistance(unit, taunter.Position);
                if (distance < best && distance <= taunter.Conditions.TauntRadius && MustAttack(unit, taunter))
                {
                    best = distance;
                    nearest = taunter;
                }
            }

            if (nearest != null)
            {
                unit.Conditions.Taunt(nearest.Id, OneTickOfCondition);
            }
        }
    }

    /// <summary>True for an enemy of <paramref name="taunter"/> that can attack now and sees it. A challenge to someone else comes first.</summary>
    private bool MustAttack(UnitState unit, UnitState taunter) =>
        unit.IsAlive && unit.Weapon is { CanStrike: true } && unit.Hero is not ({ IsWall: true } or { IsDrumming: true }) && !unit.Forced.IsLeap
        && !AreAllies(unit.Side, taunter.Side) && MayAttack(unit, taunter.Id)
        && Fog.CanTarget(unit.Side, taunter.Id) && IsVisibleTo(taunter.Side, unit.Id);

    /// <summary>The Unit <paramref name="unit"/> has to attack now; null when none taunts it, and then what it did before goes on.</summary>
    private UnitState? TaunterOf(UnitState unit, bool matchEnded)
    {
        if (!matchEnded && TryGetUnit(unit.Conditions.Taunter, out UnitState taunter) && taunter.IsAlive)
        {
            return taunter;
        }

        if (unit.Forced.IsFollowing)
        {
            EndForcedMove(unit);
        }

        return null;
    }

    /// <summary>
    /// Strikes <paramref name="taunter"/>, or walks straight up to it. The Unit's own Orders wait. One that is being pushed or dragged can still strike.
    /// </summary>
    private void AttackTaunter(UnitState unit, WeaponState weapon, UnitState taunter)
    {
        weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - (TickRate.TickSeconds * unit.Conditions.AttackFactor * WoundedAttackSpeedOf(unit, weapon) * FedAttackSpeedOf(unit)));
        bool inRange = UnitEdgeDistance(taunter, unit.Position) <= ReachOf(unit, weapon) + RangeToleranceOf(weapon);
        if (!unit.Forced.IsActive || unit.Forced.IsFollowing)
        {
            unit.Forced.Follow(taunter.Id, inRange ? 0f : unit.Speed);
        }

        if (!inRange)
        {
            return;
        }

        FaceUnit(unit.Id, taunter.Position);
        if (weapon.ShotCooldown <= 0f)
        {
            FireShot(unit, weapon, taunter.Id);
        }
    }

    /// <summary>What each Hero's trail gives for this tick to its Side's Units whose Order leads near it. A Hero inside a building shows nobody the way.</summary>
    private void TickKnownWays()
    {
        foreach (SideId side in _sides)
        {
            if (!TryGetHeroEffect(side, side, out UnitState? hero, out KnownWays? ways))
            {
                continue;
            }

            HeroTrail trail = hero.Hero!.Trail;
            trail.Advance(hero.Position, ways.Seconds, TickRate.TickSeconds);
            foreach (UnitState unit in _units)
            {
                if (unit.Side == side && unit.IsAlive && unit.Mover.IsMoving && !unit.Mover.IsSteppingAside && HasCurrentOrder(unit)
                    && trail.IsNear(unit.Mover.Destination, ways.Radius))
                {
                    unit.Conditions.Give(new UnitCondition(UnitConditionKind.KnowsTheWay, OneTickOfCondition, ways.MoveFactor), side);
                }
            }
        }
    }
}
