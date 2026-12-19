using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// Deterministic Robot avoidance, resolved inside the simulation tick (ADR 0009, spike #127).
/// Each tick the match adds every Robot, then <see cref="Resolve"/> computes every moving agent's
/// new velocity from last tick's positions and velocities (a Jacobi step) before applying any of
/// them. It runs on one thread, orders agents by entity id and visits neighbours through a grid whose
/// cells list agents in ascending id, so the same inputs always give bit-identical velocities.
/// </summary>
public sealed class RobotAvoidance
{
    private const float TieEpsilon = 1e-4f;

    private readonly AvoidanceTuning _tuning;
    private readonly List<AvoidanceAgent> _agents = new();
    private Vector2[] _nextVelocity = Array.Empty<Vector2>();
    private int[] _agentCell = Array.Empty<int>();
    private int[] _cellStart = Array.Empty<int>();
    private int[] _cellAgents = Array.Empty<int>();
    private int[] _cellFill = Array.Empty<int>();
    private Vector2 _gridOrigin;
    private int _gridWidth;
    private int _gridHeight;

    public RobotAvoidance(AvoidanceTuning tuning)
    {
        if (tuning.NeighbourDistance <= 0f || tuning.TimeHorizon <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), "Avoidance needs a positive neighbour distance and time horizon.");
        }

        _tuning = tuning;
    }

    /// <summary>The agents of this tick, in ascending id once resolved.</summary>
    public IReadOnlyList<AvoidanceAgent> Agents => _agents;

    /// <summary>Forgets last tick's agents; the agents keep their own velocities.</summary>
    public void Clear() => _agents.Clear();

    public void Add(AvoidanceAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        _agents.Add(agent);
    }

    /// <summary>
    /// Gives every moving agent this tick's velocity in <see cref="AvoidanceAgent.Velocity"/>:
    /// its preferred velocity bent around its neighbours. Agents that aren't moving get zero.
    /// Positions are left for the caller to advance.
    /// </summary>
    public void Resolve(float tickSeconds)
    {
        if (tickSeconds <= 0f)
        {
            return;
        }

        _agents.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        if (_nextVelocity.Length < _agents.Count)
        {
            _nextVelocity = new Vector2[_agents.Count];
            _agentCell = new int[_agents.Count];
            _cellAgents = new int[_agents.Count];
        }

        BuildGrid();
        for (int i = 0; i < _agents.Count; i++)
        {
            _nextVelocity[i] = _agents[i].IsMoving ? ResolveVelocity(i, tickSeconds) : ResolveShove(i, tickSeconds);
        }

        for (int i = 0; i < _agents.Count; i++)
        {
            _agents[i].Velocity = _nextVelocity[i];
        }
    }

    /// <summary>Buckets agents into square cells one neighbour distance wide, ascending id per cell.</summary>
    private void BuildGrid()
    {
        if (_agents.Count == 0)
        {
            _gridWidth = 0;
            _gridHeight = 0;
            return;
        }

        Vector2 min = _agents[0].Position;
        Vector2 max = min;
        foreach (AvoidanceAgent agent in _agents)
        {
            min = new Vector2(SimMath.Min(min.X, agent.Position.X), SimMath.Min(min.Y, agent.Position.Y));
            max = new Vector2(SimMath.Max(max.X, agent.Position.X), SimMath.Max(max.Y, agent.Position.Y));
        }

        float cell = _tuning.NeighbourDistance;
        _gridOrigin = min;
        _gridWidth = (int)((max.X - min.X) / cell) + 1;
        _gridHeight = (int)((max.Y - min.Y) / cell) + 1;
        int cellCount = _gridWidth * _gridHeight;
        if (_cellStart.Length < cellCount + 1)
        {
            _cellStart = new int[cellCount + 1];
            _cellFill = new int[cellCount];
        }
        Array.Clear(_cellStart, 0, cellCount + 1);

        for (int i = 0; i < _agents.Count; i++)
        {
            (int cx, int cz) = CellOf(_agents[i].Position);
            _agentCell[i] = cz * _gridWidth + cx;
            _cellStart[_agentCell[i] + 1]++;
        }

        for (int c = 0; c < cellCount; c++)
        {
            _cellStart[c + 1] += _cellStart[c];
        }

        // A counting sort: filling in ascending agent index keeps each cell in ascending id.
        Array.Copy(_cellStart, _cellFill, cellCount);
        for (int i = 0; i < _agents.Count; i++)
        {
            _cellAgents[_cellFill[_agentCell[i]]++] = i;
        }
    }

    private (int X, int Z) CellOf(Vector2 position)
    {
        float cell = _tuning.NeighbourDistance;
        int cx = SimMath.Clamp((int)((position.X - _gridOrigin.X) / cell), 0, _gridWidth - 1);
        int cz = SimMath.Clamp((int)((position.Y - _gridOrigin.Y) / cell), 0, _gridHeight - 1);
        return (cx, cz);
    }

    private Vector2 ResolveVelocity(int index, float tickSeconds)
    {
        AvoidanceAgent self = _agents[index];
        Vector2 steer = Vector2.Zero;
        (int cx, int cz) = CellOf(self.Position);
        for (int z = SimMath.Max(0, cz - 1); z <= SimMath.Min(_gridHeight - 1, cz + 1); z++)
        {
            for (int x = SimMath.Max(0, cx - 1); x <= SimMath.Min(_gridWidth - 1, cx + 1); x++)
            {
                int c = z * _gridWidth + x;
                for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                {
                    int j = _cellAgents[k];
                    if (j != index)
                    {
                        steer = FlatVectors.Add(steer, SteerAway(self, _agents[j], tickSeconds));
                    }
                }
            }
        }

        return FlatVectors.LimitLength(FlatVectors.Add(self.PreferredVelocity, steer), self.MaxSpeed);
    }

    /// <summary>
    /// How far an agent standing still is shoved this tick: it gives way to the Robots pressing into
    /// it, so a moving Robot can push through a crowd of idle ones instead of being walled in.
    /// </summary>
    private Vector2 ResolveShove(int index, float tickSeconds)
    {
        AvoidanceAgent self = _agents[index];
        Vector2 shove = Vector2.Zero;
        (int cx, int cz) = CellOf(self.Position);
        for (int z = SimMath.Max(0, cz - 1); z <= SimMath.Min(_gridHeight - 1, cz + 1); z++)
        {
            for (int x = SimMath.Max(0, cx - 1); x <= SimMath.Min(_gridWidth - 1, cx + 1); x++)
            {
                int c = z * _gridWidth + x;
                for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                {
                    int j = _cellAgents[k];
                    if (j != index)
                    {
                        shove = FlatVectors.Add(shove, Overlap(self, _agents[j], tickSeconds));
                    }
                }
            }
        }

        return FlatVectors.LimitLength(shove, self.MaxSpeed);
    }

    /// <summary>The share of an overlap with <paramref name="other"/> that <paramref name="self"/> undoes this tick.</summary>
    private Vector2 Overlap(AvoidanceAgent self, AvoidanceAgent other, float tickSeconds)
    {
        Vector2 offset = FlatVectors.Subtract(self.Position, other.Position);
        float distance = SimMath.Length(offset);
        float minDistance = self.Radius + other.Radius;
        if (distance >= minDistance)
        {
            return Vector2.Zero;
        }

        Vector2 away = distance > TieEpsilon ? FlatVectors.Divide(offset, distance) : TieBreakDirection(self.Id, other.Id);
        return FlatVectors.Scale(FlatVectors.Scale(FlatVectors.Scale(away, (minDistance - distance) / tickSeconds), YieldShare(self, other)), _tuning.SeparationWeight);
    }

    /// <summary>How <paramref name="self"/> steers to keep clear of <paramref name="other"/> this tick.</summary>
    private Vector2 SteerAway(AvoidanceAgent self, AvoidanceAgent other, float tickSeconds)
    {
        Vector2 offset = FlatVectors.Subtract(self.Position, other.Position);
        float distance = SimMath.Length(offset);
        if (distance > _tuning.NeighbourDistance)
        {
            return Vector2.Zero;
        }

        float share = YieldShare(self, other);
        float minDistance = self.Radius + other.Radius;
        if (distance < minDistance)
        {
            // Already overlapping: push apart, each side taking its share of the overlap.
            Vector2 away = distance > TieEpsilon ? FlatVectors.Divide(offset, distance) : TieBreakDirection(self.Id, other.Id);
            return FlatVectors.Scale(FlatVectors.Scale(FlatVectors.Scale(away, (minDistance - distance) / tickSeconds), share), _tuning.SeparationWeight);
        }

        Vector2 relativeVelocity = FlatVectors.Subtract(self.Velocity, other.Velocity);
        float closingSpeedSquared = SimMath.LengthSquared(relativeVelocity);
        if (closingSpeedSquared < 1e-6f)
        {
            return Vector2.Zero;
        }

        float timeToClosest = -FlatVectors.Dot(offset, relativeVelocity) / closingSpeedSquared;
        if (timeToClosest <= 0f || timeToClosest > _tuning.TimeHorizon)
        {
            return Vector2.Zero;
        }

        Vector2 closest = FlatVectors.Add(offset, FlatVectors.Scale(relativeVelocity, timeToClosest));
        float missBy = SimMath.Length(closest);
        if (missBy >= minDistance)
        {
            return Vector2.Zero;
        }

        // On course to touch within the horizon: sidestep away from the predicted contact, harder
        // the sooner and the deeper it is.
        Vector2 sideways = missBy > TieEpsilon ? FlatVectors.Divide(closest, missBy) : RightOf(FlatVectors.Normalized(relativeVelocity), self.Id, other.Id);
        float urgency = (1f - timeToClosest / _tuning.TimeHorizon) * ((minDistance - missBy) / minDistance);
        return FlatVectors.Scale(sideways, self.MaxSpeed * urgency * share * _tuning.SideStepWeight);
    }

    /// <summary>
    /// How much of a near miss or overlap <paramref name="self"/> takes on. Two agents of the same
    /// kind (both moving, or both standing) split it by Priority. A moving agent dodges a standing
    /// one alone, but once they overlap the standing one is shoved by its share, so it gives way.
    /// </summary>
    private static float YieldShare(AvoidanceAgent self, AvoidanceAgent other)
    {
        if (self.IsMoving && !other.IsMoving)
        {
            return 1f;
        }

        float total = self.Priority + other.Priority;
        return total > 0f ? other.Priority / total : 0.5f;
    }

    /// <summary>A fixed direction for two agents on the same spot, opposite for each of them.</summary>
    private static Vector2 TieBreakDirection(EntityId selfId, EntityId otherId)
    {
        return selfId.CompareTo(otherId) < 0 ? new Vector2(1f, 0f) : new Vector2(-1f, 0f);
    }

    /// <summary>Head-on: both agents pass on their right; a standstill breaks the tie by id.</summary>
    private static Vector2 RightOf(Vector2 heading, EntityId selfId, EntityId otherId)
    {
        if (heading == Vector2.Zero)
        {
            return TieBreakDirection(selfId, otherId);
        }

        return new Vector2(heading.Y, -heading.X);
    }
}
