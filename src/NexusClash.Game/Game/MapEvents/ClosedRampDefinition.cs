using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.MapEvents;

/// <summary>Editor-authored choice of the Ramp that begins a match closed. <see cref="ClosedRampRules"/> has it in full.</summary>
[GlobalClass]
public sealed partial class ClosedRampDefinition : Resource
{
    /// <summary>What for, in lowercase snake_case: the <see cref="MapEventDefinition.Use"/> of the event that opens it.</summary>
    [Export] public string Use { get; set; } = string.Empty;

    /// <summary>By how much one Team's way to it may be shorter than another's, in thousandths of the longer one.</summary>
    [Export] public int UnfairPerMille { get; set; }

    /// <summary>How large the flat ground above it is at least, in cells.</summary>
    [Export] public int LeastCells { get; set; } = 1;

    /// <summary>By how much it shortens the way up there for some Team at least, in thousandths.</summary>
    [Export] public int LeastGainPerMille { get; set; }

    /// <summary>How much longer the ways everybody needs may be while it is closed, in thousandths.</summary>
    [Export] public int MostDetourPerMille { get; set; }

    public ClosedRampRules ToRecord() => new(new DefinitionId(Use), UnfairPerMille, LeastCells, LeastGainPerMille, MostDetourPerMille);
}
