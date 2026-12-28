namespace NexusClash.Simulation.MapGeneration;

/// <summary>Soft hills and hollows over a grid of cells, between 0 and 1.</summary>
internal static class FillNoise
{
    /// <param name="size">How many cells it is from one drawn value to the next.</param>
    public static double[] Make(MapRandom random, int cellsX, int cellsZ, int size)
    {
        int columns = (cellsX / size) + 2;
        double[] drawn = new double[columns * ((cellsZ / size) + 2)];
        for (int i = 0; i < drawn.Length; i++)
        {
            drawn[i] = random.NextDouble();
        }

        double[] noise = new double[cellsX * cellsZ];
        for (int z = 0; z < cellsZ; z++)
        {
            double down = Smooth((double)(z % size) / size);
            for (int x = 0; x < cellsX; x++)
            {
                double across = Smooth((double)(x % size) / size);
                int corner = ((z / size) * columns) + (x / size);
                double near = (drawn[corner] * (1 - across)) + (drawn[corner + 1] * across);
                double far = (drawn[corner + columns] * (1 - across)) + (drawn[corner + columns + 1] * across);
                noise[(z * cellsX) + x] = (near * (1 - down)) + (far * down);
            }
        }

        return noise;
    }

    private static double Smooth(double share) => share * share * (3 - (2 * share));
}
