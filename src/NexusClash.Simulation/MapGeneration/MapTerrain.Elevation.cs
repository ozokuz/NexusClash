using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Elevation of the Map's ground (#106). Every cell has an Elevation level: 0 is the base and each
/// level stands <see cref="LevelHeight"/> above the one below. Neighbouring cells of different
/// levels meet at a Cliff, which nothing walks across; <see cref="MapRamp"/>s slope from one level
/// to the next and are the only way between levels. A Ramp cell reports its low level.
///
/// The terrain interface the rest of the game reads:
/// <list type="bullet">
/// <item><see cref="HeightAt"/> and <see cref="GroundPoint"/>: ground height for placing and moving things.</item>
/// <item><see cref="LevelAt(Vector3)"/>: which level a point stands on, for High-ground checks (#107)
/// and Crystal preference (#104): a higher level is High ground over a lower one.</item>
/// <item><see cref="CanStep"/>: the ground-path rule, which <see cref="GroundDistanceField"/> follows.</item>
/// <item><see cref="IsLevelArea"/>, <see cref="IsNearRamp"/> and <see cref="FlatDistanceMeters"/>:
/// where buildings, Deposits and Obstacles (#105) may stand.</item>
/// </list>
/// </summary>
public sealed partial class MapTerrain
{
    /// <summary>How far each Elevation level stands above the one below, in metres.</summary>
    public const float LevelHeight = 2f;

    /// <summary>
    /// The largest height change between neighbouring cell centres a ground path takes in one step.
    /// A Ramp of at least 4 cells per level stays under it; a Cliff never does.
    /// </summary>
    public const float MaxStepHeight = 0.55f;

    /// <summary>
    /// The radius of the Unit the navmesh is baked for. Half a cell, so a Unit's centre fits
    /// only where four cells meet on clear ground (see <see cref="GroundDistanceField"/>). The one
    /// authority for the agent size: the generator's reachability checks and the pathfinder's
    /// navmesh both read it, as do <see cref="AgentMaxClimb"/> and <see cref="AgentHeight"/>.
    /// </summary>
    public const float AgentRadius = CellSize * 0.5f;

    /// <summary>The largest ledge the navmesh lets a Unit climb; anything taller is a wall.</summary>
    public const float AgentMaxClimb = 0.25f;

    /// <summary>The headroom the navmesh needs above walkable ground.</summary>
    public const float AgentHeight = 1.5f;

    private readonly List<MapRamp> _ramps = new();
    private byte[]? _levels;
    private short[]? _rampOf;
    private int[]? _flatDistance;
    private int _cachedMaxLevel = -1;
    private float[]? _cachedCellHeights;
    private bool[]? _clearCorners;

    public IReadOnlyList<MapRamp> Ramps => _ramps;

    /// <summary>The highest Elevation level of any inside cell; 0 on a Flat Map.</summary>
    public int MaxLevel
    {
        get
        {
            if (_levels == null)
            {
                return 0;
            }

            if (_cachedMaxLevel >= 0)
            {
                return _cachedMaxLevel;
            }

            int max = 0;
            for (int i = 0; i < _levels.Length; i++)
            {
                if (_inside[i] && _levels[i] > max)
                {
                    max = _levels[i];
                }
            }

            _cachedMaxLevel = max;
            return max;
        }
    }

    public int LevelAt(int index) => _levels == null ? 0 : _levels[index];

    /// <summary>The Elevation level under <paramref name="world"/>; 0 off the grid. A Ramp counts as its low level.</summary>
    public int LevelAt(Vector3 world) => TryWorldToCell(world, out int x, out int z) ? LevelAt(Index(x, z)) : 0;

    /// <summary>True when <paramref name="high"/> stands on a higher Elevation level than <paramref name="low"/>.</summary>
    public bool IsHighGroundOver(Vector3 high, Vector3 low) => _levels != null && LevelAt(high) > LevelAt(low);

    /// <summary>Cached per-cell ground heights, or null on a flat map with no elevation levels.</summary>
    public float[]? CellHeightsIfElevated => _levels == null ? null : EnsureCellHeights();

    /// <summary>
    /// True when <paramref name="to"/> stands on ground higher than <paramref name="from"/> and the
    /// straight line between them climbs across a Cliff on the way. Walking straight up a Ramp,
    /// looking downhill, or looking past a raised area at ground no higher than
    /// <paramref name="from"/> never crosses an upward Cliff.
    /// </summary>
    public bool CrossesCliffUpward(Vector3 from, Vector3 to)
    {
        if (_levels == null)
        {
            return false;
        }

        return CrossesCliffUpward(from, HeightAt(from), to);
    }

    /// <summary>
    /// Overload for callers that check many targets from the same observer position and already know
    /// <paramref name="observerHeight"/>.
    /// </summary>
    public bool CrossesCliffUpward(Vector3 from, float observerHeight, Vector3 to)
    {
        if (_levels == null || HeightAt(to) <= observerHeight + 0.01f)
        {
            return false;
        }

        Vector2 origin = Origin;
        float fx = (from.X - origin.X) / CellSize;
        float fz = (from.Z - origin.Y) / CellSize;
        float tx = (to.X - origin.X) / CellSize;
        float tz = (to.Z - origin.Y) / CellSize;
        int endX = SimMath.Clamp((int)SimMath.Floor(tx), 0, CellsX - 1);
        int endZ = SimMath.Clamp((int)SimMath.Floor(tz), 0, CellsZ - 1);
        return MarchCliffUpward(fx, fz, tx, tz, endX, endZ, observerHeight, EnsureCellHeights());
    }

    /// <summary>
    /// Fast cliff check from <paramref name="from"/> (at <paramref name="observerHeight"/>) to the
    /// centre of cell (<paramref name="endX"/>, <paramref name="endZ"/>) using precomputed
    /// <paramref name="heights"/>.
    /// </summary>
    public bool CrossesCliffUpwardToCell(Vector3 from, float observerHeight, int endX, int endZ, float[] heights)
    {
        int endIdx = endZ * CellsX + endX;
        if (!_inside[endIdx] || heights[endIdx] <= observerHeight + 0.01f)
        {
            return false;
        }

        Vector2 origin = Origin;
        float fx = (from.X - origin.X) / CellSize;
        float fz = (from.Z - origin.Y) / CellSize;
        return MarchCliffUpward(fx, fz, endX + 0.5f, endZ + 0.5f, endX, endZ, observerHeight, heights);
    }

    private bool MarchCliffUpward(
        float fx,
        float fz,
        float tx,
        float tz,
        int endX,
        int endZ,
        float observerHeight,
        float[] heights)
    {
        int width = CellsX;
        int cx = SimMath.Clamp((int)SimMath.Floor(fx), 0, width - 1);
        int cz = SimMath.Clamp((int)SimMath.Floor(fz), 0, CellsZ - 1);
        if (cx == endX && cz == endZ)
        {
            return false;
        }

        int startIdx = cz * width + cx;
        float prevHeight = _inside[startIdx] ? heights[startIdx] : observerHeight;

        int stepX = endX > cx ? 1 : (endX < cx ? -1 : 0);
        int stepZ = endZ > cz ? 1 : (endZ < cz ? -1 : 0);
        float dx = tx - fx;
        float dz = tz - fz;
        float tDeltaX = stepX != 0 ? SimMath.Abs(1f / dx) : float.PositiveInfinity;
        float tDeltaZ = stepZ != 0 ? SimMath.Abs(1f / dz) : float.PositiveInfinity;
        float tMaxX = stepX > 0
            ? ((cx + 1) - fx) * tDeltaX
            : (stepX < 0 ? (fx - cx) * tDeltaX : float.PositiveInfinity);
        float tMaxZ = stepZ > 0
            ? ((cz + 1) - fz) * tDeltaZ
            : (stepZ < 0 ? (fz - cz) * tDeltaZ : float.PositiveInfinity);

        int maxSteps = SimMath.Abs(endX - cx) + SimMath.Abs(endZ - cz) + 1;
        for (int step = 0; step < maxSteps && (cx != endX || cz != endZ); step++)
        {
            if (tMaxX <= tMaxZ)
            {
                cx += stepX;
                tMaxX += tDeltaX;
            }
            else
            {
                cz += stepZ;
                tMaxZ += tDeltaZ;
            }

            if ((uint)cx >= (uint)width || (uint)cz >= (uint)CellsZ)
            {
                continue;
            }

            int idx = cz * width + cx;
            if (!_inside[idx])
            {
                continue;
            }

            float currHeight = heights[idx];
            if (currHeight - prevHeight > MaxStepHeight && currHeight > observerHeight + 0.01f)
            {
                return true;
            }

            prevHeight = currHeight;
        }

        return false;
    }

    public void SetLevel(int index, int level)
    {
        if (level < 0 || level > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        _levels ??= new byte[CellCount];
        _levels[index] = (byte)level;
        InvalidateDistances();
    }

    public bool IsRamp(int index) => _rampOf != null && _rampOf[index] >= 0;

    /// <summary>The Ramp covering cell <paramref name="index"/>, or null.</summary>
    public MapRamp? RampAt(int index) => IsRamp(index) ? _ramps[_rampOf![index]] : null;

    /// <summary>Adds a Ramp; its cells take its low level.</summary>
    public void AddRamp(MapRamp ramp)
    {
        ArgumentNullException.ThrowIfNull(ramp);
        if (!InGrid(ramp.MinX, ramp.MinZ) || !InGrid(ramp.MinX + ramp.SizeX - 1, ramp.MinZ + ramp.SizeZ - 1))
        {
            throw new ArgumentOutOfRangeException(nameof(ramp), "A Ramp must lie inside the grid.");
        }

        if (LevelHeight / ramp.Length > MaxStepHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(ramp), "A Ramp this short is too steep to walk.");
        }

        if (_rampOf == null)
        {
            _rampOf = new short[CellCount];
            Array.Fill(_rampOf, (short)-1);
        }

        short id = (short)_ramps.Count;
        _ramps.Add(ramp);
        for (int z = ramp.MinZ; z < ramp.MinZ + ramp.SizeZ; z++)
        {
            for (int x = ramp.MinX; x < ramp.MinX + ramp.SizeX; x++)
            {
                int i = Index(x, z);
                _rampOf[i] = id;
                SetLevel(i, ramp.LowLevel);
            }
        }
    }

    /// <summary>Removes every Ramp, leaving their cells on their low level.</summary>
    public void ClearRamps()
    {
        _ramps.Clear();
        _rampOf = null;
        InvalidateDistances();
    }

    /// <summary>
    /// Which corners of the grid a <see cref="GroundDistanceField"/> can pass where nothing stands but the ground, worked out once for as long as the ground stays as it is.
    /// Whoever wants to change it takes a copy.
    /// </summary>
    internal ReadOnlySpan<bool> ClearCorners => _clearCorners ??= GroundDistanceField.CornersOf(this);

    /// <summary>Ground height at the centre of cell <paramref name="index"/>.</summary>
    public float CellHeight(int index) => EnsureCellHeights()[index];

    private float[] EnsureCellHeights()
    {
        if (_cachedCellHeights != null)
        {
            return _cachedCellHeights;
        }

        float[] heights = new float[CellCount];
        for (int i = 0; i < heights.Length; i++)
        {
            MapRamp? ramp = RampAt(i);
            heights[i] = ramp != null ? ramp.HeightAt(this, CellCenter(i)) : LevelAt(i) * LevelHeight;
        }

        _cachedCellHeights = heights;
        return heights;
    }

    /// <summary>The centre of cell <paramref name="index"/> on the ground.</summary>
    public Vector3 GroundPoint(int index)
    {
        Vector3 centre = CellCenter(index);
        centre.Y = CellHeight(index);
        return centre;
    }

    /// <summary>
    /// Height of cell <paramref name="index"/>'s own surface at <paramref name="world"/>'s X and Z:
    /// its level, or its Ramp's slope extended to that point. Where neighbouring cells meet, their
    /// surfaces agree unless a Cliff or a Ramp's side lies between them.
    /// </summary>
    public float SurfaceHeight(int index, Vector3 world)
    {
        MapRamp? ramp = RampAt(index);
        return ramp != null ? ramp.HeightAt(this, world) : LevelAt(index) * LevelHeight;
    }

    /// <summary>Ground height under <paramref name="world"/>'s X and Z; 0 off the grid or outside the outline.</summary>
    public float HeightAt(Vector3 world)
    {
        if (!TryWorldToCell(world, out int x, out int z) || !IsInside(x, z))
        {
            return 0f;
        }

        return SurfaceHeight(Index(x, z), world);
    }

    /// <summary><paramref name="world"/> moved onto the ground: same X and Z, Y = <see cref="HeightAt"/>.</summary>
    public Vector3 OnGround(Vector3 world) => new(world.X, HeightAt(world), world.Z);

    /// <summary>
    /// True when a ground path can step straight between neighbouring cells: both walkable, and
    /// not across a Cliff (on a Ramp, or the same level). Diagonal steps also need both cells
    /// beside them steppable; <see cref="GroundDistanceField"/> checks that.
    /// </summary>
    public bool CanStep(int from, int to)
    {
        if (!IsWalkable(from) || !IsWalkable(to))
        {
            return false;
        }

        if (_levels == null)
        {
            return true;
        }

        return SimMath.Abs(CellHeight(from) - CellHeight(to)) <= MaxStepHeight;
    }

    /// <summary>
    /// Chamfer distance from each cell to the nearest ground a building can't stand on: unwalkable
    /// ground, the grid edge, a Ramp or the far side of a Cliff, in <see cref="GroundDistanceField"/>
    /// cost units; 0 on such cells. Equals <see cref="EdgeDistanceCost"/> on a Flat Map.
    /// </summary>
    public int FlatDistanceCost(int index)
    {
        _flatDistance ??= ComputeFlatDistance();
        return _flatDistance[index];
    }

    /// <summary>Distance in metres from the cell to the nearest unwalkable ground, Ramp or Cliff.</summary>
    public float FlatDistanceMeters(int index) => FlatDistanceCost(index) * CellSize / GroundDistanceField.StraightCost;

    /// <summary>True when every cell the XZ rectangle touches is walkable, on one level and off any Ramp.</summary>
    public bool IsLevelArea(Vector3 center, float halfX, float halfZ)
    {
        CellRange(center, halfX, halfZ, out int minX, out int maxX, out int minZ, out int maxZ);
        int level = -1;
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!IsWalkable(x, z))
                {
                    return false;
                }

                int i = Index(x, z);
                if (IsRamp(i) || (level >= 0 && LevelAt(i) != level))
                {
                    return false;
                }

                level = LevelAt(i);
            }
        }

        return true;
    }

    /// <summary>True when a Ramp cell lies within <paramref name="clearance"/> metres of the XZ rectangle.</summary>
    public bool IsNearRamp(Vector3 center, float halfX, float halfZ, float clearance)
    {
        if (_ramps.Count == 0)
        {
            return false;
        }

        CellRange(center, halfX + clearance, halfZ + clearance, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(CellsX - 1, maxX); x++)
            {
                if (IsRamp(Index(x, z)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Where a ray first meets the ground (Ramps and level tops; Cliff faces are skipped), marching
    /// in <paramref name="step"/> metre steps up to <paramref name="maxDistance"/>.
    /// </summary>
    public bool TryIntersectRay(Vector3 origin, Vector3 direction, out Vector3 hit, float maxDistance = 600f, float step = 0.25f)
    {
        hit = Vector3.Zero;
        Vector3 dir = SimMath.Normalize(direction);
        if (dir.Y >= -1e-4f)
        {
            return false;
        }

        // Nothing stands above the highest level: start the march where the ray comes down to it.
        float top = MaxLevel * LevelHeight;
        float start = origin.Y > top ? (origin.Y - top) / -dir.Y : 0f;
        Vector3 previous = origin + dir * start;
        for (float t = start + step; t <= maxDistance; t += step)
        {
            Vector3 point = origin + dir * t;
            if (point.Y <= HeightAt(point))
            {
                // Refine between the last point above the ground and this one.
                Vector3 above = previous;
                Vector3 below = point;
                for (int i = 0; i < 12; i++)
                {
                    Vector3 mid = (above + below) * 0.5f;
                    if (mid.Y <= HeightAt(mid))
                    {
                        below = mid;
                    }
                    else
                    {
                        above = mid;
                    }
                }

                hit = OnGround(below);
                return true;
            }

            previous = point;
        }

        return false;
    }

    private int[] ComputeFlatDistance()
    {
        const int straight = GroundDistanceField.StraightCost;
        int[] d = new int[CellCount];
        for (int z = 0; z < CellsZ; z++)
        {
            for (int x = 0; x < CellsX; x++)
            {
                int i = Index(x, z);
                if (!IsWalkable(i) || IsRamp(i))
                {
                    d[i] = 0;
                    continue;
                }

                // A cell on a Cliff edge is one step from ground it can't build onto, like a cell
                // beside unwalkable ground.
                bool cliff = _levels != null
                    && (AcrossCliff(i, x - 1, z) || AcrossCliff(i, x + 1, z) || AcrossCliff(i, x, z - 1) || AcrossCliff(i, x, z + 1));
                d[i] = cliff ? straight : int.MaxValue / 4;
            }
        }

        ChamferDistance.Relax(d, CellsX, CellsZ, borderIsSource: true);
        return d;
    }

    private bool AcrossCliff(int index, int x, int z)
    {
        return IsWalkable(x, z) && !IsRamp(Index(x, z)) && LevelAt(Index(x, z)) != LevelAt(index);
    }
}
