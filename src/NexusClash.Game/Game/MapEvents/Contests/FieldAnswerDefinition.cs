using Godot;

namespace NexusClash.MapEvents.Contests;

/// <summary>Something a Side can say at an event in open country, as a button on its card.</summary>
[GlobalClass]
public sealed partial class FieldAnswerDefinition : Resource
{
    /// <summary>What it is about, at the start of its row.</summary>
    [Export] public string Title { get; set; } = string.Empty;

    /// <summary>What it brings, in a few words.</summary>
    [Export] public string Text { get; set; } = string.Empty;

    [Export] public string Button { get; set; } = string.Empty;

    /// <summary>What happens when one says it, in full.</summary>
    [Export] public string Hint { get; set; } = string.Empty;

    /// <summary>What the contest calls it (<see cref="Simulation.Orders.MatchOrderKind.ChooseAtEvent"/>).</summary>
    [Export] public int Value { get; set; }

    /// <summary>In which phase of the contest it can be said; negative for any.</summary>
    [Export] public int Phase { get; set; } = -1;

    /// <summary>True when it is about a place, which the player then clicks.</summary>
    [Export] public bool NeedsPlace { get; set; }
}
