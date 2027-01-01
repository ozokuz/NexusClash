using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: how a fill stands in groups among the pieces of another (<see cref="FillGroupRecord"/>).</summary>
[GlobalClass]
public sealed partial class FillGroupDefinition : Resource
{
    /// <summary>The id of the fill it stands among. That has to be the first of the same list.</summary>
    [Export] public string Fill { get; set; } = string.Empty;

    /// <summary>How many of those pieces are its own, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000")] public int PerMille { get; set; }

    /// <summary>How many pieces a group has at least, and at most.</summary>
    [Export] public int Least { get; set; } = 1;
    [Export] public int Most { get; set; } = 1;

    /// <summary>How many pieces the one group near each HQ has; 0 for none.</summary>
    [Export] public int NearHq { get; set; }

    /// <summary>Within how many metres of its HQ that group begins. No other lies within that of any HQ.</summary>
    [Export] public float HqReach { get; set; }

    public FillGroupRecord ToRecord() => new(new DefinitionId(Fill), PerMille, Least, Most, NearHq, HqReach);
}
