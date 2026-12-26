using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>The highest bid gets the lot. <see cref="SellLot"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SellLotDefinition : EventEffectDefinition
{
    /// <summary>What the others pay of their bids, in thousandths.</summary>
    [Export] public int LosersPerMille { get; set; }

    public override EventEffect ToRecord() => new SellLot(LosersPerMille);
}
