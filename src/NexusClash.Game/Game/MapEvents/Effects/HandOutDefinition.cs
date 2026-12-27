using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Gives the crew things to carry. <see cref="HandOut"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HandOutDefinition : EventEffectDefinition
{
    [Export] public BurdenDefinition? Burden { get; set; }
    [Export] public int Count { get; set; } = 1;

    /// <summary>To whose HQ they bring them.</summary>
    [Export] public Whose To { get; set; } = Whose.Winner;

    public override System.Collections.Generic.IEnumerable<BurdenDefinition> Burdens => Burden == null ? [] : [Burden];

    public override EventEffect ToRecord() => new HandOut(Burden?.ToRecord() ?? throw new System.InvalidOperationException("Something handed out in a Glade is missing."), Count, To);
}
