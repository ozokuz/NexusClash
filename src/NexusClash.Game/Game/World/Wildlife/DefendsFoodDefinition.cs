using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored <see cref="DefendsFood"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class DefendsFoodDefinition : AnimalHabitDefinition
{
    [Export] public string[] Foods { get; set; } = [];
    [Export] public float Radius { get; set; }
    [Export] public float Reach { get; set; }
    [Export] public float EatSeconds { get; set; }
    [Export] public float LeavesShare { get; set; }
    [Export] public float Smells { get; set; }

    public override AnimalHabit ToRecord() => new DefendsFood { Foods = [.. Foods.Select(good => new DefinitionId(good))], Radius = Radius, Reach = Reach, EatSeconds = EatSeconds, LeavesShare = LeavesShare, Smells = Smells };
}
