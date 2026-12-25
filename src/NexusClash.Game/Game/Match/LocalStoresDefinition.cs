using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored sizes of trays and Depots, for a Match mode where Goods lie in those instead of a Stockpile.</summary>
[GlobalClass]
public sealed partial class LocalStoresDefinition : Resource
{
    /// <summary>For how many batches the trays of a Lean building have room.</summary>
    [Export] public int LeanBatches { get; set; }

    /// <summary>For how many batches trays have room unless their Side says otherwise.</summary>
    [Export] public int NormalBatches { get; set; }

    /// <summary>For how many batches the trays of a Hoard building have room.</summary>
    [Export] public int HoardBatches { get; set; }

    /// <summary>How many of its Raw resource count as one batch at a Station.</summary>
    [Export] public int StationBatch { get; set; }

    /// <summary>How many shots count as one batch in a Turret's tray.</summary>
    [Export] public int TurretBatch { get; set; }

    /// <summary>How many Goods an HQ holds, whatever they are.</summary>
    [Export] public int HqRoom { get; set; }

    /// <summary>How far, in metres from its middle, the buildings stand that take from an HQ or a Depot.</summary>
    [Export] public float DepotReach { get; set; }

    /// <summary>How many Goods a Unit on foot carries at once from store to store.</summary>
    [Export] public int HandLoad { get; set; }

    public LocalStoresRecord ToRecord() => new()
    {
        LeanBatches = LeanBatches,
        NormalBatches = NormalBatches,
        HoardBatches = HoardBatches,
        StationBatch = StationBatch,
        TurretBatch = TurretBatch,
        HqRoom = HqRoom,
        DepotReach = DepotReach,
        HandLoad = HandLoad,
    };
}
