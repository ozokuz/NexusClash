using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Power;
using NexusClash.World.Depots;

namespace NexusClash.World.Power;

/// <summary>
/// What a Pylon reaches, on the ground, authored in power_reach.tscn: a ring as far as it feeds buildings with a line to each of those, and one
/// as far as its wires go with a line to each Pylon it hangs on.
/// </summary>
public sealed partial class PowerReachView : Node3D
{
    private const string ScenePath = "res://Game/World/Power/power_reach.tscn";

    [Export] private DepotCircle _feeds = null!;
    [Export] private DepotCircle _joins = null!;

    /// <summary>The ring and lines of what it feeds.</summary>
    public DepotCircle Feeds => _feeds;

    /// <summary>The ring and lines of what it hangs on.</summary>
    public DepotCircle Joins => _joins;

    public static PowerReachView Create(Node parent)
    {
        PowerReachView view = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<PowerReachView>();
        parent.AddChild(view);
        return view;
    }

    /// <summary>Draws <paramref name="reach"/> round a Pylon of <paramref name="footprint"/> at <paramref name="middle"/>.</summary>
    public void Show(Vector3 middle, Vector2 footprint, BuildingPowerRecord power, PylonReach reach, MapTerrain? terrain)
    {
        // Distances go from edge to edge.
        float edge = (footprint.X + footprint.Y) * 0.25f;
        _feeds.Show(middle, power.FeedReach + edge, [.. reach.Fed.Select(building => building.Position.ToGodot())], terrain);
        _joins.Show(middle, power.WireReach + edge, [.. reach.Joined.Select(pylon => pylon.Position.ToGodot())], terrain);
        Visible = true;
    }

    /// <summary>Draws only a line from <paramref name="pylon"/> to the building at <paramref name="at"/> that it would feed.</summary>
    public void ShowFeeder(Vector3 pylon, Vector3 at, MapTerrain? terrain)
    {
        _feeds.Show(pylon, 0f, [at], terrain);
        _joins.Visible = false;
        Visible = true;
    }

    /// <summary>Hides both: they lie on the ground of their own, so hiding only this node leaves them.</summary>
    public void Clear()
    {
        (_feeds.Visible, _joins.Visible, Visible) = (false, false, false);
    }
}
