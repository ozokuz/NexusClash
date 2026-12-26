using Godot;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Contests;

/// <summary>Editor-authored numbers of what one does at a Map event; one class for each <see cref="ContestRules"/> of the simulation.</summary>
public abstract partial class ContestDefinition : Resource
{
    /// <summary>How its score looks on the event's card, a <see cref="Ui.Hud.MapEvents.ContestBoard"/>; null for a contest without one.</summary>
    [Export] public PackedScene? Board { get; set; }

    public abstract ContestRules ToRecord();
}
