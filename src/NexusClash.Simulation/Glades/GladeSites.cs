using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Glades;

/// <summary>Where one builds among Glades: the match and the preview of a placement both ask here.</summary>
internal static class GladeSites
{
    /// <summary>The ground under what stands in the middle of a Glade at <paramref name="position"/>.</summary>
    public static NavFootprint CentreOf(BuildGrid grid, Vector3 position, int widthCells, int depthCells)
    {
        Vector2 size = new Vector2(widthCells, depthCells) * BuildGrid.CellSize;
        return new NavFootprint(grid.SnapFootprint(position, size), size);
    }

    /// <summary>Why nothing can stand at <paramref name="center"/> because of one Glade: only a Camp does, inside one that is open and where its Side has none yet. Null when the Glade isn't there.</summary>
    /// <param name="canWake">For a building that wakes a Ruin (<see cref="Ruins.Rebuilt"/>): true when the Glade is emptied, as dangerous as it asks for and has none yet. It covers what stands in the middle. Null for any other.</param>
    /// <param name="canEnter">True for one that is open, and not over.</param>
    /// <param name="centre">What stands in its middle.</param>
    public static PlacementRejection? Check(CoverScreen screen, bool isCamp, bool canEnter, bool hasCamp, NavFootprint? centre, Vector3 center, float halfX, float halfZ, bool? canWake = null)
    {
        if (!PlacementPreview.FootprintsOverlap(center, halfX, halfZ, screen.Position, new Vector2(screen.Cells * BuildGrid.CellSize)))
        {
            return null;
        }

        return canWake is bool wakes ? wakes && IsInside(screen, null, center, halfX, halfZ) ? PlacementRejection.None : PlacementRejection.NeedsEmptiedGlade
            : !isCamp ? PlacementRejection.InGlade
            : !canEnter || !IsInside(screen, centre, center, halfX, halfZ) ? PlacementRejection.NeedsOpenGlade
            : hasCamp ? PlacementRejection.BuildingLimitReached
            : PlacementRejection.None;
    }

    /// <summary>True when nobody but <paramref name="side"/> has anything left to choose there, as it went about its first Choice carefully. It may do without the rest and build on the Glade.</summary>
    public static bool IsLeftTo(SideId side, IEnumerable<GladeAnswer> answers, GladeRecord content) => answers.Any(answer => answer.IsByWay && answer.Side == side && content.Find(answer.Choice)?.LeavesOthers != true);

    private static bool IsInside(CoverScreen screen, NavFootprint? centre, Vector3 center, float halfX, float halfZ)
    {
        const float inset = 0.1f;
        foreach (float x in new[] { -halfX + inset, halfX - inset })
        {
            foreach (float z in new[] { -halfZ + inset, halfZ - inset })
            {
                int cell = screen.CellAt(center + new Vector3(x, 0f, z));
                if (cell < 0 || !screen.IsInside(cell))
                {
                    return false;
                }
            }
        }

        return centre is not NavFootprint standing || !PlacementPreview.FootprintsOverlap(center, halfX, halfZ, standing.Center, standing.Size);
    }
}
