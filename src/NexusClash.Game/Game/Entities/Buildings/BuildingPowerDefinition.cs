using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored part a building has in a power network, in a Match mode that has them.</summary>
[GlobalClass]
public sealed partial class BuildingPowerDefinition : Resource
{
    /// <summary>The power it makes: an automatic factory while its fire burns, any other building all the time.</summary>
    [Export] public int Makes { get; set; }

    /// <summary>How far its wires reach to the next Pylon, in cells from edge to edge; 0 without wires.</summary>
    [Export] public int WireReach { get; set; }

    /// <summary>How far away a building may stand that it feeds, in cells from edge to edge.</summary>
    [Export] public int FeedReach { get; set; }

    /// <summary>How much it stores: so many units of power for one second.</summary>
    [Export] public int Stores { get; set; }

    /// <summary>What it uses, where that isn't what the Match mode says for its kind; 0 when it is.</summary>
    [Export] public int OwnUse { get; set; }

    /// <summary>The circuit it starts on, with an <see cref="OwnUse"/>.</summary>
    [Export] public PowerCircuit OwnCircuit { get; set; } = PowerCircuit.Work;

    /// <summary>True when it may stand across a Cliff.</summary>
    [Export] public bool StandsOnCliffs { get; set; }

    /// <summary>How it drives buildings beside it without wires; null for one that doesn't.</summary>
    [Export] public DriveDefinition? Drive { get; set; }

    public BuildingPowerRecord ToRecord() => new()
    {
        Makes = Makes,
        WireReach = WireReach,
        FeedReach = FeedReach,
        Stores = Stores,
        Uses = OwnUse > 0 ? new PowerUseRecord { Amount = OwnUse, Circuit = OwnCircuit } : null,
        StandsOnCliffs = StandsOnCliffs,
        Drive = Drive?.ToRecord(),
    };
}
