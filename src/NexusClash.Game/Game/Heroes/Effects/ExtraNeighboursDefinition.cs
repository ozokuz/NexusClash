using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on an own building: for a while it counts as touching more fitting neighbours, above the most that count too.</summary>
[GlobalClass]
public sealed partial class ExtraNeighboursDefinition : AbilityEffectDefinition
{
    [Export] public float Seconds { get; set; }
    [Export] public int Neighbours { get; set; }

    public override AbilityEffect ToRecord() => new ExtraNeighbours(Seconds, Neighbours);
}
