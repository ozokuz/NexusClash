using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Beasts pull Carts of the winner. <see cref="HarnessBeasts"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HarnessBeastsDefinition : EventEffectDefinition
{
    [Export] public int Count { get; set; } = 1;

    /// <summary>How much of a load each pulls, in thousandths.</summary>
    [Export] public int LoadPerMille { get; set; } = 2000;

    public override EventEffect ToRecord() => new HarnessBeasts(Count, LoadPerMille);
}
