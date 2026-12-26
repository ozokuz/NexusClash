using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Workers of the Side go on at a Deposit that is empty.</summary>
[GlobalClass]
public sealed partial class DigEmptyDepositsDefinition : CardEffectDefinition
{
    /// <summary>How fast they are there, in thousandths of their speed.</summary>
    [Export] public int SpeedPerMille { get; set; }

    public override CardEffect ToRecord() => new DigEmptyDeposits(SpeedPerMille);
}
