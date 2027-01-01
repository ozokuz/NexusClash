using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Border;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>The facets of the land beyond the edge of the Map, finer near it than further out. The ground of the Map runs on there and loses its colour (<see cref="BeyondMap"/>).</summary>
/// <param name="tops">What the ground of the Map is like.</param>
internal sealed class LandBeyond(MapTerrain terrain, LandLook look, LandShape shape, LandPalette palette, LandTops tops, int seed)
{
    /// <summary>How far up a facet faces that begins to show the bare rock, and that shows nothing else.</summary>
    private const float Steep = 0.72f;
    private const float Steepest = 0.52f;

    /// <summary>From how far beyond the Map the land has all of its own colours, where it has any (<see cref="LandLook.Beyond"/>), and no rock shows before, in metres.</summary>
    private const float OwnFrom = 3.5f;

    /// <summary>Adds the facets of <paramref name="part"/> that are outside the Map, and, when they are coarse, outside <paramref name="fine"/>.</summary>
    public void AddTo(Facets facets, Rect2I part, int step, Rect2I fine)
    {
        LandTops.Surroundings near = tops.Near(shape.PlaceOf(part.Position.X, part.Position.Y), shape.PlaceOf(part.End.X, part.End.Y));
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
            Vector3 normal = Facets.NormalOf(a, b, c);
            (Vector3 seemingA, float bowlA) = Seeming(a);
            (Vector3 seemingB, float bowlB) = Seeming(b);
            (Vector3 seemingC, float bowlC) = Seeming(c);
            // Steep faces show the rock.
            float rock = palette.ToneOf(1f - Mathf.SmoothStep(Steepest, Steep, normal.Y), number);
            float own = look.Beyond.Length == 0 ? 0f : palette.ToneOf(Mathf.SmoothStep(0.5f, OwnFrom, distance + (LandNoise.Hills(place.X * 0.35f, place.Y * 0.35f, seed + 35) * 2.5f)), number);
            rock *= look.Beyond.Length == 0 ? 1f : Mathf.SmoothStep(OwnFrom, OwnFrom * 2f, distance);
            Color colour = rock >= 1f ? tops.RockAt(place, number) : own >= 1f ? palette.Pick(look.Beyond, place, number, 1f) : tops.ColourAt(place, null, near, number);
            colour = own is > 0f and < 1f ? colour.Lerp(palette.Pick(look.Beyond, place, number, 1f), own) : colour;
            colour = rock is > 0f and < 1f ? colour.Lerp(tops.RockAt(place, number), rock) : colour;
            facets.Add(a, b, c, Facets.NormalOf(seemingA, seemingB, seemingC), colour.Shaded(1f + ((bowlA + bowlB + bowlC) * 0.34f)), shape.HazeAt(distance), BeyondMap.FadeAt(distance));
        }

        // A crater on the edge goes on beyond it.
        (Vector3 At, float Bowl) Seeming(Vector3 corner)
        {
            (float lift, float bowl) = LandTops.CraterAt(new Vector2(corner.X, corner.Z), near.Craters);
            return (corner + (Vector3.Up * lift), bowl);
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
