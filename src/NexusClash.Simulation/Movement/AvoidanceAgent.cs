using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// One Unit as <see cref="UnitAvoidance"/> sees it, on the ground plane (x, z). Its
/// <see cref="Velocity"/> carries over from tick to tick and is part of the simulation state.
/// </summary>
public sealed class AvoidanceAgent
{
    /// <summary>The Unit's entity id; agents resolve and visit neighbours in ascending id order.</summary>
    public EntityId Id { get; set; }

    public Vector2 Position { get; set; }

    /// <summary>
    /// The Unit's Team, by index. A standing agent makes way only for its own Team: a moving enemy
    /// goes round it as round a wall, so enemies cannot push a Unit off a gap it holds (#53).
    /// </summary>
    public int Team { get; set; }

    public float Radius { get; set; }

    public float MaxSpeed { get; set; }

    /// <summary>Who makes way between two moving agents: the higher Priority dodges less.</summary>
    public float Priority { get; set; } = 0.5f;

    /// <summary>
    /// True for an agent following a path. Agents that aren't moving stand still: moving agents
    /// steer around them.
    /// </summary>
    public bool IsMoving { get; set; }

    /// <summary>True for one that can't move at all: whoever meets it does all of the dodging.</summary>
    public bool IsRooted { get; set; }

    /// <summary>The path-following velocity the Unit wants this tick.</summary>
    public Vector2 PreferredVelocity { get; set; }

    /// <summary>The velocity avoidance gave it on the last resolved tick.</summary>
    public Vector2 Velocity { get; set; }
}
