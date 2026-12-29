using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// Deterministic Unit avoidance, resolved inside the simulation tick (ADR 0009, spike #127): RVO2's
/// ORCA with walls from footprints and the terrain (ADR 0015). Each tick the match adds every
/// Unit, then <see cref="Resolve"/> computes every moving agent's new velocity from last tick's
/// positions and velocities (a Jacobi step) before applying any of them; standing agents, with no
/// preferred velocity, make way for moving ones of their own Team. Of teammates in each other's way, one that is held up
/// goes first before those who stand or have a longer way left: with nobody first, a crowd in front of a gap holds itself up like the stones of an arch (#308). It runs on one thread, orders agents by entity id, and takes neighbours and
/// walls nearest first with ties broken by id and wall order, so the same inputs always give
/// bit-identical velocities.
/// </summary>
public sealed class UnitAvoidance
{
    private const float TieEpsilon = 1e-4f;

    private readonly AvoidanceTuning _tuning;
    private readonly List<AvoidanceAgent> _agents = new();
    private readonly AvoidanceWalls _walls = new();
    private readonly List<OrcaLine> _lines = new();
    private readonly List<OrcaLine> _projectedLines = new();
    private readonly List<(float DistanceSquared, int Index)> _nearWalls = new();
    private readonly List<(float DistanceSquared, int Index)> _neighbours = new();
    private Vector2[] _nextVelocity = Array.Empty<Vector2>();
    private int[] _agentCell = Array.Empty<int>();
    private int[] _cellStart = Array.Empty<int>();
    private int[] _cellAgents = Array.Empty<int>();
    private int[] _cellFill = Array.Empty<int>();
    private Vector2 _gridOrigin;
    private int _gridWidth;
    private int _gridHeight;

    public UnitAvoidance(AvoidanceTuning tuning)
    {
        if (tuning.NeighbourDistance <= 0f || tuning.TimeHorizon <= 0f || tuning.WallTimeHorizon <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), "Avoidance needs a positive neighbour distance and time horizons.");
        }

        _tuning = tuning;
    }

    /// <summary>
    /// Sets the terrain's walls (Cliffs, the Map's edge, Obstacles), already eroded by the agent
    /// radius when the navmesh was baked: they keep a Unit's centre on the walkable side, so Ramps
    /// don't narrow twice. They never change during a match.
    /// </summary>
    public void SetTerrainWalls(IReadOnlyList<NavWall> walls) => _walls.SetTerrain(walls);

    /// <summary>
    /// Sets the footprints (buildings, Construction sites, Deposits) in entity-id order. They cut
    /// the navmesh at their bare size, so their walls keep a Unit's radius clear, less the tuning's slack.
    /// </summary>
    public void SetFootprints(IEnumerable<NavFootprint> footprints) => _walls.SetFootprints(footprints);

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
    /// Gives every agent this tick's velocity in <see cref="AvoidanceAgent.Velocity"/>: its preferred
    /// velocity bent around its neighbours and walls. Agents that aren't moving prefer to stand still.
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
            _nextVelocity[i] = ResolveVelocity(i, tickSeconds);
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
        if (self.IsRooted)
        {
            return Vector2.Zero;
        }

        OrcaVector position = ToOrca(self.Position);
        OrcaVector velocity = ToOrca(self.Velocity);
        _lines.Clear();

        // Walls first: they must hold even when the Units around leave no velocity that keeps clear of them all.
        float invWallHorizon = 1f / _tuning.WallTimeHorizon;
        OrcaVector preferred = ToOrca(self.PreferredVelocity);
        _walls.Near(position, (_tuning.WallTimeHorizon * self.MaxSpeed) + self.Radius, _nearWalls);
        foreach ((_, int wall) in _nearWalls)
        {
            bool isFootprint = wall < _walls.FootprintWallCount;
            float clearance = isFootprint ? SimMath.Max(self.Radius - _tuning.FootprintWallSlack, 0f) : 0f;
            Orca.AddWallLine(_lines, _walls[wall], position, velocity, clearance, invWallHorizon);
            if (isFootprint)
            {
                preferred = SlideRoundNearEnd(_walls[wall], position, preferred, self.Radius, clearance);
            }
        }

        int wallLines = _lines.Count;
        FindNeighbours(index);
        float invTimeHorizon = 1f / _tuning.TimeHorizon;
        float invTickSeconds = 1f / tickSeconds;
        foreach ((_, int j) in _neighbours)
        {
            AvoidanceAgent other = _agents[j];
            if (IsStandingEnemyOf(self, other))
            {
                // A standing Unit makes no way for a moving enemy, which takes the whole avoidance on itself.
                continue;
            }

            if (GoesFirst(self, other) && !IsPressedInto(self, other))
            {
                // The other makes way, as far as it has room to.
                continue;
            }

            OrcaVector relativePosition = ToOrca(other.Position) - position;
            if (relativePosition.LengthSquared < TieEpsilon * TieEpsilon)
            {
                // On the same spot: the tie direction says which way each of them goes.
                Vector2 away = TieBreakDirection(self.Id, other.Id);
                relativePosition = -TieEpsilon * new OrcaVector(away.X, away.Y);
            }

            // A standing Unit reads a moving one by where it wants to go, not by how it moves: one
            // pressing into it from a standstill then shoves it aside, rather than the two waiting on
            // each other for ever.
            Vector2 otherVelocity = !self.IsMoving && other.IsMoving ? other.PreferredVelocity : other.Velocity;
            _lines.Add(Orca.AgentLine(
                relativePosition, velocity, ToOrca(otherVelocity), (self.Radius + other.Radius) * _tuning.PairClearanceShare, invTimeHorizon, invTickSeconds, YieldShare(self, other)));
        }

        OrcaVector result = Orca.Solve(_lines, _projectedLines, wallLines, self.MaxSpeed, preferred);
        return new Vector2(result.X, result.Y);
    }

    /// <summary>
    /// Turns the part of <paramref name="preferred"/> heading into footprint wall <paramref name="wall"/>
    /// along it, towards its near end, when the Unit is close to the wall and within
    /// <paramref name="clearance"/> of that end. Close is within <paramref name="radius"/> of where the
    /// wall stops it, since a Unit at rest against a wall is a whole clearance away from it. A path runs at no clearance, so it can graze a
    /// footprint's corner and lead a Unit straight into the face beyond it. ORCA alone slides a Unit
    /// along a face only as far as its preferred velocity leans that way, which is next to nothing
    /// when the Unit heads squarely into the face, so it stops there for good.
    /// </summary>
    private static OrcaVector SlideRoundNearEnd(OrcaWall wall, OrcaVector position, OrcaVector preferred, float radius, float clearance)
    {
        // The wall's walkable side is on its right.
        OrcaVector outward = new(wall.Direction.Y, -wall.Direction.X);
        float into = preferred * outward;
        OrcaVector offset = position - wall.Start;
        if (into >= 0f || offset * outward >= clearance + radius)
        {
            return preferred;
        }

        float along = offset * wall.Direction;
        float length = (wall.End - wall.Start) * wall.Direction;
        if (along > -clearance && along < clearance)
        {
            return preferred + into * wall.Direction;
        }

        if (along > length - clearance && along < length + clearance)
        {
            return preferred - into * wall.Direction;
        }

        return preferred;
    }

    /// <summary>Fills <see cref="_neighbours"/> with the nearest agents within the neighbour distance, nearest first, ties by id.</summary>
    private void FindNeighbours(int index)
    {
        _neighbours.Clear();
        AvoidanceAgent self = _agents[index];
        float rangeSquared = _tuning.NeighbourDistance * _tuning.NeighbourDistance;
        (int cx, int cz) = CellOf(self.Position);
        for (int z = SimMath.Max(0, cz - 1); z <= SimMath.Min(_gridHeight - 1, cz + 1); z++)
        {
            for (int x = SimMath.Max(0, cx - 1); x <= SimMath.Min(_gridWidth - 1, cx + 1); x++)
            {
                int c = z * _gridWidth + x;
                for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                {
                    int j = _cellAgents[k];
                    if (j == index)
                    {
                        continue;
                    }

                    float distanceSquared = SimMath.LengthSquared(FlatVectors.Subtract(_agents[j].Position, self.Position));
                    if (distanceSquared >= rangeSquared)
                    {
                        continue;
                    }

                    int at = _neighbours.Count;
                    while (at > 0 && (_neighbours[at - 1].DistanceSquared > distanceSquared
                        || (_neighbours[at - 1].DistanceSquared == distanceSquared && _neighbours[at - 1].Index > j)))
                    {
                        at--;
                    }

                    if (at < _tuning.MaxNeighbours)
                    {
                        _neighbours.Insert(at, (distanceSquared, j));
                        if (_neighbours.Count > _tuning.MaxNeighbours)
                        {
                            _neighbours.RemoveAt(_tuning.MaxNeighbours);
                        }
                    }
                }
            }
        }
    }

    private static OrcaVector ToOrca(Vector2 v) => new(v.X, v.Y);

    /// <summary>
    /// How much of a near miss or overlap <paramref name="self"/> takes on: its ORCA responsibility,
    /// split by Priority. A moving agent does less of it than a standing one it meets, so the
    /// standing one makes way; but all of it when the standing one is an enemy, which does not, or when
    /// the other one goes first.
    /// </summary>
    private static float YieldShare(AvoidanceAgent self, AvoidanceAgent other)
    {
        if (other.IsRooted || IsStandingEnemyOf(other, self) || GoesFirst(other, self))
        {
            return 1f;
        }

        float total = self.Priority + other.Priority;
        return total > 0f ? other.Priority / total : 0.5f;
    }

    /// <summary>True when <paramref name="standing"/> stands still and <paramref name="moving"/> is a moving enemy: the standing one makes no way for it.</summary>
    private static bool IsStandingEnemyOf(AvoidanceAgent standing, AvoidanceAgent moving) =>
        !standing.IsMoving && moving.IsMoving && standing.Team != moving.Team;

    /// <summary>
    /// True when <paramref name="agent"/> is held up and has a shorter way left than its teammate
    /// <paramref name="other"/>, who then does all of the avoidance. In a gap that lets out whoever is furthest through.
    /// </summary>
    private static bool GoesFirst(AvoidanceAgent agent, AvoidanceAgent other) =>
        agent.IsHeldUp && agent.Team == other.Team && agent.PathLeft is float left && other.PathLeft is float othersLeft
        && (left < othersLeft || (left == othersLeft && agent.Id.CompareTo(other.Id) < 0));

    /// <summary>True when the two overlap by more than one that goes first may press into the other, which has no room to make way.</summary>
    private bool IsPressedInto(AvoidanceAgent self, AvoidanceAgent other)
    {
        float apart = ((self.Radius + other.Radius) * _tuning.PairClearanceShare) - _tuning.GoFirstOverlap;
        return SimMath.LengthSquared(FlatVectors.Subtract(other.Position, self.Position)) <= apart * apart;
    }

    /// <summary>A fixed direction for two agents on the same spot, opposite for each of them.</summary>
    private static Vector2 TieBreakDirection(EntityId selfId, EntityId otherId)
    {
        return selfId.CompareTo(otherId) < 0 ? new Vector2(1f, 0f) : new Vector2(-1f, 0f);
    }
}
