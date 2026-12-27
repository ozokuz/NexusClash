using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="ImpressNeighbours"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class ImpressNeighboursDefinition : EventEffectDefinition
{
    [Export] public int Liking { get; set; }

    public override EventEffect ToRecord() => new ImpressNeighbours(Liking);
}
