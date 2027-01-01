using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored <see cref="TakesGoods"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class TakesGoodsDefinition : AnimalHabitDefinition
{
    [Export] public float Radius { get; set; }
    [Export] public float GuardRadius { get; set; }
    [Export] public int MostInNest { get; set; }
    [Export] public float NestSeconds { get; set; }

    public override AnimalHabit ToRecord() => new TakesGoods { Radius = Radius, GuardRadius = GuardRadius, MostInNest = MostInNest, NestSeconds = NestSeconds };
}
