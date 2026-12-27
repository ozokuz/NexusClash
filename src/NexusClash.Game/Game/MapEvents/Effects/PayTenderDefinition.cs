using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>A job is paid, or fined when it wasn't done. <see cref="PayTender"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PayTenderDefinition : EventEffectDefinition
{
    /// <summary>The fine, in thousandths of the price that was asked for.</summary>
    [Export] public int FinePerMille { get; set; }

    public override EventEffect ToRecord() => new PayTender(FinePerMille);
}
