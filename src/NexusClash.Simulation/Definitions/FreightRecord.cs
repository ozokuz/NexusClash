namespace NexusClash.Simulation.Definitions;

/// <summary>What it costs to bring Goods from a building to its Side's nearest HQ or Warehouse: for each piece, by the way a Unit walks.</summary>
public sealed record FreightRecord
{
    /// <summary>What one piece costs for every <see cref="Cells"/> of the way, in hundredths of a Credit.</summary>
    public int HundredthsPerGood { get; init; }

    /// <summary>How many Build grid cells of the way cost that much.</summary>
    public int Cells { get; init; }
}
