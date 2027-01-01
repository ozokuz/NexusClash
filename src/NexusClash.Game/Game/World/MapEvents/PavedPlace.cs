using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>One of the old paved places of a Map, authored in event_place.tscn. A world may have a circle of its own in place of the paving.</summary>
public sealed partial class PavedPlace : EventPlace
{
    [Export] private Node3D _ground = null!;

    public override void Begin(EventGroundView ground, MatchController match)
    {
        base.Begin(ground, match);
        if (match.Config.PlayedEnvironment.Look?.EventGround is PackedScene own)
        {
            _ground.QueueFree();
            _ground = own.Instantiate<Node3D>();
            AddChild(_ground);
        }
    }
}
