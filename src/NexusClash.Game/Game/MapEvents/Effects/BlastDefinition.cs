using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Something bursts in the middle of the Glade. <see cref="Blast"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BlastDefinition : EventEffectDefinition
{
    [Export] public int Cells { get; set; }
    [Export] public int Damage { get; set; }
    [Export] public bool BurnsCover { get; set; }

    public override EventEffect ToRecord() => new Blast(Cells, Damage, BurnsCover);
}
