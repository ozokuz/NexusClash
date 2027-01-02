using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.Land;

/// <summary>
/// A flat patch over some cells of a Map, such as a frozen pond or warm ground, whose rim goes round them unevenly instead of along their sides. It strays from them by less than a cell.
/// Each facet says in the red of its colour how far inside it is, 0 at the rim and 1 well within, and in its green what its luck is; ground_patch.gdshader makes colours of that. Its blue is free for a number of each cell.
/// </summary>
internal static class GroundPatch
{
    /// <summary>How much of the cells round a corner the patch has to have for the rim to go through it.</summary>
    private const float AtRim = 0.5f;

    /// <param name="has">Whether a cell, by its number, belongs to the patch.</param>
    /// <param name="lift">How far over the ground it lies, in metres.</param>
    /// <param name="reach">How many cells round a corner count, on either side: the more, the rounder the patch and the wider its rim.</param>
    /// <param name="blueOf">What the blue of its colour says of a cell of the patch, between 0 and 1; null for 0.</param>
    /// <returns>The mesh, or null when it has no cell.</returns>
    public static ArrayMesh? Of(MapTerrain terrain, Func<int, bool> has, float lift, int seed, int reach = 2, Func<int, float>? blueOf = null)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(has);
        bool[] cells = new bool[terrain.CellCount];
        List<int> own = [];
        for (int cell = 0; cell < cells.Length; cell++)
        {
            if (cells[cell] = has(cell))
            {
                own.Add(cell);
            }
        }

        Facets facets = new();
        Dictionary<(int X, int Z), float> shares = [];
        HashSet<(int X, int Z)> drawn = [];
        foreach (int cell in own)
        {
            (int cellX, int cellZ) = (terrain.XOf(cell), terrain.ZOf(cell));
            for (int z = cellZ - 1; z <= cellZ + 1; z++)
            {
                for (int x = cellX - 1; x <= cellX + 1; x++)
                {
                    // It never runs up or down a Cliff.
                    if (terrain.IsInside(x, z) && drawn.Add((x, z)) && (cells[terrain.Index(x, z)] || Mathf.IsEqualApprox(terrain.CellHeight(terrain.Index(x, z)), terrain.CellHeight(cell))))
                    {
                        AddCell(x, z);
                    }
                }
            }
        }

        return facets.Count == 0 ? null : facets.ToMesh();

        void AddCell(int x, int z)
        {
            float blue = blueOf == null ? 0f : BlueAt(x, z);
            Corner a = CornerAt(x, z, x, z);
            Corner b = CornerAt(x + 1, z, x, z);
            Corner c = CornerAt(x + 1, z + 1, x, z);
            Corner d = CornerAt(x, z + 1, x, z);
            if ((x + z) % 2 == 0)
            {
                AddTriangle([a, b, c], (x * 2, z), blue);
                AddTriangle([a, c, d], ((x * 2) + 1, z), blue);
            }
            else
            {
                AddTriangle([a, b, d], (x * 2, z), blue);
                AddTriangle([b, c, d], ((x * 2) + 1, z), blue);
            }
        }

        // The rim runs a little beyond the cells of the patch, and goes with those beside it.
        float BlueAt(int x, int z)
        {
            (float sum, int count) = (0f, 0);
            for (int besideZ = z - 1; besideZ <= z + 1; besideZ++)
            {
                for (int besideX = x - 1; besideX <= x + 1; besideX++)
                {
                    if (terrain.InGrid(besideX, besideZ) && cells[terrain.Index(besideX, besideZ)])
                    {
                        sum += blueOf(terrain.Index(besideX, besideZ));
                        count++;
                    }
                }
            }

            return sum / Mathf.Max(1, count);
        }

        // What of it is within the rim: nothing, all, a triangle or one with a corner cut off.
        void AddTriangle(Corner[] corners, (int X, int Z) number, float blue)
        {
            List<Vector3> within = [];
            float deep = 0f;
            for (int i = 0; i < 3; i++)
            {
                (Corner here, Corner next) = (corners[i], corners[(i + 1) % 3]);
                deep += Mathf.Max(0f, here.Share - AtRim) / 3f;
                if (here.Share > AtRim)
                {
                    within.Add(here.Place);
                }

                if (here.Share > AtRim != next.Share > AtRim)
                {
                    within.Add(here.Place.Lerp(next.Place, (AtRim - here.Share) / (next.Share - here.Share)));
                }
            }

            Color colour = new(Mathf.Clamp(deep / (1f - AtRim), 0f, 1f), LandNoise.Hash(number.X, number.Z, seed + 3), blue);
            for (int i = 2; i < within.Count; i++)
            {
                facets.Add(within[0], within[i - 1], within[i], Vector3.Up, colour, 0f);
            }
        }

        Corner CornerAt(int x, int z, int cellX, int cellZ)
        {
            if (!shares.TryGetValue((x, z), out float share))
            {
                shares[(x, z)] = share = ShareAt(x, z);
            }

            Vector2 place = new(terrain.Origin.X + x, terrain.Origin.Y + z);
            return new Corner(new Vector3(place.X, MapGround.HeightAt(terrain, terrain.Index(cellX, cellZ), place) + lift, place.Y), share);
        }

        float ShareAt(int cornerX, int cornerZ)
        {
            float found = 0f;
            for (int z = cornerZ - reach; z < cornerZ + reach; z++)
            {
                for (int x = cornerX - reach; x < cornerX + reach; x++)
                {
                    bool isNear = x >= cornerX - 1 && x <= cornerX && z >= cornerZ - 1 && z <= cornerZ;
                    found += terrain.IsInside(x, z) && cells[terrain.Index(x, z)] ? (isNear ? 3f : 1f) : 0f;
                }
            }

            // The four next to the corner count three times. The rim strays by about half a cell.
            return (found / ((4f * reach * reach) + 8f)) + ((LandNoise.Hash(cornerX, cornerZ, seed) - 0.5f) * 0.6f / reach);
        }
    }

    private readonly record struct Corner(Vector3 Place, float Share);
}
