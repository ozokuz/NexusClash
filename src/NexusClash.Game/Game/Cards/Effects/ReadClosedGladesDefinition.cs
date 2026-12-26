using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Workers of the Side learn at the edge of a closed Glade all that is inside.</summary>
[GlobalClass]
public sealed partial class ReadClosedGladesDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new ReadClosedGlades();
}
