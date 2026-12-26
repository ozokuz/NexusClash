using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Buildings the Side chooses need no crew.</summary>
[GlobalClass]
public sealed partial class RunWithoutCrewDefinition : CardEffectDefinition
{
    /// <summary>How many it may choose.</summary>
    [Export] public int Buildings { get; set; }

    public override CardEffect ToRecord() => new RunWithoutCrew(Buildings);
}
