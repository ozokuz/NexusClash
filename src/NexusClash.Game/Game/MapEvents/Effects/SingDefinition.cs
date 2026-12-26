using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Everybody with ears near the Glade sleeps. <see cref="Sing"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SingDefinition : EventEffectDefinition
{
    [Export] public int Seconds { get; set; }
    [Export] public int Cells { get; set; }
    [Export] public int Grows { get; set; }
    [Export] public int Most { get; set; }
    [Export] public bool SparesWinner { get; set; }

    public override EventEffect ToRecord() => new Sing(Seconds, Cells, Grows, Most, SparesWinner);
}
