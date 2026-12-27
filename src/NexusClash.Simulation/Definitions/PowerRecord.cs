using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Definitions;

/// <summary>The power of a Match mode: who uses how much of it, and the rules every network shares. All power is in whole units.</summary>
public sealed record PowerRecord
{
    /// <summary>What a factory or a Production building uses while it works, unless its own record says otherwise.</summary>
    public PowerUseRecord Machines { get; init; } = new();

    /// <summary>What a Turret uses all the time, unless its own record says otherwise.</summary>
    public PowerUseRecord Turrets { get; init; } = new() { Circuit = PowerCircuit.Vital };

    /// <summary>How many hands each of a crew counts for with all the power it wants. More never makes the building faster than a full crew does.</summary>
    public float HandsPerWorker { get; init; } = 2f;

    /// <summary>How many Workers it takes to turn the wheel of a Generator whose fire went out.</summary>
    public int WheelWorkers { get; init; }

    /// <summary>How long they turn it.</summary>
    public float WheelSeconds { get; init; }

    /// <summary>How exactly a rival can tell where smoke rises out of the Fog: to a square of this many cells.</summary>
    public int SmokeCells { get; init; }

    /// <summary>How far from its edge an Accumulator with anything in it hurts when it is destroyed, in metres.</summary>
    public float BurstRadius { get; init; }

    /// <summary>What a full one does there; one half full does half of it.</summary>
    public int BurstDamage { get; init; }

    /// <summary>The Accumulator every Faction may place that has none of its own (<see cref="FactionPowerRecord.Accumulator"/>).</summary>
    public DefinitionId? Accumulator { get; init; }
}

/// <summary>How much power a building uses while it has work, and the circuit it starts on.</summary>
public sealed record PowerUseRecord
{
    public int Amount { get; init; }

    public PowerCircuit Circuit { get; init; } = PowerCircuit.Work;
}

/// <summary>What a building does in a power network, in a Match mode that has them.</summary>
public sealed record BuildingPowerRecord
{
    /// <summary>The power it makes: an automatic factory while its fire burns, any other building all the time. Such a building uses none.</summary>
    public int Makes { get; init; }

    /// <summary>How far its wires reach to the next one that has any, in cells from edge to edge; 0 for one without wires. The one that reaches further counts.</summary>
    public int WireReach { get; init; }

    /// <summary>How far away a building may stand that it feeds, in cells from edge to edge.</summary>
    public int FeedReach { get; init; }

    /// <summary>How much it stores: so many units of power for one second.</summary>
    public int Stores { get; init; }

    /// <summary>What it uses; null when the Match mode says (<see cref="PowerRecord"/>).</summary>
    public PowerUseRecord? Uses { get; init; }

    /// <summary>True when it may stand across a Cliff.</summary>
    public bool StandsOnCliffs { get; init; }

    /// <summary>How it drives the buildings close to it without any wires; null for one that doesn't. How much power it makes says nothing then.</summary>
    public DriveRecord? Drive { get; init; }

    /// <summary>True for a Pylon, or whatever does its work.</summary>
    public bool HasWires => WireReach > 0;

    /// <summary>The same with a Relic in it that feeds and carries power as far as <paramref name="cells"/> cells.</summary>
    public BuildingPowerRecord ReachingAtLeast(int cells) => this with { WireReach = SimMath.Max(WireReach, cells), FeedReach = SimMath.Max(FeedReach, cells) };
}

/// <summary>What power means for a Faction, in a Match mode that has it.</summary>
public sealed record FactionPowerRecord
{
    /// <summary>True when a building nobody works in needs power to do anything.</summary>
    public bool StandsStillWithout { get; init; }

    /// <summary>The Accumulator its Sides place instead of the one everyone else has; null when they place that.</summary>
    public DefinitionId? Accumulator { get; init; }

    /// <summary>The Charging Station its Sides may place in a Match mode with batteries; null for a Faction that needs none.</summary>
    public DefinitionId? ChargingStation { get; init; }
}
