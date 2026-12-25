using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored rule of a Faction that lives off wrecks: what everything destroyed near its Sides leaves
/// on the ground, whoever owned it. <see cref="WreckageRecord"/> has the rule in full.
/// </summary>
[GlobalClass]
public sealed partial class WreckageDefinition : Resource
{
    /// <summary>The id of the Good a Pile holds.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How near the wreck a Unit or building of the Side must be, in metres.</summary>
    [Export] public float Range { get; set; }

    /// <summary>The share of all the Goods a building cost that it leaves.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float BuildingShare { get; set; }

    /// <summary>The share of all the Goods a Unit cost to make or Retrain that it leaves.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float UnitShare { get; set; }

    /// <summary>The least a Unit leaves.</summary>
    [Export] public int UnitMinimum { get; set; }

    /// <summary>How long a Pile lies there.</summary>
    [Export] public float Seconds { get; set; }

    public WreckageRecord ToRecord() => new()
    {
        Good = new DefinitionId(Good),
        Range = Range,
        BuildingShare = BuildingShare,
        UnitShare = UnitShare,
        UnitMinimum = UnitMinimum,
        Seconds = Seconds,
    };
}
