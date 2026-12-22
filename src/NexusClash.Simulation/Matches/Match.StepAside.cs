using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Stepping aside (#53): an Idle Robot, or one waiting at a Munitions Factory for Ammo, that stands
/// in the way of a held-up teammate pressing into it walks a short way to a free place in the open,
/// clear of the paths of the teammates moving nearby, and stays there. Avoidance alone only nudges
/// a standing Robot, which is not enough when a group crowds one spot, such as a Munitions Factory
/// it rearms at, or a gap. Only teammates make a Robot step aside, so enemies cannot push one off a
/// gap it holds; Robots fighting, gathering, building or recovering health never do.
/// </summary>
public sealed partial class Match
{
    /// <summary>A moving Robot slower than this share of its speed is held up: a teammate pressing in needs the space, and a Robot stepping aside gives up.</summary>
    private const float StepAsideHeldUpShare = 0.5f;

    /// <summary>How much further apart than touching a held-up teammate counts as pressing into a Robot on its path, in metres.</summary>
    private const float StepAsideContactMargin = 0.6f;

    /// <summary>
    /// How much further apart than touching counts as touching, in metres: a Robot touching a
    /// held-up teammate is in its way wherever it stands, since it can pin the teammate against a wall.
    /// </summary>
    private const float StepAsideTouchingMargin = 0.05f;

    /// <summary>How far a place to step aside to keeps clear of other Robots and their paths, beyond touching, in metres.</summary>
    private const float StepAsideClearance = 0.15f;

    /// <summary>How far a Robot looks for moving teammates whose paths a place to step aside to must keep clear of, in metres.</summary>
    private const float StepAsideLookout = 8f;

    /// <summary>How far a Robot is stopped short of the place it steps aside to, in metres.</summary>
    private const float StepAsideStoppingDistance = 0.2f;

    /// <summary>
    /// How far across open ground a place to step aside to reaches on both sides of every heading,
    /// in metres: a place in a gap one Build grid cell wide, with walls on two opposite sides, is no
    /// place to stand.
    /// </summary>
    private const float StepAsideOpenReach = 0.75f;

    /// <summary>How much longer than straight a path to a place to step aside to may be.</summary>
    private const float StepAsideDetour = 1.5f;

    /// <summary>How far away a Robot looks for a place to step aside to, nearest first, in metres.</summary>
    private static readonly ImmutableArray<float> _stepAsideRings = [0.75f, 1.25f, 1.75f, 2.5f, 3.5f, 5f];

    private const int StepAsideAngleSteps = 16;

    private readonly List<RobotState> _movingTeammates = new();
    private readonly List<Vector3> _stepAsideClaims = new();
    private readonly List<(float ClearOfPaths, Vector3 Place)> _stepAsideCandidates = new();

    /// <summary>
    /// In entity-id order, sends every Robot that stands in a pressing teammate's way to a place
    /// aside; places chosen earlier in the tick are taken, so Robots stepping aside together go to
    /// distinct places. A Robot held up stepping aside looks again when it is still in the way, and
    /// otherwise stops where it is.
    /// </summary>
    private void StepAsideForTeammates()
    {
        _stepAsideClaims.Clear();
        foreach (RobotState robot in _robots)
        {
            bool heldUpStepping = robot.IsAlive && robot.Mover.IsSteppingAside && IsHeldUp(robot);
            if (!heldUpStepping && !CanStepAside(robot))
            {
                continue;
            }

            if (IsInTeammatesWay(robot) && TryFindStepAsidePlace(robot, out Vector3 place, out Vector3[] path))
            {
                robot.Mover.StepAside(this, place, path, StepAsideStoppingDistance);
                _stepAsideClaims.Add(place);
            }
            else if (heldUpStepping)
            {
                robot.Mover.Stop(this);
            }
        }
    }

    private static bool IsHeldUp(RobotState robot)
    {
        float heldUp = robot.Speed * StepAsideHeldUpShare;
        return SimMath.LengthSquared(robot.Mover.Velocity) < heldUp * heldUp;
    }

    /// <summary>
    /// True for a standing Robot with nothing to do but stand: Idle, or waiting for Ammo at a
    /// Munitions Factory, which it still gets wherever it stands.
    /// </summary>
    private bool CanStepAside(RobotState robot)
    {
        if (!robot.IsAlive || !robot.Mover.NavigationEnabled || robot.Mover.IsMoving)
        {
            return false;
        }

        if (robot.Combat is CombatState { Order: CombatOrder.WaitingForAmmo })
        {
            return true;
        }

        return IsRobotIdle(robot.Id);
    }

    /// <summary>
    /// True when a held-up moving teammate touches <paramref name="robot"/>, or presses towards it
    /// with its path running through where it stands. One that gets past by avoidance's nudge alone
    /// does not need the space.
    /// </summary>
    private bool IsInTeammatesWay(RobotState robot)
    {
        foreach (RobotState other in _robots)
        {
            if (other == robot || !other.IsAlive || !other.Mover.IsMoving || !IsHeldUp(other)
                || !MatchFormats.AreAllies(Settings.Format, robot.Side, other.Side))
            {
                continue;
            }

            float touching = RadiusOf(robot) + RadiusOf(other);
            float apart = RobotMover.FlatDistance(robot.Position, other.Position);
            if (apart < touching + StepAsideTouchingMargin
                || (apart < touching + StepAsideContactMargin && DistanceToPath(robot.Position, other) < touching))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The nearest free place for <paramref name="robot"/> to step aside to, and the path there: in
    /// the open, clear of other Robots, of where moving ones are going and of the places taken this
    /// tick, clear of the paths of moving teammates nearby, and a short walk away that passes none of them. Among places
    /// equally near, the one furthest from those paths.
    /// </summary>
    private bool TryFindStepAsidePlace(RobotState robot, out Vector3 place, out Vector3[] path)
    {
        place = robot.Position;
        path = [];
        float radius = RadiusOf(robot);
        _movingTeammates.Clear();
        foreach (RobotState other in _robots)
        {
            if (other != robot && other.IsAlive && other.Mover.IsMoving && MatchFormats.AreAllies(Settings.Format, robot.Side, other.Side)
                && RobotMover.FlatDistance(robot.Position, other.Position) < StepAsideLookout)
            {
                _movingTeammates.Add(other);
            }
        }

        foreach (float ring in _stepAsideRings)
        {
            _stepAsideCandidates.Clear();
            for (int i = 0; i < StepAsideAngleSteps; i++)
            {
                Vector3 candidate = robot.Position + Heading(i, StepAsideAngleSteps) * ring;
                if (!TrySampleNavMesh(candidate, 0.3f, out Vector3 sampled)
                    || RobotMover.FlatDistance(sampled, candidate) > 0.1f
                    || !IsFreeOfRobots(robot, sampled, radius)
                    || !IsInTheOpen(sampled, radius))
                {
                    continue;
                }

                float clearOfPaths = float.MaxValue;
                foreach (RobotState other in _movingTeammates)
                {
                    clearOfPaths = SimMath.Min(clearOfPaths, DistanceToPath(sampled, other) - RadiusOf(other));
                }

                if (clearOfPaths >= radius + StepAsideClearance)
                {
                    _stepAsideCandidates.Add((clearOfPaths, sampled));
                }
            }

            // Furthest from the paths first; the sort is stable, so ties keep their heading order.
            _stepAsideCandidates.Sort(static (a, b) => b.ClearOfPaths.CompareTo(a.ClearOfPaths));
            foreach ((_, Vector3 candidate) in _stepAsideCandidates)
            {
                Vector3[] found = FindPath(robot.Position, candidate);
                if (found.Length > 0 && RobotMover.FlatDistance(found[^1], candidate) <= 0.1f
                    && PathLength(robot.Position, found) <= ring * StepAsideDetour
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
    /// ground reaches <see cref="StepAsideOpenReach"/> from it on at least one side of every heading:
    /// beside a wall is in the open, in a narrow gap is not. Footprints cut the navmesh at their
    /// bare size while avoidance keeps a Robot its radius off them, so the radius is checked here.
    /// </summary>
    private bool IsInTheOpen(Vector3 point, float radius)
    {
        const int headings = 8;
        for (int i = 0; i < headings; i++)
        {
            if (!Pathfinder.IsStraightWalkable(point, point + (Heading(i, headings) * (radius + StepAsideClearance))))
            {
                return false;
            }
        }

        for (int i = 0; i < headings / 2; i++)
        {
            Vector3 across = Heading(i, headings) * StepAsideOpenReach;
            if (!Pathfinder.IsStraightWalkable(point, point + across) && !Pathfinder.IsStraightWalkable(point, point - across))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="point"/> keeps clear of every other Robot, where moving ones are going, and the places taken this tick.</summary>
    private bool IsFreeOfRobots(RobotState robot, Vector3 point, float radius)
    {
        foreach (RobotState other in _robots)
        {
            if (other == robot || !other.IsAlive)
            {
                continue;
            }

            float apart = radius + RadiusOf(other) + StepAsideClearance;
            if (RobotMover.FlatDistance(point, other.Position) < apart
                || (other.Mover.IsMoving && RobotMover.FlatDistance(point, other.Mover.Destination) < apart))
            {
                return false;
            }
        }

        foreach (Vector3 claimed in _stepAsideClaims)
        {
            if (RobotMover.FlatDistance(point, claimed) < (2f * radius) + StepAsideClearance)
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
                if (DistanceToSegment(other.Position, from, waypoint) < touching)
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

    /// <summary>How close <paramref name="point"/> comes to what is left of moving Robot <paramref name="robot"/>'s path, from where it stands to its destination.</summary>
    private static float DistanceToPath(Vector3 point, RobotState robot)
    {
        Vector3 from = robot.Position;
        float nearest = float.MaxValue;
        foreach (Vector3 waypoint in robot.Mover.RemainingPath)
        {
            nearest = SimMath.Min(nearest, DistanceToSegment(point, from, waypoint));
            from = waypoint;
        }

        return SimMath.Min(nearest, DistanceToSegment(point, from, robot.Mover.Destination));
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 p = new(point.X - a.X, point.Z - a.Z);
        Vector2 ab = new(b.X - a.X, b.Z - a.Z);
        float lengthSquared = SimMath.LengthSquared(ab);
        float t = lengthSquared > 0f ? SimMath.Clamp(FlatVectors.Dot(p, ab) / lengthSquared, 0f, 1f) : 0f;
        return SimMath.Length(FlatVectors.Subtract(p, FlatVectors.Scale(ab, t)));
    }

    private float RadiusOf(RobotState robot) => robot.Radius > 0f ? robot.Radius : Definitions.Rules.FallbackRobotRadius;
}
