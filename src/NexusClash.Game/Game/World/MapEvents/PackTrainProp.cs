using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>Where the pack train lost its driver: some bowls. The beasts themselves are Units.</summary>
public sealed partial class PackTrainProp : MapEventProp
{
    public override void Show(MapEventView mapEvent, MatchController match)
    {
    }

    public override EventWork? WorkAt(Vector3 point) => new FeedWork();
}
