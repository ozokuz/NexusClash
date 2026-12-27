using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>What stands on the ground of a Map event from its Call to its Close (<see cref="NexusClash.MapEvents.MapEventDefinition.Prop"/>).</summary>
public abstract partial class MapEventProp : Node3D
{
    /// <summary>Shows how the contest of <paramref name="mapEvent"/> stands.</summary>
    public abstract void Show(MapEventView mapEvent, MatchController match);

    /// <summary>Which of the event's places it stands on, from 0.</summary>
    public int Number { get; set; }

    /// <summary>What is said about it below the event's name; empty for nothing.</summary>
    public virtual string Note => string.Empty;

    /// <summary>What a click at <paramref name="point"/> has Workers do; null when there is nothing to do.</summary>
    public virtual EventWork? WorkAt(Vector3 point) => null;

    /// <summary>Goes away, as the event is over, and frees itself.</summary>
    public virtual void Leave() => QueueFree();
}
