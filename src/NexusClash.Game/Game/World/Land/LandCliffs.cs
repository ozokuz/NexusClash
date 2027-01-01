using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>The facets down the Cliffs of the Map, and down its edge to where the land beyond begins.</summary>
/// <param name="line">How the Cliffs wind.</param>
/// <param name="tops">What the ground above them is like.</param>
internal sealed class LandCliffs(MapTerrain terrain, LandLook look, LandShape shape, CliffLine line, LandPalette palette, LandTops tops, int seed)
{
    /// <summary>Adds the facets of the Cliffs that the cells in <paramref name="part"/> end with.</summary>
    public void AddTo(Facets facets, Rect2I part)
    {
        Vector2 origin = terrain.Origin.ToGodot();
        LandTops.Surroundings near = tops.Near(origin + part.Position, origin + part.End);
        for (int z = part.Position.Y; z < part.End.Y; z++)
        {
            for (int x = part.Position.X; x < part.End.X; x++)
            {
                foreach (CliffWall wall in CliffWall.Of(terrain, x, z, FootBeyond))
                {
                    Add(facets, wall, near);
                }
            }
        }
    }

    /// <summary>A corner of a facet: where it is, and how far out of the wall the light has it.</summary>
    private readonly record struct Corner(Vector3 At, float Lift);

    private void Add(Facets facets, CliffWall wall, LandTops.Surroundings near)
    {
        (Vector2 a, Vector2 b) = (wall.A, wall.B);
        Vector2 along = b - a;
        Vector3 outwards = new(along.Y, 0f, -along.X);
        Vector2I fine = new Vector2I(Mathf.RoundToInt(a.X - terrain.Origin.X), Mathf.RoundToInt(a.Y - terrain.Origin.Y)) * LandMesh.Fine;
        Vector2I step = new(Mathf.RoundToInt(along.X), Mathf.RoundToInt(along.Y));
        int rows = Math.Max(1, Mathf.CeilToInt(Math.Max(wall.TopA - wall.FootA, wall.TopB - wall.FootB) / 0.6f));
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < LandMesh.Fine; column++)
            {
                Corner lowLeft = CornerAt(column, row);
                Corner lowRight = CornerAt(column + 1, row);
                Corner highRight = CornerAt(column + 1, row + 1);
                Corner highLeft = CornerAt(column, row + 1);
                (int X, int Z) number = (Mathf.RoundToInt((a.X + b.X) * 40f) + column, Mathf.RoundToInt((a.Y + b.Y) * 40f) + (row * 7));
                float up = (row + 0.5f) / rows;
                AddWallFacet(lowLeft, lowRight, highRight, up, false, number);
                AddWallFacet(lowLeft, highRight, highLeft, up, row == rows - 1, (number.X, number.Z + 3));
            }
        }

        Corner CornerAt(int column, int row)
        {
            float t = column / (float)LandMesh.Fine;
            float up = row / (float)rows;
            Vector2I corner = fine + (step * column);
            // Its foot stands out, and between top and foot it is as rough as it likes.
            float outside = 1f - up + (row > 0 && row < rows ? (LandNoise.Hash(corner.X, corner.Y, seed + 22 + row) - 0.5f) * 0.9f : 0f);
            Vector2 at = a.Lerp(b, t) + line.AsideAt(corner.X, corner.Y) + (line.OutwardsAt(corner.X, corner.Y) * outside);
            float y = Mathf.Lerp(Mathf.Lerp(wall.FootA, wall.FootB, t), Mathf.Lerp(wall.TopA, wall.TopB, t), up);
            return new Corner(new Vector3(at.X, y, at.Y), (LandNoise.Hash(corner.X, corner.Y + (row * 977), seed + 21) - 0.5f) * 0.24f);
        }

        void AddWallFacet(Corner one, Corner two, Corner three, float up, bool isLip, (int X, int Z) number)
        {
            Vector3 normal = Facets.NormalOf(one.At + (outwards * one.Lift), two.At + (outwards * two.Lift), three.At + (outwards * three.Lift));
            Vector3 middle = (one.At + two.At + three.At) / 3f;
            Vector2 place = new(middle.X + middle.Y, middle.Z);
            Color colour = palette.Pick(look.Cliffs, place, number, 0.6f).Shaded(0.86f + (up * 0.26f));
            // The ground on top hangs over here and there.
            float hanging = isLip ? palette.ToneOf(0.45f + (LandNoise.Hills(middle.X / 2.2f, middle.Z / 2.2f, seed + 23) * 0.7f), number) : 0f;
            if (hanging > 0f)
            {
                colour = colour.Lerp(tops.ColourAt(new Vector2(middle.X, middle.Z), null, near, number), hanging);
            }

            facets.Add(one.At, two.At, three.At, normal, colour, 0f);
        }
    }

    private float FootBeyond(Vector2 corner) =>
        shape.HeightAt(Mathf.RoundToInt(corner.X - terrain.Origin.X) + shape.Margin.X, Mathf.RoundToInt(corner.Y - terrain.Origin.Y) + shape.Margin.Y);
}
