using Godot;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Contests;

/// <summary>Editor-authored numbers of what one does at a Map event; one class for each <see cref="ContestRules"/> of the simulation.</summary>
public abstract partial class ContestDefinition : Resource
{
    public abstract ContestRules ToRecord();
}
