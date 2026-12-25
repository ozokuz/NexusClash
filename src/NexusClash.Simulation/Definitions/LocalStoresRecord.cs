namespace NexusClash.Simulation.Definitions;

/// <summary>The rules of a Match mode where Goods lie in trays and Depots (<see cref="Goods.LogisticsKind.LocalStores"/>): how much fits where, and how much one pair of hands carries.</summary>
public sealed record LocalStoresRecord
{
    /// <summary>For how many batches a Lean building's trays have room.</summary>
    public int LeanBatches { get; init; }

    /// <summary>For how many batches a building's trays have room unless its Side says otherwise.</summary>
    public int NormalBatches { get; init; }

    /// <summary>For how many batches a Hoard building's trays have room.</summary>
    public int HoardBatches { get; init; }

    /// <summary>How many of its Raw resource count as one batch in the Out-tray of a Station.</summary>
    public int StationBatch { get; init; }

    /// <summary>How many shots count as one batch in the In-tray of a Turret.</summary>
    public int TurretBatch { get; init; }

    /// <summary>How many Goods an HQ holds, whatever they are. A Depot names its own (<see cref="BuildingRecord.DepotRoom"/>).</summary>
    public int HqRoom { get; init; }

    /// <summary>How far, in metres from its middle, the buildings stand that belong to an HQ or a Depot.</summary>
    public float DepotReach { get; init; }

    /// <summary>How many Goods a Unit on foot carries at once from store to store.</summary>
    public int HandLoad { get; init; }

    /// <summary>For how many batches trays of <paramref name="size"/> have room.</summary>
    public int BatchesOf(Goods.TraySize size) => size switch
    {
        NexusClash.Simulation.Goods.TraySize.Lean => LeanBatches,
        NexusClash.Simulation.Goods.TraySize.Hoard => HoardBatches,
        _ => NormalBatches,
    };
}
