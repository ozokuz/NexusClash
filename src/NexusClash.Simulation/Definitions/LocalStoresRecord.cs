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

    /// <summary>The share of an HQ or a Depot that waste of all kinds may fill together. The rest stays free for what somebody wants.</summary>
    public float WasteShare { get; init; } = 1f;

    /// <summary>
    /// How many of each Good that lines, Stations or workshops bring to an HQ or a Depot it has room for whatever the others do, as far as its
    /// room goes round. Without it one Good fills the place, and then nothing that is made nearby can leave its tray.
    /// </summary>
    public int RoomPerGood { get; init; }

    /// <summary>While a circle has less of a food than this share of <see cref="RoomPerGood"/>, in percent, its haulers bring that before they clear anything else.</summary>
    public int ToLiveByPercent { get; init; }

    /// <summary>How far, in metres from its middle, the buildings stand that belong to an HQ or a Depot.</summary>
    public float DepotReach { get; init; }

    /// <summary>How many Goods a Unit on foot carries at once from store to store.</summary>
    public int HandLoad { get; init; }

    /// <summary>The most Workers that haul for one HQ or Depot.</summary>
    public int MaxHaulers { get; init; }

    /// <summary>How many Workers haul for a new HQ until its Side says otherwise.</summary>
    public int HqHaulers { get; init; }

    /// <summary>How many Workers haul for a new Depot until its Side says otherwise.</summary>
    public int DepotHaulers { get; init; }

    /// <summary>How often, in seconds, an HQ or Depot looks for idle Workers and has those that wait look for a job.</summary>
    public float HaulerLookSeconds { get; init; }

    /// <summary>Below this share of its room an In-tray is served with less than a full load too.</summary>
    public float LowTrayShare { get; init; }

    /// <summary>How long, in seconds, haulers leave a building alone that one of them found no way to.</summary>
    public float UnreachableSeconds { get; init; }

    /// <summary>How long, in seconds, a raider stands beside an enemy tray, Depot or Cart without being hit before it has an armful (<see cref="HandLoad"/>).</summary>
    public float RaidSeconds { get; init; }

    /// <summary>The most raiders that take from one building or Cart at once.</summary>
    public int RaidersPerTarget { get; init; }

    /// <summary>How much of its speed is left to a raider who carries something.</summary>
    public float LoadedSpeed { get; init; }

    /// <summary>What share of the Goods in a destroyed building or Cart is left on the ground.</summary>
    public float CrateShare { get; init; }

    /// <summary>How long, in seconds, crates lie on the ground before they are gone.</summary>
    public float CrateSeconds { get; init; }

    /// <summary>How near a raider has to be to a Cart to hold it up, in metres.</summary>
    public float RobReach { get; init; }

    /// <summary>How near its Station a Worker waits for room for its load, in metres: near enough that it may step out of the way of others.</summary>
    public float StationWaitReach { get; init; }

    /// <summary>For how many batches trays of <paramref name="size"/> have room.</summary>
    public int BatchesOf(Goods.TraySize size) => size switch
    {
        NexusClash.Simulation.Goods.TraySize.Lean => LeanBatches,
        NexusClash.Simulation.Goods.TraySize.Hoard => HoardBatches,
        _ => NormalBatches,
    };
}
