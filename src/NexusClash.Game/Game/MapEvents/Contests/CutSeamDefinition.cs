using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>A seam that breaks if one goes on too long. <see cref="CutSeam"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CutSeamDefinition : FieldContestDefinition
{
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int Pieces { get; set; }

    /// <summary>How long a Worker needs for one.</summary>
    [Export] public int CutSeconds { get; set; }

    /// <summary>How many lie in one heap.</summary>
    [Export] public int Heap { get; set; }

    /// <summary>The first number of cuts at which it may break.</summary>
    [Export] public int BreaksFrom { get; set; }

    /// <summary>The last.</summary>
    [Export] public int BreaksTo { get; set; }

    /// <summary>For how long nobody may be there for it to settle.</summary>
    [Export] public int QuietSeconds { get; set; }

    /// <summary>What it holds as a Deposit.</summary>
    [Export] public int Yield { get; set; }

    public override ContestRules ToRecord() => new CutSeam(new DefinitionId(Good), Pieces, CutSeconds, Heap, BreaksFrom, BreaksTo, QuietSeconds, Yield);
}
