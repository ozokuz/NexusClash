using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored long shifts, Tools, upgrades and burning waste of a Match mode with trays. <see cref="WorkshopsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class WorkshopsDefinition : Resource
{
    /// <summary>What a long shift multiplies the speed of a building with a crew by.</summary>
    [Export] public float LongShiftSpeed { get; set; } = 1f;

    /// <summary>The id of the Good that makes a factory faster while it has some; empty when none does.</summary>
    [Export] public string Tools { get; set; } = string.Empty;

    /// <summary>What they multiply its speed by.</summary>
    [Export] public float ToolsSpeed { get; set; } = 1f;

    /// <summary>For how many batches one of them lasts.</summary>
    [Export] public int BatchesPerTools { get; set; }

    /// <summary>How many wait in the In-tray besides the one in use.</summary>
    [Export] public int ToolsKept { get; set; }

    /// <summary>What making a factory Bigger takes; null when nobody can.</summary>
    [Export] public BiggerDefinition? Bigger { get; set; }

    /// <summary>What making a factory Cleaner takes; null when nobody can.</summary>
    [Export] public CleanerDefinition? Cleaner { get; set; }

    /// <summary>The id of the waste that burns when its heap is destroyed; empty for none.</summary>
    [Export] public string BurningWaste { get; set; } = string.Empty;

    /// <summary>How far from the edge of its heap that fire hurts, in metres.</summary>
    [Export] public float FireRadius { get; set; }

    /// <summary>What the fire of a full heap does.</summary>
    [Export] public int FireDamage { get; set; }

    public WorkshopsRecord ToRecord() => new()
    {
        LongShiftSpeed = LongShiftSpeed,
        Tools = AuthoredGoods.ToOptionalId(Tools),
        ToolsSpeed = ToolsSpeed,
        BatchesPerTools = BatchesPerTools,
        ToolsKept = ToolsKept,
        Bigger = Bigger?.ToRecord(),
        Cleaner = Cleaner?.ToRecord(),
        BurningWaste = AuthoredGoods.ToOptionalId(BurningWaste),
        FireRadius = FireRadius,
        FireDamage = FireDamage,
    };
}
