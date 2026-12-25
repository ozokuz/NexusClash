using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>What the Side sells moves its price later.</summary>
[GlobalClass]
public sealed partial class DelaySalesDefinition : CardEffectDefinition
{
    /// <summary>How much later, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    public override CardEffect ToRecord() => new DelaySales(Seconds);
}
