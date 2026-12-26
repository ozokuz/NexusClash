using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored power of a Match mode that has it.</summary>
[GlobalClass]
public sealed partial class PowerDefinition : Resource
{
    /// <summary>What a factory or a Production building uses while it works.</summary>
    [Export] public int MachineUse { get; set; }

    [Export] public PowerCircuit MachineCircuit { get; set; } = PowerCircuit.Work;

    /// <summary>What a Turret uses all the time.</summary>
    [Export] public int TurretUse { get; set; }

    [Export] public PowerCircuit TurretCircuit { get; set; } = PowerCircuit.Vital;

    /// <summary>How many hands each of a crew counts for with all the power it wants.</summary>
    [Export] public float HandsPerWorker { get; set; } = 2f;

    /// <summary>How many Workers it takes to turn the wheel of a Generator whose fire went out.</summary>
    [Export] public int WheelWorkers { get; set; }

    [Export] public float WheelSeconds { get; set; }

    /// <summary>How exactly a rival can tell where smoke rises out of the Fog: to a square of this many cells.</summary>
    [Export] public int SmokeCells { get; set; }

    /// <summary>How far an Accumulator with power in it hurts when it is destroyed, in metres.</summary>
    [Export] public float BurstRadius { get; set; }

    /// <summary>What a full one does there.</summary>
    [Export] public int BurstDamage { get; set; }

    /// <summary>The id of the Accumulator every Faction may place that has none of its own; empty for none.</summary>
    [Export] public string Accumulator { get; set; } = string.Empty;

    public PowerRecord ToRecord() => new()
    {
        Machines = new PowerUseRecord { Amount = MachineUse, Circuit = MachineCircuit },
        Turrets = new PowerUseRecord { Amount = TurretUse, Circuit = TurretCircuit },
        HandsPerWorker = HandsPerWorker,
        WheelWorkers = WheelWorkers,
        WheelSeconds = WheelSeconds,
        SmokeCells = SmokeCells,
        BurstRadius = BurstRadius,
        BurstDamage = BurstDamage,
        Accumulator = AuthoredGoods.ToOptionalId(Accumulator),
    };
}
