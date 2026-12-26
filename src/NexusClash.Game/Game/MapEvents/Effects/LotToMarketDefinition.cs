using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>What nobody wanted goes on its Shelf. <see cref="LotToMarket"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LotToMarketDefinition : EventEffectDefinition
{
    public override EventEffect ToRecord() => new LotToMarket();
}
