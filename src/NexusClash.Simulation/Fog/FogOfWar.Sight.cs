using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Fog;

/// <summary>Sight: who sees what from where, and the cells each Team's sight covers.</summary>
public sealed partial class FogOfWar
{
    /// <summary>Sight the match does not hold yet (a LAN Guest's proxies), until #24.</summary>
    public IInterimSightSources? UnboundSight { get; set; }

    /// <summary>True when <paramref name="viewer"/>'s Team sees <paramref name="position"/> now.</summary>
    public bool IsVisible(SideId viewer, Vector3 position)
    {
        if (!Enabled)
        {
            return true;
        }

        List<SightSource> sources = TeamSources(viewer);
        foreach (SightSource source in sources)
        {
            if (WithinRange(source, position, source.Range) && HasLineOfSight(source.Position, position))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="viewer"/>'s Team sees Robot or building <paramref name="target"/>
    /// now: its own Team's always, an enemy when a timed reveal shows it or a sight source reaches
    /// its edge with nothing uphill in the way.
    /// </summary>
    public bool IsVisibleTo(SideId viewer, EntityId target)
    {
        Vector3 center;
        Func<Vector3, Vector3> edge;
        if (_match.TryGetRobot(target, out RobotState robot) && robot.IsAlive)
        {
            if (!Enabled || AreAllies(robot.Side, viewer))
            {
                return true;
            }

            center = robot.Position;
            edge = robot.ClosestEdgePoint;
        }
        else if (_match.TryGetBuilding(target, out BuildingState building) && building.IsAlive)
        {
            if (!Enabled || AreAllies(building.Side, viewer))
            {
                return true;
            }

            center = building.Position;
            Vector2 half = building.Footprint * 0.5f;
            edge = from => ClampToRect(from, center, half);
        }
        else
        {
            return false;
        }

        if (TeamOf(viewer).Reveals.TryGetValue(target, out float remaining) && remaining > 0f)
        {
            return true;
        }

        return AnySourceSees(viewer, center, edge);
    }

    /// <summary>True when <paramref name="viewer"/>'s Team sees Deposit <paramref name="deposit"/> now (any part of its footprint).</summary>
    public bool IsDepositVisible(SideId viewer, EntityId deposit)
    {
        if (!_match.TryGetDeposit(deposit, out DepositState state) || state.IsDepleted)
        {
            return false;
        }

        if (!Enabled)
        {
            return true;
        }

        Vector3 center = state.Position;
        Vector2 half = _match.Settings.DepositFootprint * 0.5f;
        return AnySourceSees(viewer, center, from => ClampToRect(from, center, half));
    }

    /// <summary>
    /// True when <paramref name="attacker"/> may target Robot or building <paramref name="target"/>:
    /// an enemy it sees, or an enemy starting HQ when its Side knows where those are.
    /// </summary>
    public bool CanTarget(SideId attacker, EntityId target)
    {
        if (!TryGetSide(target, out SideId targetSide) || AreAllies(targetSide, attacker))
        {
            return false;
        }

        if (IsVisibleTo(attacker, target))
        {
            return true;
        }

        return KnowsEnemyHqs(attacker) && _match.StartingHqOf(targetSide) == target;
    }

    /// <summary>True when <paramref name="viewer"/>'s Team sees the footprint's centre and its four corners, a little inside.</summary>
    public bool IsFootprintVisible(SideId viewer, Vector3 center, float halfX, float halfZ)
    {
        if (!Enabled)
        {
            return true;
        }

        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsVisible(viewer, center)
            && IsVisible(viewer, center + new Vector3(insetX, 0f, insetZ))
            && IsVisible(viewer, center + new Vector3(-insetX, 0f, insetZ))
            && IsVisible(viewer, center + new Vector3(insetX, 0f, -insetZ))
            && IsVisible(viewer, center + new Vector3(-insetX, 0f, -insetZ));
    }

    /// <summary>True when <paramref name="viewer"/>'s Team has found enemy building <paramref name="building"/> (or sees it now); its own Team's always.</summary>
    public bool HasDiscovered(SideId viewer, EntityId building)
    {
        if (!_match.TryGetBuilding(building, out BuildingState state) || !state.IsAlive)
        {
            return false;
        }

        return AreAllies(state.Side, viewer) || TeamOf(viewer).HasDiscoveredBuilding(building) || IsVisibleTo(viewer, building);
    }

    private bool AnySourceSees(SideId viewer, Vector3 center, Func<Vector3, Vector3> edge)
    {
        List<SightSource> sources = TeamSources(viewer);
        foreach (SightSource source in sources)
        {
            if (WithinRange(source, edge(source.Position), source.Range) && HasLineOfSight(source.Position, center))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The live sight sources of <paramref name="viewer"/>'s Team: Robots, then buildings, then the game's.</summary>
    private List<SightSource> TeamSources(SideId viewer)
    {
        IReadOnlyList<SideId> sides = TeamOf(viewer).Sides;
        _sources.Clear();
        AddRobotSources(sides, _sources);
        foreach (BuildingState building in _match.Buildings)
        {
            if (building.IsAlive && IsOnTeam(sides, building.Side))
            {
                _sources.Add(new SightSource(building.Position, SightRangeOf(building)));
            }
        }

        AddUnboundSources(sides, _sources);
        return _sources;
    }

    private void AddRobotSources(IReadOnlyList<SideId> sides, List<SightSource> sources)
    {
        foreach (RobotState robot in _match.Robots)
        {
            if (robot.IsAlive && IsOnTeam(sides, robot.Side))
            {
                sources.Add(new SightSource(robot.Position, _match.Definitions.GetRobot(robot.Definition).SightRange));
            }
        }
    }

    private void AddUnboundSources(IReadOnlyList<SideId> sides, List<SightSource> sources)
    {
        if (UnboundSight == null)
        {
            return;
        }

        foreach (SideId side in sides)
        {
            UnboundSight.AddSightSources(side, sources);
        }
    }

    private float SightRangeOf(BuildingState building) => building.IsUnderConstruction
        ? _match.Definitions.Rules.ConstructionSiteSightRange
        : _match.Definitions.GetBuilding(building.Definition).SightRange;

    private bool HasLineOfSight(Vector3 eyes, Vector3 target)
    {
        MapTerrain? terrain = _match.Map?.Terrain;
        return terrain == null || !terrain.CrossesCliffUpward(eyes, target);
    }

    private static bool WithinRange(SightSource source, Vector3 point, float range)
    {
        float dx = source.Position.X - point.X;
        float dz = source.Position.Z - point.Z;
        float r = range + SightSlack;
        return dx * dx + dz * dz <= r * r;
    }

    private static Vector3 ClampToRect(Vector3 from, Vector3 center, Vector2 half) => new(
        SimMath.Clamp(from.X, center.X - half.X, center.X + half.X),
        center.Y,
        SimMath.Clamp(from.Z, center.Z - half.Y, center.Z + half.Y));

    /// <summary>Stamps the Team's building sight, worked out again only when one of its buildings or their sight changed.</summary>
    private void StampBuildingSight(TeamFog team, VisibilityState[] cells)
    {
        ulong fingerprint = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        foreach (BuildingState building in _match.Buildings)
        {
            if (!building.IsAlive || !IsOnTeam(team.Sides, building.Side))
            {
                continue;
            }

            fingerprint = (fingerprint ^ (uint)building.Id.Value) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(SightRangeOf(building))) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(building.Position.X)) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(building.Position.Z)) * prime;
        }

        if (!_buildingSight.TryGetValue(team.Team, out BuildingSightCache? cache))
        {
            cache = new BuildingSightCache { Fingerprint = ~fingerprint };
            _buildingSight[team.Team] = cache;
        }

        if (cache.Fingerprint != fingerprint)
        {
            if (_scratch == null || _scratch.Length != cells.Length)
            {
                _scratch = new VisibilityState[cells.Length];
            }
            else
            {
                Array.Clear(_scratch);
            }

            foreach (BuildingState building in _match.Buildings)
            {
                if (building.IsAlive && IsOnTeam(team.Sides, building.Side))
                {
                    StampCircle(_scratch, building.Position, SightRangeOf(building));
                }
            }

            List<int> visible = new();
            for (int i = 0; i < _scratch.Length; i++)
            {
                if (_scratch[i] == VisibilityState.Visible)
                {
                    visible.Add(i);
                }
            }

            cache.VisibleCells = [.. visible];
            cache.Fingerprint = fingerprint;
        }

        foreach (int index in cache.VisibleCells)
        {
            cells[index] = VisibilityState.Visible;
        }
    }

    /// <summary>Marks Visible every cell whose centre <paramref name="center"/> sees within <paramref name="radius"/>; a cliff blocks sight uphill.</summary>
    private void StampCircle(VisibilityState[] grid, Vector3 center, float radius)
    {
        if (radius <= 0f)
        {
            return;
        }

        float radiusSquared = radius * radius;
        int minX = SimMath.Max(0, (int)SimMath.Floor((center.X - radius - Origin.X) / CellSize));
        int maxX = SimMath.Min(Width - 1, (int)SimMath.Ceiling((center.X + radius - Origin.X) / CellSize));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((center.Z - radius - Origin.Y) / CellSize));
        int maxZ = SimMath.Min(Height - 1, (int)SimMath.Ceiling((center.Z + radius - Origin.Y) / CellSize));

        MapTerrain? terrain = _match.Map?.Terrain;
        bool checkElevation = terrain != null && terrain.MaxLevel > 0;
        float observerHeight = checkElevation ? terrain!.HeightAt(center) : 0f;
        if (checkElevation && observerHeight >= terrain!.MaxLevel * MapTerrain.LevelHeight - 0.01f)
        {
            checkElevation = false;
        }

        float[]? heights = checkElevation ? terrain!.CellHeightsIfElevated : null;
        bool aligned = checkElevation && heights != null && Width == terrain!.CellsX && Height == terrain.CellsZ;

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellZ = Origin.Y + (z + 0.5f) * CellSize;
            float dz = cellZ - center.Z;
            float dzSquared = dz * dz;
            int row = z * Width;
            for (int x = minX; x <= maxX; x++)
            {
                int index = row + x;
                if (grid[index] == VisibilityState.Visible)
                {
                    continue;
                }

                float cellX = Origin.X + (x + 0.5f) * CellSize;
                float dx = cellX - center.X;
                if (dx * dx + dzSquared > radiusSquared)
                {
                    continue;
                }

                if (!checkElevation)
                {
                    grid[index] = VisibilityState.Visible;
                }
                else if (aligned)
                {
                    if (heights![index] <= observerHeight + 0.01f
                        || !terrain!.CrossesCliffUpwardToCell(center, observerHeight, x, z, heights))
                    {
                        grid[index] = VisibilityState.Visible;
                    }
                }
                else if (!terrain!.CrossesCliffUpward(center, observerHeight, new Vector3(cellX, 0f, cellZ)))
                {
                    grid[index] = VisibilityState.Visible;
                }
            }
        }
    }
}
