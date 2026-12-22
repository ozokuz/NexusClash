using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Stepping aside (#53): an Idle Robot, or one waiting at a Munitions Factory for Ammo, that stands
/// in the way of a held-up teammate pressing into it walks a short way to a free place in the open,
/// clear of the paths of the teammates moving nearby, and stays there. Avoidance alone only nudges
/// a standing Robot, which is not enough when a group crowds one spot, such as a Munitions Factory
/// it rearms at, or a gap. Only teammates make a Robot step aside, so enemies cannot push one off a
/// gap it holds; Robots fighting, gathering, building or recovering health never do. The distances
/// come from the match rules' StepAside values.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far, in metres, a place on a ring may lie from the navmesh point it samples to and still count as on the navmesh.</summary>
    private const float StepAsideOnNavMesh = 0.1f;

    private readonly List<RobotState> _movingTeammates = new();
    private readonly List<Vector3> _stepAsideClaims = new();
    private readonly List<(float ClearOfPaths, Vector3 Place)> _stepAsideCandidates = new();

    /// <summary>
    /// In entity-id order, sends every Robot that stands in a pressing teammate's way to a place
    /// aside; places chosen earlier in the tick (<see cref="_stepAsideClaims"/>, cleared as the
    /// movement phase begins) are taken, so Robots stepping aside together go to distinct places. A Robot held up stepping aside looks again when it is still in the way, and
    /// otherwise stops where it is.
    /// </summary>
    private void StepAsideForTeammates()
    {
        foreach (RobotState robot in _robots)
        {
            bool stuckSteppingAside = robot.IsAlive && robot.Mover.IsSteppingAside && IsHeldUp(robot);
            if (stuckSteppingAside ? !HasNothingToDo(robot) : !CanStepAside(robot))
            {
                continue;
            }

            if (IsInTeammatesWay(robot) && TryFindStepAsidePlace(robot, _stepAsideClaims, null, null, out Vector3 place, out Vector3[] path))
            {
                robot.Mover.StepAside(this, place, path, Definitions.Rules.StepAsideStoppingDistance);
                _stepAsideClaims.Add(place);
            }
            else if (stuckSteppingAside)
            {
                robot.Mover.Stop(this);
            }
        }
    }

    /// <summary>
    /// True when moving Robot <paramref name="robot"/> went slower than the rules' held-up share of
    /// its speed on its move's last step. A move not yet stepped is not held up: its velocity is
    /// still the standstill it began from.
    /// </summary>
    private bool IsHeldUp(RobotState robot)
    {
        if (!robot.Mover.HasStepped)
        {
            return false;
        }

        float heldUp = robot.Speed * Definitions.Rules.StepAsideHeldUpShare;
        return SimMath.LengthSquared(robot.Mover.Velocity) < heldUp * heldUp;
    }

    /// <summary>True for a standing Robot that may step aside: it is not moving and has nothing to do (<see cref="HasNothingToDo"/>).</summary>
    private bool CanStepAside(RobotState robot) => robot.IsAlive && !robot.Mover.IsMoving && HasNothingToDo(robot);

    /// <summary>
    /// True when <paramref name="robot"/> has nothing to do but stand, leaving any walk aside out of
    /// it: Idle, or waiting for Ammo at a Munitions Factory, which it still gets wherever it stands.
    /// </summary>
    private bool HasNothingToDo(RobotState robot)
    {
        if (!robot.Mover.NavigationEnabled || robot.Worker is { State: not WorkerState.Idle })
        {
            return false;
        }

        if (robot.Combat is CombatState { Order: CombatOrder.WaitingForAmmo })
        {
            // Waiting, even with Orders queued after the Rearm.
            return true;
        }

        if (robot.Queue.Count > 0 || (robot.Combat is CombatState combat && (combat.Order != CombatOrder.Idle || IsAutoFiring(robot, combat))))
        {
            return false;
        }

        return !(robot.IsDamaged && IsWithinOwnHqHealRange(robot));
    }

    /// <summary>True when <paramref name="other"/> is a live, moving Robot on <paramref name="robot"/>'s Team.</summary>
    private bool IsMovingTeammate(RobotState robot, RobotState other) =>
        other != robot && other.IsAlive && other.Mover.IsMoving && MatchFormats.AreAllies(Settings.Format, robot.Side, other.Side);

    /// <summary>
    /// True when a held-up moving teammate touches <paramref name="robot"/>, or presses towards it
    /// with its path running through where it stands. One that gets past by avoidance's nudge alone
    /// does not need the space.
    /// </summary>
    private bool IsInTeammatesWay(RobotState robot)
    {
        MatchRulesRecord rules = Definitions.Rules;
        foreach (RobotState other in _robots)
        {
            if (!IsMovingTeammate(robot, other) || !IsHeldUp(other))
            {
                continue;
            }

            float touching = RadiusOf(robot) + RadiusOf(other);
            float apart = RobotMover.FlatDistance(robot.Position, other.Position);
            if (apart < touching + rules.StepAsideTouchingMargin
                || (apart < touching + rules.StepAsideContactMargin && other.Mover.DistanceToRemainingPath(robot.Position) < touching))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The nearest free place for <paramref name="robot"/> to step aside to, and the path there: in
    /// the open, clear of other Robots, of where moving ones are going and of the places taken this
    /// tick (<paramref name="claims"/>), clear of the paths of moving teammates nearby, and a short
    /// walk away that passes none of them. Among places equally near, the one furthest from those
    /// paths. A place must also keep clear of <paramref name="keepOut"/> when given (a site's
    /// footprint and its clearance ring, #54), and only the Robots <paramref name="counts"/> accepts
    /// stand in the way when given (those a placing Side sees).
    /// </summary>
    private bool TryFindStepAsidePlace(
        RobotState robot, List<Vector3> claims, SiteArea? keepOut, System.Func<RobotState, bool>? counts, out Vector3 place, out Vector3[] path)
    {
        MatchRulesRecord rules = Definitions.Rules;
        place = robot.Position;
        path = [];
        float radius = RadiusOf(robot);
        _movingTeammates.Clear();
        foreach (RobotState other in _robots)
        {
            if (IsMovingTeammate(robot, other) && RobotMover.FlatDistance(robot.Position, other.Position) < rules.StepAsideLookout)
            {
                _movingTeammates.Add(other);
            }
        }

        foreach (float ring in rules.StepAsideRings)
        {
            _stepAsideCandidates.Clear();
            for (int i = 0; i < rules.StepAsideAngleSteps; i++)
            {
                Vector3 candidate = robot.Position + (Heading(i, rules.StepAsideAngleSteps) * ring);
                if (!TrySampleNavMesh(candidate, 3f * StepAsideOnNavMesh, out Vector3 sampled)
                    || RobotMover.FlatDistance(sampled, candidate) > StepAsideOnNavMesh
                    || (keepOut is SiteArea area && area.DistanceTo(sampled) <= radius + area.Padding + rules.StepAsideClearance)
                    || !IsFreeOfRobots(robot, sampled, radius, claims, counts)
                    || !IsInTheOpen(sampled, radius))
                {
                    continue;
                }

                float clearOfPaths = float.MaxValue;
                foreach (RobotState other in _movingTeammates)
                {
                    clearOfPaths = SimMath.Min(clearOfPaths, other.Mover.DistanceToRemainingPath(sampled) - RadiusOf(other));
                }

                if (clearOfPaths >= radius + rules.StepAsideClearance)
                {
                    _stepAsideCandidates.Add((clearOfPaths, sampled));
                }
            }

            // Furthest from the paths first; the sort is stable, so ties keep their heading order.
            _stepAsideCandidates.Sort(static (a, b) => b.ClearOfPaths.CompareTo(a.ClearOfPaths));
            foreach ((_, Vector3 candidate) in _stepAsideCandidates)
            {
                Vector3[] found = FindPath(robot.Position, candidate);
                if (found.Length > 0 && RobotMover.FlatDistance(found[^1], candidate) <= StepAsideOnNavMesh
                    && PathLength(robot.Position, found) <= ring * rules.StepAsideDetour
                    && IsPathClearOfMovingTeammates(robot, found))
                {
                    place = candidate;
                    path = found;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The ground-plane unit heading <paramref name="step"/> of <paramref name="steps"/> round a circle.</summary>
    private static Vector3 Heading(int step, int steps)
    {
        double angle = step * (2.0 * SimMath.Pi / steps);
        return new Vector3((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle));
    }

    /// <summary>
    /// True when a Robot of <paramref name="radius"/> fits at <paramref name="point"/>, and open
    /// ground reaches the rules' open reach from it on at least one side of every heading: beside a
    /// wall is in the open, in a narrow gap is not. Footprints cut the navmesh at their bare size
    /// while avoidance keeps a Robot its radius off them, so the radius is checked here.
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
    /// True when <paramref name="point"/> keeps clear of every other Robot <paramref name="counts"/>
    /// accepts (every one when null), where moving ones are going, and the places in <paramref name="claims"/>.
    /// </summary>
    private bool IsFreeOfRobots(RobotState robot, Vector3 point, float radius, List<Vector3> claims, System.Func<RobotState, bool>? counts)
    {
        float clearance = Definitions.Rules.StepAsideClearance;
        foreach (RobotState other in _robots)
        {
            if (other == robot || !other.IsAlive || (counts != null && !counts(other)))
            {
                continue;
            }

            float apart = radius + RadiusOf(other) + clearance;
            if (RobotMover.FlatDistance(point, other.Position) < apart
                || (other.Mover.IsMoving && RobotMover.FlatDistance(point, other.Mover.Destination) < apart))
            {
                return false;
            }
        }

        foreach (Vector3 claimed in claims)
        {
            if (RobotMover.FlatDistance(point, claimed) < (2f * radius) + clearance)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="path"/> from where <paramref name="robot"/> stands passes no moving teammate nearby: it does not walk into the Robots it makes way for.</summary>
    private bool IsPathClearOfMovingTeammates(RobotState robot, Vector3[] path)
    {
        float radius = RadiusOf(robot);
        foreach (RobotState other in _movingTeammates)
        {
            float touching = radius + RadiusOf(other);
            Vector3 from = robot.Position;
            foreach (Vector3 waypoint in path)
            {
                if (RobotMover.FlatDistanceToSegment(other.Position, from, waypoint) < touching)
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
            length += RobotMover.FlatDistance(from, waypoint);
            from = waypoint;
        }

        return length;
    }

    private float RadiusOf(RobotState robot) => robot.Radius > 0f ? robot.Radius : Definitions.Rules.FallbackRobotRadius;
}
