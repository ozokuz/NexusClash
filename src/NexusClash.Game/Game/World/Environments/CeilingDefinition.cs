using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: the ceiling over a world under the ground. <see cref="CeilingRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CeilingDefinition : Resource
{
    /// <summary>The id of the kind of cover that is ground under a ceiling that holds.</summary>
    [Export] public string Kind { get; set; } = string.Empty;

    /// <summary>How far from its edge a finished building holds it, and how far an HQ does, in metres.</summary>
    [Export] public float BuildingReach { get; set; }
    [Export] public float HqReach { get; set; }

    /// <summary>A Storm brings down one piece for every so many cells that nothing holds, and at most so many.</summary>
    [Export] public int CellsPerFall { get; set; }
    [Export] public int MostFalls { get; set; }

    /// <summary>What the ground looks like where nothing holds it; null draws nothing (<see cref="Cover.LooseCeilingView"/>).</summary>
    [Export] public Material? Ground { get; set; }

    public CeilingRecord ToRecord() => new() { Kind = new DefinitionId(Kind), BuildingReach = BuildingReach, HqReach = HqReach, CellsPerFall = CellsPerFall, MostFalls = MostFalls };
}
