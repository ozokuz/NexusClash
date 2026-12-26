using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>One Good is counted, and least is best. <see cref="HoldLeast"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HoldLeastDefinition : ContestDefinition
{
    /// <summary>The least and most the counted Good costs normally, in Credits.</summary>
    [Export] public int LeastPrice { get; set; }

    /// <summary>See <see cref="LeastPrice"/>.</summary>
    [Export] public int MostPrice { get; set; }

    /// <summary>The id of the Unit that goes round.</summary>
    [Export] public string Walker { get; set; } = string.Empty;

    public override ContestRules ToRecord() => new HoldLeast(LeastPrice, MostPrice, new DefinitionId(Walker));
}
