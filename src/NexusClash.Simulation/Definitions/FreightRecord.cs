using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Definitions;

/// <summary>What it costs to bring Goods from a building to its Side's nearest HQ or Warehouse: for each piece, by the way a Unit walks.</summary>
public sealed record FreightRecord
{
    /// <summary>What one piece costs for every <see cref="Cells"/> of the way, in hundredths of a Credit.</summary>
    public int HundredthsPerGood { get; init; }

    /// <summary>How many Build grid cells of the way cost that much.</summary>
    public int Cells { get; init; }

    /// <summary>
    /// What each piece costs over <paramref name="way"/> tenths of a cell; nothing when no store can be reached at all. It is rounded for one
    /// piece, so a small load costs as much a piece as a big one.
    /// </summary>
    public Credits CostOf(int? way) => new((long)HundredthsPerGood * (way ?? 0) / (Cells * 10L));
}
