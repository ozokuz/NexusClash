using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Editor-authored <see cref="LoosenStar"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class LoosenStarDefinition : EventEffectDefinition
{
    [Export] public int Damage { get; set; } = 12;
    [Export] public int Cells { get; set; } = 2;
    [Export] public int Seconds { get; set; } = 40;

    public override EventEffect ToRecord() => new LoosenStar(Damage, Cells, Seconds);
}
