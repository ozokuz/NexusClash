using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The building, or every building of the Side, works faster or slower. <see cref="ChangeSpeed"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ChangeSpeedDefinition : CardEffectDefinition
{
    /// <summary>Its speed while the card works, in thousandths.</summary>
    [Export] public int PerMille { get; set; } = 1000;

    /// <summary>Its speed in the card's aftermath, in thousandths; 0 closes it.</summary>
    [Export] public int AfterPerMille { get; set; } = 1000;

    public override CardEffect ToRecord() => new ChangeSpeed(PerMille, AfterPerMille);
}
