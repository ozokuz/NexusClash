using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>What stands on the ground of a Map event from its Call to its Close (<see cref="NexusClash.MapEvents.MapEventDefinition.Prop"/>).</summary>
public abstract partial class MapEventProp : Node3D
{
    /// <summary>Shows how the contest of <paramref name="mapEvent"/> stands.</summary>
    public abstract void Show(MapEventView mapEvent, MatchController match);

    /// <summary>The Good that is wanted at <paramref name="point"/>; null for none there in particular.</summary>
    public virtual DefinitionId? GoodAt(Vector3 point) => null;

    /// <summary>Goes away, as the event is over, and frees itself.</summary>
    public virtual void Leave() => QueueFree();
}
