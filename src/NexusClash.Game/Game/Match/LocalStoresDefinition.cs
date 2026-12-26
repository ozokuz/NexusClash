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

    /// <summary>The share of an HQ or a Depot that waste may fill.</summary>
    [Export(PropertyHint.Range, "0.01,1")] public float WasteShare { get; set; } = 1f;

    /// <summary>How many of each Good that comes to an HQ or a Depot it keeps room for, whatever the others do.</summary>
    [Export] public int RoomPerGood { get; set; }

    /// <summary>While a circle has less of a food than this share of that room, in percent, its haulers bring it before they clear anything else.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int ToLiveByPercent { get; set; }

    /// <summary>How far, in metres from its middle, the buildings stand that take from an HQ or a Depot.</summary>
    [Export] public float DepotReach { get; set; }

    /// <summary>How many Goods a Unit on foot carries at once from store to store.</summary>
    [Export] public int HandLoad { get; set; }

    /// <summary>The most Workers that haul for one HQ or Depot.</summary>
    [Export] public int MaxHaulers { get; set; }

    /// <summary>How many Workers haul for a new HQ until its Side says otherwise.</summary>
    [Export] public int HqHaulers { get; set; }

    /// <summary>How many Workers haul for a new Depot until its Side says otherwise.</summary>
    [Export] public int DepotHaulers { get; set; }

    /// <summary>How often, in seconds, an HQ or Depot looks for idle Workers and has those that wait look for a job.</summary>
    [Export] public float HaulerLookSeconds { get; set; }

    /// <summary>Below this share of its room an In-tray is served with less than a full load too.</summary>
    [Export] public float LowTrayShare { get; set; }

    /// <summary>How long, in seconds, haulers leave a building alone that one of them found no way to.</summary>
    [Export] public float UnreachableSeconds { get; set; }

    /// <summary>How long, in seconds, a raider stands beside an enemy tray, Depot or Cart unhurt before it has an armful.</summary>
    [Export] public float RaidSeconds { get; set; }

    /// <summary>The most raiders that take from one building or Cart at once.</summary>
    [Export] public int RaidersPerTarget { get; set; }

    /// <summary>How much of its speed is left to a raider who carries something.</summary>
    [Export] public float LoadedSpeed { get; set; }

    /// <summary>What share of the Goods in a destroyed building or Cart is left on the ground.</summary>
    [Export] public float CrateShare { get; set; }

    /// <summary>How long, in seconds, crates lie on the ground before they are gone.</summary>
    [Export] public float CrateSeconds { get; set; }

    /// <summary>How near a raider has to be to a Cart to hold it up, in metres.</summary>
    [Export] public float RobReach { get; set; }

    /// <summary>How near its Station a Worker waits for room for its load, in metres: near enough that it may step out of the way of others.</summary>
    [Export] public float StationWaitReach { get; set; }

    public LocalStoresRecord ToRecord() => new()
    {
        LeanBatches = LeanBatches,
        NormalBatches = NormalBatches,
        HoardBatches = HoardBatches,
        StationBatch = StationBatch,
        TurretBatch = TurretBatch,
        HqRoom = HqRoom,
        WasteShare = WasteShare,
        RoomPerGood = RoomPerGood,
        ToLiveByPercent = ToLiveByPercent,
        DepotReach = DepotReach,
        HandLoad = HandLoad,
        MaxHaulers = MaxHaulers,
        HqHaulers = HqHaulers,
        DepotHaulers = DepotHaulers,
        HaulerLookSeconds = HaulerLookSeconds,
        LowTrayShare = LowTrayShare,
        UnreachableSeconds = UnreachableSeconds,
        RaidSeconds = RaidSeconds,
        RaidersPerTarget = RaidersPerTarget,
        LoadedSpeed = LoadedSpeed,
        CrateShare = CrateShare,
        CrateSeconds = CrateSeconds,
        RobReach = RobReach,
        StationWaitReach = StationWaitReach,
    };
}
