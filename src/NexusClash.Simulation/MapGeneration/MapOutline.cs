using System;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// First generator stage: rasterises the Shape into a <see cref="MapTerrain"/> of Width × Depth
/// cells. Cells outside the outline stay unwalkable; that edge replaces the old border walls.
/// </summary>
public static class MapOutline
{
    public static MapTerrain Rasterize(MapSettings settings, MapGenerationRules rules, MapRandom random)
    {
        int width = settings.Width;
        int depth = settings.EffectiveDepth;
        MapTerrain terrain = new(width, depth);
        Func<double, double, bool> contains = CreateShapeTest(settings.Shape, width, depth, rules, random);

        for (int z = 0; z < depth; z++)
        {
            for (int x = 0; x < width; x++)
            {
                // Cell centre in [-1, 1] across Width (u) and Depth (v).
                double u = ((x + 0.5) / width) * 2.0 - 1.0;
                double v = ((z + 0.5) / depth) * 2.0 - 1.0;
                terrain.SetInside(terrain.Index(x, z), contains(u, v));
            }
        }

        return terrain;
    }

    private static Func<double, double, bool> CreateShapeTest(MapShape shape, int width, int depth, MapGenerationRules rules, MapRandom random)
    {
        switch (shape)
        {
            case MapShape.Round:
                return (u, v) => u * u + v * v <= 1.0;
            case MapShape.Hourglass:
                {
                    double waist = random.Range(rules.HourglassWaistMin, rules.HourglassWaistMax);
                    bool pinchAlongDepth = depth >= width;
                    return (u, v) =>
                    {
                        double along = pinchAlongDepth ? v : u;
                        double across = pinchAlongDepth ? u : v;
                        double halfWidth = waist + (1.0 - waist) * SimMath.Pow(SimMath.Abs(along), 1.5);
                        return SimMath.Abs(across) <= halfWidth;
                    };
                }
            case MapShape.Irregular:
                return CreateIrregularTest(rules, random);
            default:
                return (_, _) => true;
        }
    }

    private static Func<double, double, bool> CreateIrregularTest(MapGenerationRules rules, MapRandom random)
    {
        int harmonics = rules.IrregularHarmonics;
        double minRadius = rules.IrregularMinRadius;
        double[] amplitude = new double[harmonics];
        double[] phase = new double[harmonics];
        for (int k = 0; k < harmonics; k++)
        {
            // Higher wobbles are smaller, so the edge stays a blob rather than a star.
            amplitude[k] = random.Range(rules.IrregularWobbleMin, rules.IrregularWobbleMax) / (1.0 + k * 0.5);
            phase[k] = random.Range(0.0, SimMath.Pi * 2.0);
        }

        double Wobble(double angle)
        {
            double r = 1.0;
            for (int k = 0; k < harmonics; k++)
            {
                r += amplitude[k] * SimMath.Cos((k + 2) * angle + phase[k]);
            }

            return r;
        }

        // Scale so the widest point of the blob touches the Width × Depth box.
        double max = 0.0;
        for (int i = 0; i < 360; i++)
        {
            max = SimMath.Max(max, Wobble(i * SimMath.Pi / 180.0));
        }

        return (u, v) =>
        {
            double radius = SimMath.Max(minRadius, Wobble(SimMath.Atan2(v, u)) / max);
            return u * u + v * v <= radius * radius;
        };
    }
}
