using System.Collections.Generic;
using System.Numerics;
using DotRecast.Detour;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// The terrain side of <see cref="DotRecastPathfinder"/>'s walls: the boundary edges of the navmesh
/// as baked from the Map alone, before any footprint, for Robot avoidance (ADR 0015).
/// </summary>
public sealed partial class DotRecastPathfinder
{
    private NavWall[] _terrainWalls = [];

    public IReadOnlyList<NavWall> TerrainWalls => _terrainWalls;

    /// <summary>
    /// Every polygon edge with no walkable ground beyond it, tile by tile in row-major order, then
    /// polygon by polygon and edge by edge, turned so the polygon lies on its right.
    /// </summary>
    private NavWall[] CollectWalls()
    {
        List<NavWall> walls = new();
        DtNavMesh navMesh = _query.GetAttachedNavMesh();
        for (int t = 0; t < navMesh.GetMaxTiles(); t++)
        {
            DtMeshTile? tile = navMesh.GetTile(t);
            if (tile?.data?.header == null)
            {
                continue;
            }

            float[] verts = tile.data.verts;
            for (int p = 0; p < tile.data.header.polyCount; p++)
            {
                DtPoly poly = tile.data.polys[p];
                Vector2 centre = Vector2.Zero;
                for (int v = 0; v < poly.vertCount; v++)
                {
                    centre = new Vector2(centre.X + verts[poly.verts[v] * 3], centre.Y + verts[poly.verts[v] * 3 + 2]);
                }

                centre = new Vector2(centre.X / poly.vertCount, centre.Y / poly.vertCount);
                for (int edge = 0; edge < poly.vertCount; edge++)
                {
                    if (!IsWall(tile, poly, edge))
                    {
                        continue;
                    }

                    Vector3 a = Vertex(verts, poly.verts[edge]);
                    Vector3 b = Vertex(verts, poly.verts[(edge + 1) % poly.vertCount]);
                    float side = ((b.X - a.X) * (centre.Y - a.Z)) - ((b.Z - a.Z) * (centre.X - a.X));
                    walls.Add(side > 0f ? new NavWall(b, a) : new NavWall(a, b));
                }
            }
        }

        return [.. walls];
    }

    /// <summary>True when the polygon's edge borders nothing walkable: no neighbour in its tile and no link to another tile.</summary>
    private static bool IsWall(DtMeshTile tile, DtPoly poly, int edge)
    {
        int neighbour = poly.neis[edge];
        if (neighbour == 0)
        {
            return true;
        }

        if ((neighbour & DtDetour.DT_EXT_LINK) == 0)
        {
            return false;
        }

        for (int link = poly.firstLink; link != DtDetour.DT_NULL_LINK; link = tile.links[link].next)
        {
            if (tile.links[link].edge == edge)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 Vertex(float[] verts, int index) => new(verts[index * 3], verts[index * 3 + 1], verts[index * 3 + 2]);
}
