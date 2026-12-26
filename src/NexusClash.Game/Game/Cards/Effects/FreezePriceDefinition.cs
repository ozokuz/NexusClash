using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The price of the card's Good stays as it was when the card began, whatever is traded.</summary>
[GlobalClass]
public sealed partial class FreezePriceDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new FreezePrice();
}
