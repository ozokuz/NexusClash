using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.Systems.Movement;

/// <summary>
/// Deterministic Robot avoidance, resolved inside the simulation tick (ADR 0009, spike #127).
/// Each tick the match adds every Robot, then <see cref="Resolve"/> computes every moving agent's
/// new velocity from last tick's positions and velocities (a Jacobi step) before applying any of
/// them. It runs on one thread, orders agents by NetId and visits neighbours through a grid whose
/// cells list agents in ascending NetId, so the same inputs always give bit-identical velocities.
/// </summary>
public sealed class RobotAvoidance
{
    private const float TieEpsilon = 1e-4f;

    private readonly AvoidanceTuning tuning;
    private readonly List<AvoidanceAgent> agents = new();
    private Vector2[] nextVelocity = Array.Empty<Vector2>();
    private int[] agentCell = Array.Empty<int>();
    private int[] cellStart = Array.Empty<int>();
    private int[] cellAgents = Array.Empty<int>();
    private int[] cellFill = Array.Empty<int>();
    private Vector2 gridOrigin;
    private int gridWidth;
    private int gridHeight;

    public RobotAvoidance(AvoidanceTuning tuning)
    {
        if (tuning.NeighbourDistance <= 0f || tuning.TimeHorizon <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), "Avoidance needs a positive neighbour distance and time horizon.");
        }

        this.tuning = tuning;
    }

    /// <summary>The agents of this tick, in ascending NetId once resolved.</summary>
    public IReadOnlyList<AvoidanceAgent> Agents => agents;

    /// <summary>Forgets last tick's agents; the agents keep their own velocities.</summary>
    public void Clear() => agents.Clear();

    public void Add(AvoidanceAgent agent)
    {
        ArgumentNullException.ThrowIfNull(agent);
        agents.Add(agent);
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

        agents.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        if (nextVelocity.Length < agents.Count)
        {
            nextVelocity = new Vector2[agents.Count];
            agentCell = new int[agents.Count];
            cellAgents = new int[agents.Count];
        }

        BuildGrid();
        for (int i = 0; i < agents.Count; i++)
        {
            nextVelocity[i] = agents[i].IsMoving ? ResolveVelocity(i, tickSeconds) : ResolveShove(i, tickSeconds);
        }

        for (int i = 0; i < agents.Count; i++)
        {
            agents[i].Velocity = nextVelocity[i];
        }
    }

    /// <summary>Buckets agents into square cells one neighbour distance wide, ascending NetId per cell.</summary>
    private void BuildGrid()
    {
        if (agents.Count == 0)
        {
            gridWidth = 0;
            gridHeight = 0;
            return;
        }

        Vector2 min = agents[0].Position;
        Vector2 max = min;
        foreach (AvoidanceAgent agent in agents)
        {
            min = new Vector2(Mathf.Min(min.X, agent.Position.X), Mathf.Min(min.Y, agent.Position.Y));
            max = new Vector2(Mathf.Max(max.X, agent.Position.X), Mathf.Max(max.Y, agent.Position.Y));
        }

        float cell = tuning.NeighbourDistance;
        gridOrigin = min;
        gridWidth = (int)((max.X - min.X) / cell) + 1;
        gridHeight = (int)((max.Y - min.Y) / cell) + 1;
        int cellCount = gridWidth * gridHeight;
        if (cellStart.Length < cellCount + 1)
        {
            cellStart = new int[cellCount + 1];
            cellFill = new int[cellCount];
        }
        Array.Clear(cellStart, 0, cellCount + 1);

        for (int i = 0; i < agents.Count; i++)
        {
            (int cx, int cz) = CellOf(agents[i].Position);
            agentCell[i] = cz * gridWidth + cx;
            cellStart[agentCell[i] + 1]++;
        }

        for (int c = 0; c < cellCount; c++)
        {
            cellStart[c + 1] += cellStart[c];
        }

        // A counting sort: filling in ascending agent index keeps each cell in ascending NetId.
        Array.Copy(cellStart, cellFill, cellCount);
        for (int i = 0; i < agents.Count; i++)
        {
            cellAgents[cellFill[agentCell[i]]++] = i;
        }
    }

    private (int X, int Z) CellOf(Vector2 position)
    {
        float cell = tuning.NeighbourDistance;
        int cx = Math.Clamp((int)((position.X - gridOrigin.X) / cell), 0, gridWidth - 1);
        int cz = Math.Clamp((int)((position.Y - gridOrigin.Y) / cell), 0, gridHeight - 1);
        return (cx, cz);
    }

    private Vector2 ResolveVelocity(int index, float tickSeconds)
    {
        AvoidanceAgent self = agents[index];
        Vector2 steer = Vector2.Zero;
        (int cx, int cz) = CellOf(self.Position);
        for (int z = Math.Max(0, cz - 1); z <= Math.Min(gridHeight - 1, cz + 1); z++)
        {
            for (int x = Math.Max(0, cx - 1); x <= Math.Min(gridWidth - 1, cx + 1); x++)
            {
                int c = z * gridWidth + x;
                for (int k = cellStart[c]; k < cellStart[c + 1]; k++)
                {
                    int j = cellAgents[k];
                    if (j != index)
                    {
                        steer += SteerAway(self, agents[j], tickSeconds);
                    }
                }
            }
        }

        return (self.PreferredVelocity + steer).LimitLength(self.MaxSpeed);
    }

    /// <summary>
    /// How far an agent standing still is shoved this tick: it gives way to the Robots pressing into
    /// it, so a moving Robot can push through a crowd of idle ones instead of being walled in.
    /// </summary>
    private Vector2 ResolveShove(int index, float tickSeconds)
    {
        AvoidanceAgent self = agents[index];
        Vector2 shove = Vector2.Zero;
        (int cx, int cz) = CellOf(self.Position);
        for (int z = Math.Max(0, cz - 1); z <= Math.Min(gridHeight - 1, cz + 1); z++)
        {
            for (int x = Math.Max(0, cx - 1); x <= Math.Min(gridWidth - 1, cx + 1); x++)
            {
                int c = z * gridWidth + x;
                for (int k = cellStart[c]; k < cellStart[c + 1]; k++)
                {
                    int j = cellAgents[k];
                    if (j != index)
                    {
                        shove += Overlap(self, agents[j], tickSeconds);
                    }
                }
            }
        }

        return shove.LimitLength(self.MaxSpeed);
    }

    /// <summary>The share of an overlap with <paramref name="other"/> that <paramref name="self"/> undoes this tick.</summary>
    private Vector2 Overlap(AvoidanceAgent self, AvoidanceAgent other, float tickSeconds)
    {
        Vector2 offset = self.Position - other.Position;
        float distance = offset.Length();
        float minDistance = self.Radius + other.Radius;
        if (distance >= minDistance)
        {
            return Vector2.Zero;
        }

        Vector2 away = distance > TieEpsilon ? offset / distance : TieBreakDirection(self.NetId, other.NetId);
        return away * ((minDistance - distance) / tickSeconds) * YieldShare(self, other) * tuning.SeparationWeight;
    }

    /// <summary>How <paramref name="self"/> steers to keep clear of <paramref name="other"/> this tick.</summary>
    private Vector2 SteerAway(AvoidanceAgent self, AvoidanceAgent other, float tickSeconds)
    {
        Vector2 offset = self.Position - other.Position;
        float distance = offset.Length();
        if (distance > tuning.NeighbourDistance)
        {
            return Vector2.Zero;
        }

        float share = YieldShare(self, other);
        float minDistance = self.Radius + other.Radius;
        if (distance < minDistance)
        {
            // Already overlapping: push apart, each side taking its share of the overlap.
            Vector2 away = distance > TieEpsilon ? offset / distance : TieBreakDirection(self.NetId, other.NetId);
            return away * ((minDistance - distance) / tickSeconds) * share * tuning.SeparationWeight;
        }

        Vector2 relativeVelocity = self.Velocity - other.Velocity;
        float closingSpeedSquared = relativeVelocity.LengthSquared();
        if (closingSpeedSquared < 1e-6f)
        {
            return Vector2.Zero;
        }

        float timeToClosest = -offset.Dot(relativeVelocity) / closingSpeedSquared;
        if (timeToClosest <= 0f || timeToClosest > tuning.TimeHorizon)
        {
            return Vector2.Zero;
        }

        Vector2 closest = offset + relativeVelocity * timeToClosest;
        float missBy = closest.Length();
        if (missBy >= minDistance)
        {
            return Vector2.Zero;
        }

        // On course to touch within the horizon: sidestep away from the predicted contact, harder
        // the sooner and the deeper it is.
        Vector2 sideways = missBy > TieEpsilon ? closest / missBy : RightOf(relativeVelocity.Normalized(), self.NetId, other.NetId);
        float urgency = (1f - timeToClosest / tuning.TimeHorizon) * ((minDistance - missBy) / minDistance);
        return sideways * (self.MaxSpeed * urgency * share * tuning.SideStepWeight);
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
    private static Vector2 TieBreakDirection(int selfId, int otherId)
    {
        return selfId < otherId ? Vector2.Right : Vector2.Left;
    }

    /// <summary>Head-on: both agents pass on their right; a standstill breaks the tie by NetId.</summary>
    private static Vector2 RightOf(Vector2 heading, int selfId, int otherId)
    {
        if (heading == Vector2.Zero)
        {
            return TieBreakDirection(selfId, otherId);
        }

        return new Vector2(heading.Y, -heading.X);
    }
}
