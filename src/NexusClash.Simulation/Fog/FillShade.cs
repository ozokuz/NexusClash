namespace NexusClash.Simulation.Fog;

/// <summary>What woods and rock fields hide from one pair of eyes, cell by cell (<see cref="FillSight"/>). The default hides nothing.</summary>
internal readonly struct FillShade(ulong[]? seen, int number, int column, int row, int reach)
{
    /// <summary>Another one whenever it may hide something else than before.</summary>
    public int Number => number;

    /// <summary>True when cell (<paramref name="x"/>, <paramref name="z"/>) of the fog grid is hidden, or too far off for these eyes.</summary>
    public bool Hides(int x, int z)
    {
        if (seen == null)
        {
            return false;
        }

        int across = x - column + reach;
        int down = z - row + reach;
        int side = (2 * reach) + 1;
        if ((uint)across >= (uint)side || (uint)down >= (uint)side)
        {
            return true;
        }

        int bit = (down * side) + across;
        return (seen[bit >> 6] & (1UL << (bit & 63))) == 0;
    }
}
