using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>The facets of the land beyond the edge of the Map, finer near it than further out.</summary>
internal sealed class LandBeyond(MapTerrain terrain, LandLook look, LandShape shape, LandPalette palette, int seed)
{
    /// <summary>How far up a facet faces at most when it shows the bare rock.</summary>
    private const float SteepSide = 0.62f;

    /// <summary>Adds the facets of <paramref name="part"/> that are outside the Map, and, when they are coarse, outside <paramref name="fine"/>.</summary>
    public void AddTo(Facets facets, Rect2I part, int step, Rect2I fine)
    {
        for (int z = part.Position.Y; z < part.End.Y; z += step)
        {
            for (int x = part.Position.X; x < part.End.X; x += step)
            {
                if (step > 1 ? fine.HasPoint(new Vector2I(x, z)) : terrain.IsInside(x - shape.Margin.X, z - shape.Margin.Y))
                {
                    continue;
                }

                Vector3 a = CornerAt(x, z, step, fine);
                Vector3 b = CornerAt(x + step, z, step, fine);
                Vector3 c = CornerAt(x + step, z + step, step, fine);
                Vector3 d = CornerAt(x, z + step, step, fine);
                float distance = (shape.DistanceAt(x, z) + shape.DistanceAt(x + step, z + step)) * 0.5f;
                if (((x / step) + (z / step)) % 2 == 0)
                {
                    AddFacet(a, b, c, distance, (x * 2, z));
                    AddFacet(a, c, d, distance, ((x * 2) + 1, z));
                }
                else
                {
                    AddFacet(a, b, d, distance, (x * 2, z));
                    AddFacet(b, c, d, distance, ((x * 2) + 1, z));
                }
            }
        }

        void AddFacet(Vector3 a, Vector3 b, Vector3 c, float distance, (int X, int Z) number)
        {
            Vector3 middle = (a + b + c) / 3f;
            Vector2 place = new(middle.X, middle.Z);
            float mix = LandNoise.Hash(number.X, number.Z, seed + 31);
            Color[] colours = distance < look.RimWidth * (1f + (LandNoise.Hills(place.X / 3.5f, place.Y / 3.5f, seed + 35) * 1.1f)) + (mix * 0.8f) - 0.4f ? look.Rim : look.Beyond;
            Vector3 normal = Facets.NormalOf(a, b, c);
            // Steep faces show the rock.
            colours = normal.Y < SteepSide && colours == look.Beyond ? look.Cliffs : colours;
            facets.Add(a, b, c, normal, palette.Pick(colours, place, number, 1f), shape.HazeAt(distance));
        }
    }

    private Vector3 CornerAt(int x, int z, int step, Rect2I fine)
    {
        bool onSeamX = (x == fine.Position.X || x == fine.End.X) && z >= fine.Position.Y && z <= fine.End.Y;
        bool onSeamZ = (z == fine.Position.Y || z == fine.End.Y) && x >= fine.Position.X && x <= fine.End.X;
        Vector2 at = shape.PlaceOf(x, z);
        if (onSeamX || onSeamZ)
        {
            // The finer facets end on the straight sides of the coarse ones.
            const int coarse = LandShape.CoarseStep;
            int fromX = onSeamZ && !onSeamX ? x - Mathf.PosMod(x - fine.Position.X, coarse) : x;
            int fromZ = onSeamX ? z - Mathf.PosMod(z - fine.Position.Y, coarse) : z;
            float along = ((x - fromX) + (z - fromZ)) / (float)coarse;
            float height = along == 0f
                ? shape.HeightAt(fromX, fromZ)
                : Mathf.Lerp(shape.HeightAt(fromX, fromZ), shape.HeightAt(fromX + (onSeamX ? 0 : coarse), fromZ + (onSeamX ? coarse : 0)), along);
            return new Vector3(at.X, height, at.Y);
        }

        float distance = shape.DistanceAt(x, z);
        if (distance <= 0f)
        {
            return new Vector3(at.X, shape.HeightAt(x, z), at.Y);
        }

        Vector2 aside = new Vector2(LandNoise.Hash(x, z, seed + 32) - 0.5f, LandNoise.Hash(x, z, seed + 33) - 0.5f) * (step * 0.6f);
        float rough = (LandNoise.Hash(x, z, seed + 34) - 0.5f) * 2f * look.Roughness * (step == 1 ? 1.6f : 4f);
        return new Vector3(at.X + aside.X, shape.HeightAt(x, z) + rough, at.Y + aside.Y);
    }
}
