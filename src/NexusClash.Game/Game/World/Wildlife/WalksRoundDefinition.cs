using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored <see cref="WalksRound"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class WalksRoundDefinition : AnimalHabitDefinition
{
    [Export] public int Stops { get; set; }
    [Export] public int MostHpInWay { get; set; }
    [Export] public float ShunRadius { get; set; }
    [Export] public float Reach { get; set; }

    public override AnimalHabit ToRecord() => new WalksRound { Stops = Stops, MostHpInWay = MostHpInWay, ShunRadius = ShunRadius, Reach = Reach };
}
