using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="LoosenStar"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class LoosenStarDefinition : EventEffectDefinition
{
    [Export] public int Damage { get; set; }
    [Export] public int Cells { get; set; }
    [Export] public int Seconds { get; set; }

    public override EventEffect ToRecord() => new LoosenStar(Damage, Cells, Seconds);
}
