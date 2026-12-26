using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests;

/// <summary>Editor-authored numbers of what one does at a Map event; one class for each <see cref="ContestRules"/> of the simulation.</summary>
public abstract partial class ContestDefinition : Resource
{
    /// <summary>How its score looks on the event's card, a <see cref="Ui.Hud.MapEvents.ContestBoard"/>; null for a contest without one.</summary>
    [Export] public PackedScene? Board { get; set; }

    public abstract ContestRules ToRecord();

    /// <summary>What everybody learns from <paramref name="contest"/> once it is over; empty for nothing.</summary>
    public virtual string EndText(ContestView contest, MatchConfig config) => string.Empty;
}
