using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World;

/// <summary>
/// A side of a cell whose ground stands above what is next to it: a Cliff between levels, a trapezoid beside a Ramp, or the edge of the Map.
/// Seen from outside, it goes from <paramref name="A"/> to <paramref name="B"/>.
/// </summary>
internal readonly record struct CliffWall(Vector2 A, Vector2 B, float TopA, float TopB, float FootA, float FootB)
{
    private const float Epsilon = 0.001f;

    /// <summary>The walls of a cell; none outside the Map.</summary>
    /// <param name="footBeyond">How high the ground is at a corner beyond the edge of the Map.</param>
    public static IEnumerable<CliffWall> Of(MapTerrain terrain, int x, int z, Func<Vector2, float> footBeyond)
    {
        if (!terrain.IsInside(x, z))
        {
            yield break;
        }

        Vector2 low = terrain.Origin.ToGodot() + (new Vector2(x, z) * MapTerrain.CellSize);
        Vector2 high = low + (Vector2.One * MapTerrain.CellSize);
        (int X, int Z, Vector2 A, Vector2 B)[] sides =
        [
            (x - 1, z, new Vector2(low.X, high.Y), low),
            (x + 1, z, new Vector2(high.X, low.Y), high),
            (x, z - 1, low, new Vector2(high.X, low.Y)),
            (x, z + 1, high, new Vector2(low.X, high.Y)),
        ];
        int cell = terrain.Index(x, z);
        foreach ((int nextX, int nextZ, Vector2 a, Vector2 b) in sides)
        {
            (float topA, float topB) = (MapGround.HeightAt(terrain, cell, a), MapGround.HeightAt(terrain, cell, b));
            (float footA, float footB) = terrain.IsInside(nextX, nextZ)
                ? (MapGround.HeightAt(terrain, terrain.Index(nextX, nextZ), a), MapGround.HeightAt(terrain, terrain.Index(nextX, nextZ), b))
                : (footBeyond(a), footBeyond(b));
            if (topA > footA + Epsilon || topB > footB + Epsilon)
            {
                yield return new CliffWall(a, b, topA, topB, Math.Min(footA, topA), Math.Min(footB, topB));
            }
        }
    }
}
