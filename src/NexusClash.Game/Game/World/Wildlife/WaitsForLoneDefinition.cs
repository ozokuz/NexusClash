using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored <see cref="WaitsForLone"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class WaitsForLoneDefinition : AnimalHabitDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float Reach { get; set; }
    [Export] public float TogetherRadius { get; set; }
    [Export] public float MovesWithin { get; set; }
    [Export] public string KeptOffBy { get; set; } = string.Empty;

    public override AnimalHabit ToRecord() => new WaitsForLone { Radius = Radius, Reach = Reach, TogetherRadius = TogetherRadius, MovesWithin = MovesWithin, KeptOffBy = KeptOffBy.Length > 0 ? new DefinitionId(KeptOffBy) : null };
}
