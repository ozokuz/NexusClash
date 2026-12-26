using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Stepping aside (#53): an Idle Unit, or one waiting at a Munitions Factory for Ammo, that stands
/// in the way of a held-up teammate pressing into it walks a short way to a free place in the open,
/// clear of the paths of the teammates moving nearby, and stays there. Avoidance alone only nudges
/// a standing Unit, which is not enough when a group crowds one spot, such as a Munitions Factory
/// it rearms at, or a gap. Only teammates make a Unit step aside, so enemies cannot push one off a
/// gap it holds; Units fighting, gathering, building or recovering health never do. The distances
/// come from the match rules' StepAside values.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far, in metres, a place on a ring may lie from the navmesh point it samples to and still count as on the navmesh.</summary>
    private const float StepAsideOnNavMesh = 0.1f;

    /// <summary>What a place found on the navmesh may lie off the one asked for, and more than rounding can add to it. A place too close to something by more than this needs no look at the navmesh.</summary>
    private const float StepAsideDoubt = StepAsideOnNavMesh + 0.01f;

    private readonly List<UnitState> _movingTeammates = new();

    /// <summary>The Units that stand, or are going, near enough to take any of the places a search looks at.</summary>
    private readonly List<UnitState> _nearbyUnits = new();

    /// <summary>The moving Units that were held up when the movement phase began; stepping aside makes no other one held up.</summary>
    private readonly List<UnitState> _heldUp = new();
    private readonly List<Vector3> _stepAsideClaims = new();
    private readonly List<(float ClearOfPaths, Vector3 Place)> _stepAsideCandidates = new();

    /// <summary>
    /// In entity-id order, sends every Unit that stands in a pressing teammate's way to a place
    /// aside; places chosen earlier in the tick (<see cref="_stepAsideClaims"/>, cleared as the
    /// movement phase begins) are taken, so Units stepping aside together go to distinct places. A Unit held up stepping aside looks again when it is still in the way, and
    /// otherwise stops where it is.
    /// </summary>
    private void StepAsideForTeammates()
    {
        _heldUp.Clear();
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && IsHeldUp(unit))
            {
                _heldUp.Add(unit);
            }
        }

        if (_heldUp.Count == 0)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            bool stuckSteppingAside = unit.IsAlive && unit.Mover.IsSteppingAside && IsHeldUp(unit);
            if (stuckSteppingAside ? !HasNothingToDo(unit) : !CanStepAside(unit))
            {
                continue;
            }

            if (IsInTeammatesWay(unit) && TryFindStepAsidePlace(unit, _stepAsideClaims, null, null, out Vector3 place, out Vector3[] path))
            {
                unit.Mover.StepAside(this, place, path, Definitions.Rules.StepAsideStoppingDistance);
                _stepAsideClaims.Add(place);
            }
            else if (stuckSteppingAside)
            {
                unit.Mover.Stop(this);
            }
        }
    }

    /// <summary>
    /// True when moving Unit <paramref name="unit"/> went slower than the rules' held-up share of
    /// its speed on its move's last step. A move not yet stepped is not held up: its velocity is
    /// still the standstill it began from.
    /// </summary>
    private bool IsHeldUp(UnitState unit)
    {
        if (!unit.Mover.HasStepped || !unit.CanWork)
        {
            return false;
        }

        float heldUp = PaceOf(unit) * Definitions.Rules.StepAsideHeldUpShare;
        return SimMath.LengthSquared(unit.Mover.Velocity) < heldUp * heldUp;
    }

    /// <summary>True for a standing Unit that may step aside: it is not moving and has nothing to do (<see cref="HasNothingToDo"/>).</summary>
    private bool CanStepAside(UnitState unit) => unit.IsAlive && !unit.Mover.IsMoving && HasNothingToDo(unit);

    /// <summary>
    /// True when <paramref name="unit"/> has nothing to do but stand, leaving any walk aside out of
    /// it: Idle, or waiting for Ammo at a Munitions Factory, for room for its load, for its wish after a Walkout or for its turn to Retrain or steal, which it still gets wherever it stands.
    /// </summary>
    private bool HasNothingToDo(UnitState unit)
    {
        if (!unit.Mover.NavigationEnabled || !unit.CanWork || IsPuller(unit.Id) || unit.Hero is { IsWall: true } or { IsStripping: true } || unit.Escort is { IsUnderWay: true, Waits: false })
        {
            return false;
        }

        if (IsAwayForItself(unit))
        {
            // Who waits for a pad goes back to its place afterwards.
            return unit.Battery is { Phase: ChargePhase.Waiting };
        }

        if (unit.Retraining is { Phase: RetrainPhase.Waiting })
        {
            // It walks back to the building when its turn comes.
            return true;
        }

        if (unit.Stealing is { Phase: StealingPhase.WaitingForTurn })
        {
            return true;
        }

        if (WaitsForRoom(unit))
        {
            // It unloads from wherever it stands then.
            return true;
        }

        if (unit is { Protest.TicksThere: > 0, Refuge: null, NeedTrip: null, Hurt: null })
        {
            // Whoever walked out stands there for minutes, and near the building is as good as at it.
            return true;
        }

        if (unit.IsWorking)
        {
            return false;
        }

        if (unit.Weapon is { Order: CombatOrder.WaitingForAmmo })
        {
            // Waiting, even with Orders queued after the Rearm.
            return true;
        }

        if (unit.Queue.Count > 0 || (unit.Weapon is WeaponState combat && (combat.Order != CombatOrder.Idle || IsAutoFiring(unit, combat))))
        {
            return false;
        }

        return !(unit.IsDamaged && IsWithinHealRange(unit));
    }

    /// <summary>True when <paramref name="other"/> is a live, moving Unit on <paramref name="unit"/>'s Team. Everybody makes way for a creature out of a Glade too.</summary>
    private bool IsMovingTeammate(UnitState unit, UnitState other) =>
        other != unit && other.IsAlive && other.Mover.IsMoving && (AreAllies(unit.Side, other.Side) || IsCreature(other));

    /// <summary>
    /// True when a held-up moving teammate touches <paramref name="unit"/>, or presses towards it
    /// with its path running through where it stands. One that gets past by avoidance's nudge alone
    /// does not need the space.
    /// </summary>
    private bool IsInTeammatesWay(UnitState unit)
    {
        MatchRulesRecord rules = Definitions.Rules;
        foreach (UnitState other in _heldUp)
        {
            if (!IsMovingTeammate(unit, other) || !IsHeldUp(other))
            {
                continue;
            }

            float touching = RadiusOf(unit) + RadiusOf(other);
            float apart = UnitMover.FlatDistance(unit.Position, other.Position);
            if (apart < touching + rules.StepAsideTouchingMargin
                || (apart < touching + rules.StepAsideContactMargin && other.Mover.DistanceToRemainingPath(unit.Position) < touching))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The nearest free place for <paramref name="unit"/> to step aside to, and the path there: in
    /// the open, clear of other Units, of where moving ones are going and of the places taken this
    /// tick (<paramref name="claims"/>), clear of the paths of moving teammates nearby, and a short
    /// walk away that passes none of them. Among places equally near, the one furthest from those
    /// paths. A place must also keep clear of <paramref name="keepOut"/> when given (a site's
    /// footprint and its clearance ring, #54), and only the Units <paramref name="counts"/> accepts
    /// stand in the way when given (those a placing Side sees).
    /// </summary>
    private bool TryFindStepAsidePlace(
        UnitState unit, List<Vector3> claims, SiteArea? keepOut, System.Func<UnitState, bool>? counts, out Vector3 place, out Vector3[] path)
    {
        // More than rounding can take from the distance to a path.
        const float rounding = 0.001f;
        MatchRulesRecord rules = Definitions.Rules;
        place = unit.Position;
        path = [];
        float radius = RadiusOf(unit);
        _movingTeammates.Clear();
        foreach (UnitState other in _units)
        {
            if (!IsMovingTeammate(unit, other))
            {
                continue;
            }

            float apart = UnitMover.FlatDistance(unit.Position, other.Position);
            if (apart < radius + RadiusOf(other) - rounding)
            {
                // It touches the Unit, and every path away begins by passing it (IsPathClearOfMovingTeammates). In a crowd that stays so for many ticks.
                return false;
            }

            if (apart < rules.StepAsideLookout)
            {
                _movingTeammates.Add(other);
            }
        }

        CollectNearbyUnits(unit, unit.Position, radius, counts);
        foreach (float ring in rules.StepAsideRings)
        {
            _stepAsideCandidates.Clear();
            for (int i = 0; i < rules.StepAsideAngleSteps; i++)
            {
                Vector3 candidate = unit.Position + (Heading(i, rules.StepAsideAngleSteps) * ring);
                if (!IsFree(candidate, radius, claims, StepAsideDoubt)
                    || ClearOfPathsAt(candidate) < radius + rules.StepAsideClearance - StepAsideDoubt
                    || !TrySampleNavMesh(candidate, 3f * StepAsideOnNavMesh, out Vector3 sampled)
                    || UnitMover.FlatDistance(sampled, candidate) > StepAsideOnNavMesh
                    || (keepOut is SiteArea area && area.DistanceTo(sampled) <= radius + area.Padding + rules.StepAsideClearance)
                    || !IsFree(sampled, radius, claims))
                {
                    continue;
                }

                float clearOfPaths = ClearOfPathsAt(sampled);
                if (clearOfPaths >= radius + rules.StepAsideClearance)
                {
                    _stepAsideCandidates.Add((clearOfPaths, sampled));
                }
            }

            // Furthest from the paths first; the sort is stable, so ties keep their heading order. Whether a place is in the open takes
            // a dozen looks at the navmesh, so only those are asked whose turn comes.
            _stepAsideCandidates.Sort(static (a, b) => b.ClearOfPaths.CompareTo(a.ClearOfPaths));
            foreach ((_, Vector3 candidate) in _stepAsideCandidates)
            {
                if (!IsInTheOpen(candidate, radius))
                {
                    continue;
                }

                Vector3[] found = FindPath(unit.Position, candidate, ClosedTo(unit));
                if (found.Length > 0 && UnitMover.FlatDistance(found[^1], candidate) <= StepAsideOnNavMesh
                    && PathLength(unit.Position, found) <= ring * rules.StepAsideDetour
                    && IsPathClearOfMovingTeammates(unit, found))
                {
                    place = candidate;
                    path = found;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>How far <paramref name="point"/> is from the paths of the moving teammates nearby, less their radius.</summary>
    private float ClearOfPathsAt(Vector3 point)
    {
        float clear = float.MaxValue;
        foreach (UnitState other in _movingTeammates)
        {
            clear = SimMath.Min(clear, other.Mover.DistanceToRemainingPath(point) - RadiusOf(other));
        }

        return clear;
    }

    /// <summary>The ground-plane unit heading <paramref name="step"/> of <paramref name="steps"/> round a circle.</summary>
    private static Vector3 Heading(int step, int steps)
    {
        double angle = step * (2.0 * SimMath.Pi / steps);
        return new Vector3((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle));
    }

    /// <summary>
    /// True when a Unit of <paramref name="radius"/> fits at <paramref name="point"/>, and open
    /// ground reaches the rules' open reach from it on at least one side of every heading: beside a
    /// wall is in the open, in a narrow gap is not. Footprints cut the navmesh at their bare size
    /// while avoidance keeps a Unit its radius off them, so the radius is checked here.
    /// </summary>
    private bool IsInTheOpen(Vector3 point, float radius)
    {
        const int headings = 8;
        float body = radius + Definitions.Rules.StepAsideClearance;
        for (int i = 0; i < headings; i++)
        {
            if (!Pathfinder.IsStraightWalkable(point, point + (Heading(i, headings) * body)))
            {
                return false;
            }
        }

        for (int i = 0; i < headings / 2; i++)
        {
            Vector3 across = Heading(i, headings) * Definitions.Rules.StepAsideOpenReach;
            if (!Pathfinder.IsStraightWalkable(point, point + across) && !Pathfinder.IsStraightWalkable(point, point - across))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Fills <see cref="_nearbyUnits"/> for a search by <paramref name="unit"/>, round <paramref name="middle"/>, with every other one <paramref name="counts"/> accepts (every one when null). It
    /// leaves out only those too far from all rings to matter.
    /// </summary>
    private void CollectNearbyUnits(UnitState unit, Vector3 middle, float radius, System.Func<UnitState, bool>? counts)
    {
        float furthest = 0f;
        foreach (float ring in Definitions.Rules.StepAsideRings)
        {
            furthest = SimMath.Max(furthest, ring);
        }

        furthest += radius + Definitions.Rules.StepAsideClearance + StepAsideDoubt;
        _nearbyUnits.Clear();
        foreach (UnitState other in _units)
        {
            float reach = furthest + RadiusOf(other);
            if (other != unit && other.IsAlive
                && (UnitMover.FlatDistance(middle, other.Position) < reach || (other.Mover.IsMoving && UnitMover.FlatDistance(middle, other.Mover.Destination) < reach))
                && (counts == null || counts(other)))
            {
                _nearbyUnits.Add(other);
            }
        }
    }

    /// <summary>
    /// True when <paramref name="point"/> keeps clear of <see cref="_nearbyUnits"/>, where moving ones are going, and the places in <paramref name="claims"/>;
    /// or might, when it may lie up to <paramref name="doubt"/> metres elsewhere.
    /// </summary>
    private bool IsFree(Vector3 point, float radius, List<Vector3> claims, float doubt = 0f)
    {
        float clearance = Definitions.Rules.StepAsideClearance - doubt;
        foreach (UnitState other in _nearbyUnits)
        {
            float apart = radius + RadiusOf(other) + clearance;
            if (UnitMover.FlatDistance(point, other.Position) < apart
                || (other.Mover.IsMoving && UnitMover.FlatDistance(point, other.Mover.Destination) < apart))
            {
                return false;
            }
        }

        foreach (Vector3 claimed in claims)
        {
            if (UnitMover.FlatDistance(point, claimed) < (2f * radius) + clearance)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="path"/> from where <paramref name="unit"/> stands passes no moving teammate nearby: it does not walk into the Units it makes way for.</summary>
    private bool IsPathClearOfMovingTeammates(UnitState unit, Vector3[] path)
    {
        float radius = RadiusOf(unit);
        foreach (UnitState other in _movingTeammates)
        {
            float touching = radius + RadiusOf(other);
            Vector3 from = unit.Position;
            foreach (Vector3 waypoint in path)
            {
                if (UnitMover.FlatDistanceToSegment(other.Position, from, waypoint) < touching)
                {
                    return false;
                }

                from = waypoint;
            }
        }

        return true;
    }

    private static float PathLength(Vector3 from, Vector3[] path)
    {
        float length = 0f;
        foreach (Vector3 waypoint in path)
        {
            length += UnitMover.FlatDistance(from, waypoint);
            from = waypoint;
        }

        return length;
    }

    private float RadiusOf(UnitState unit) => unit.Radius > 0f ? unit.Radius : Definitions.Rules.FallbackUnitRadius;
}
