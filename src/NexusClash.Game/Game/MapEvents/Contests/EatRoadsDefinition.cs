using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>Something that eats the busiest road until it is drummed away. <see cref="EatRoads"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EatRoadsDefinition : FieldContestDefinition
{
    /// <summary>From the Call to its first meal.</summary>
    [Export] public int WarnSeconds { get; set; }

    /// <summary>From one meal to the next.</summary>
    [Export] public int EverySeconds { get; set; }

    /// <summary>How long the piece of road is that it eats, in cells.</summary>
    [Export] public int Cells { get; set; }
    [Export] public int MostMeals { get; set; }
    [Export] public int Drums { get; set; }

    /// <summary>How far apart drums stand where the Map has too few places for them, in metres.</summary>
    [Export] public float DrumsApart { get; set; }

    /// <summary>How many people of one Team each drum takes.</summary>
    [Export] public int Crew { get; set; }

    /// <summary>How long all of them have to be beaten at once.</summary>
    [Export] public int BeatSeconds { get; set; }
    [Export] public int DrumRenown { get; set; }

    /// <summary>What its last hole is full of.</summary>
    [Export] public string Ore { get; set; } = string.Empty;
    [Export] public int OreCount { get; set; }

    /// <summary>For how long it is to be seen after a meal, in seconds.</summary>
    [Export] public int UpSeconds { get; set; }

    public override ContestRules ToRecord() => new EatRoads(WarnSeconds, EverySeconds, Cells, MostMeals, Drums, DrumsApart, Crew, BeatSeconds, DrumRenown, new DefinitionId(Ore), OreCount, UpSeconds);
}
