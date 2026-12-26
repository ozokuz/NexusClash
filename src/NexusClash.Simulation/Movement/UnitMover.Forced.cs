using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// A Unit under a <see cref="ForcedMove"/>. A push and a drag go through avoidance like a walk, so they
/// bend round other Units, and are held to the walkable ground step by step, so they end at a wall. A leap
/// takes no part in avoidance: nobody makes way for a Unit in the air.
/// </summary>
public sealed partial class UnitMover
{
    /// <summary>
    /// How far a Unit is shoved before it is put back onto the walkable ground, in metres: less than half
    /// the gap a Cliff or a building leaves in that ground, so the nearest of it is always on the near side.
    /// </summary>
    private const float LongestShove = 0.2f;

    /// <summary>Gives the agent this tick's velocity of a push or a drag; false when that is over, and the Unit goes on with its own move.</summary>
    private bool PrepareForced(Match match)
    {
        ForcedMove forced = _owner.Forced;
        Vector2 heading = new(forced.Way.X, forced.Way.Z);
        float speed = forced.Speed;
        float share = forced.Spend(TickRate.TickSeconds);
        if (forced.Kind == ForcedMoveKind.Push)
        {
            speed *= share;
        }
        else
        {
            // One that follows walks by itself, so what stops it from walking stops it here.
            speed = forced.IsFollowing && !_owner.CanAct ? 0f : speed;
            if (forced.IsDragOver || !match.TryGetUnit(forced.Puller, out UnitState puller) || !puller.IsAlive)
            {
                match.EndForcedMove(_owner);
                return false;
            }

            // Straight towards the other Unit, until they touch.
            Vector2 toPuller = new(puller.Position.X - _owner.Position.X, puller.Position.Z - _owner.Position.Z);
            float gap = SimMath.Length(toPuller) - puller.CollisionRadius - _agent.Radius;
            speed = SimMath.Clamp(gap / TickRate.TickSeconds, 0f, speed);
            heading = FlatVectors.Normalized(toPuller);
        }

        _agent.MaxSpeed = speed;
        _agent.PreferredVelocity = FlatVectors.Scale(heading, speed);
        _agent.IsMoving = true;
        _agent.Priority = MapAvoidancePriority(match.Definitions.Rules.MovingAvoidancePriority);
        return true;
    }

    private void ApplyForced(Match match, float tickSeconds)
    {
        ApplyShove(match, _agent.Velocity, tickSeconds);
        if (_owner.Forced.IsPushOver)
        {
            _agent.Velocity = Vector2.Zero;
            match.EndForcedMove(_owner);
        }
    }

    /// <summary>One tick of a leap: straight towards where it lands, whatever lies below.</summary>
    internal void ApplyLeap(Match match, float tickSeconds)
    {
        _agent.Velocity = Vector2.Zero;
        Vector3 position = _owner.Position;
        Vector3 to = _owner.Forced.Way;
        float left = FlatDistance(position, to);
        float step = _owner.Forced.Speed * tickSeconds;
        bool lands = left <= step + 1e-3f;

        // What it was to land on may have been built over meanwhile.
        Vector3 next = lands ? ClampToNavMesh(match, to) : Vector3.Lerp(position, to, step / left);
        next.Y = match.GroundHeightAt(next);
        _owner.Position = next;
        if (left > 1e-3f)
        {
            _owner.Yaw = (float)SimMath.Atan2(to.X - position.X, to.Z - position.Z);
        }

        match.KickInPassing(_owner, position);
        if (lands)
        {
            match.EndForcedMove(_owner);
        }
    }

    /// <summary>Finds the way to where the current move ends again, from where the Unit stands now; stops when there is none.</summary>
    internal void ResumeMove(Match match)
    {
        if (!_isMoving)
        {
            return;
        }

        if (!TryValidateDestination(match, _destination, out _, out Vector3[]? path))
        {
            Stop(match);
            return;
        }

        _path = path;
        _waypointIndex = 0;
        _hasStepped = false;
        _pathNavigationVersion = match.Pathfinder.NavigationVersion;
    }
}
