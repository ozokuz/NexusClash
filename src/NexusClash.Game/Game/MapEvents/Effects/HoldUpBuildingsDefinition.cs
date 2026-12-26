using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Makes the nearest buildings of a Side stand still. <see cref="HoldUpBuildings"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HoldUpBuildingsDefinition : EventEffectDefinition
{
    [Export] public Whose Whose { get; set; } = Whose.Winner;
    [Export] public int Count { get; set; } = 1;
    [Export] public int Seconds { get; set; }

    public override EventEffect ToRecord() => new HoldUpBuildings(Whose, Count, Seconds);
}
