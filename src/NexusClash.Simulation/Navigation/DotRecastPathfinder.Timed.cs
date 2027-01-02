using System;
using DotRecast.Recast;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// Ground that opens and closes by a clock (ADR 0053). Every mark is an area of its own from the start, so its polygons have a flag of their own, and to close one is to leave that flag out of every
/// search. No tile is built again for it.
/// </summary>
public sealed partial class DotRecastPathfinder
{
    /// <summary>The area of mark 1; those below it belong to the keepers of gates.</summary>
    private const int FirstTimedArea = 8;

    /// <summary>The bits that tell keepers of gates apart; the ones above are for timed ground.</summary>
    internal const ushort KeeperFlags = (1 << FirstTimedArea) - 2;

    private readonly MapTerrain? _timed;
    private ushort _closedForAll;

    public void CloseTimedGround(int marks)
    {
        ushort closed = (ushort)(marks << FirstTimedArea);
        if (_timed != null && closed != _closedForAll)
        {
            _closedForAll = closed;
            NavigationVersion++;
        }
    }

    /// <summary>What to give a search as well for somebody to whom the ground with <paramref name="mark"/> is open although it is closed.</summary>
    internal static ushort OpenTo(int mark) => (ushort)(1 << (FirstTimedArea + mark - 1));

    /// <summary>What is closed in a search: what gates keep shut, and the timed ground that is closed but for what <see cref="OpenTo"/> gave.</summary>
    private ushort WithTimed(ushort closed) => (ushort)((closed & KeeperFlags) | (_closedForAll & ~closed));

    /// <summary>Gives the walkable ground of each mark its area. Gates are marked later, so one on timed ground stays its keeper's.</summary>
    private void MarkTimed(RcHeightfield solid)
    {
        if (_timed == null)
        {
            return;
        }

        int perCell = (int)(MapTerrain.CellSize / VoxelSize);
        int firstX = (int)SimMath.Round((solid.bmin.X - _timed.Origin.X) / VoxelSize);
        int firstZ = (int)SimMath.Round((solid.bmin.Z - _timed.Origin.Y) / VoxelSize);
        for (int z = 0; z < solid.height; z++)
        {
            for (int x = 0; x < solid.width; x++)
            {
                int cellX = (int)SimMath.Floor((firstX + x) / (float)perCell);
                int cellZ = (int)SimMath.Floor((firstZ + z) / (float)perCell);
                int mark = _timed.InGrid(cellX, cellZ) ? _timed.MarkAt(_timed.Index(cellX, cellZ)) : 0;
                if (mark == 0)
                {
                    continue;
                }

                for (RcSpan? span = solid.spans[(z * solid.width) + x]; span != null; span = span.next)
                {
                    span.area = span.area == RcRecast.RC_NULL_AREA ? span.area : FirstTimedArea + mark - 1;
                }
            }
        }
    }
}
