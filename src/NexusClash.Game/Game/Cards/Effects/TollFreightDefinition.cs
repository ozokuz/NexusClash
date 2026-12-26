using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Freight whose way passes the place costs more, and the sender gets the difference. <see cref="TollFreight"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TollFreightDefinition : CardEffectDefinition
{
    /// <summary>What it adds to the Freight, in thousandths.</summary>
    [Export] public int ExtraPerMille { get; set; }

    /// <summary>How near a way has to come to pass it, in metres.</summary>
    [Export] public float Width { get; set; }

    public override CardEffect ToRecord() => new TollFreight(ExtraPerMille, Width);
}
