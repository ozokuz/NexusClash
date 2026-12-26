using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>A Worker walks to the middle of the Glade and stays there. <see cref="CallWorker"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CallWorkerDefinition : EventEffectDefinition
{
    [Export] public Whose Whose { get; set; }

    public override EventEffect ToRecord() => new CallWorker(Whose);
}
