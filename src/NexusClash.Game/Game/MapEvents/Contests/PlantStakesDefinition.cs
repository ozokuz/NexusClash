using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>Somebody plants a stake at one place after the other, and whoever stands there holds it. <see cref="PlantStakes"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PlantStakesDefinition : ContestDefinition
{
    /// <summary>What each stake is worth in Claims, in the order they are planted.</summary>
    [Export] public int[] Claims { get; set; } = [];

    /// <summary>How long it takes until the first is planted, in seconds.</summary>
    [Export] public int LeadSeconds { get; set; }

    /// <summary>How long the walker waits at each, in seconds.</summary>
    [Export] public int WaitSeconds { get; set; }

    /// <summary>How long the way to the next takes at most, in seconds.</summary>
    [Export] public int LongestLegSeconds { get; set; }

    /// <summary>The id of the Unit that plants them.</summary>
    [Export] public string Walker { get; set; } = string.Empty;

    public override ContestRules ToRecord() => new PlantStakes([.. Claims], LeadSeconds, WaitSeconds, LongestLegSeconds, new DefinitionId(Walker));
}
