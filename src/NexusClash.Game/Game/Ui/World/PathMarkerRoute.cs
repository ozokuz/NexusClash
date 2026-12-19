using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.Entities.Robots;

namespace NexusClash.Ui.World;

/// <summary>
/// What the Path markers show for one selected Robot: the line of its remaining navigation path
/// (its current Order), the straight segments chaining its queued Orders' points, and a marker at
/// each Order's point.
/// </summary>
public sealed class PathMarkerRoute
{
    private PathMarkerRoute(Robot robot, IReadOnlyList<Vector3> currentPath, IReadOnlyList<Vector3> queuedChain, IReadOnlyList<PathMarker> markers)
    {
        Robot = robot;
        CurrentPath = currentPath;
        QueuedChain = queuedChain;
        Markers = markers;
    }

    public Robot Robot { get; }

    /// <summary>From the Robot to its current Order's destination along its navigation path; empty when it is not moving.</summary>
    public IReadOnlyList<Vector3> CurrentPath { get; }

    /// <summary>From where the current Order ends through each queued Order's point; empty with nothing queued.</summary>
    public IReadOnlyList<Vector3> QueuedChain { get; }

    /// <summary>The current Order's marker (if any), then one per queued Order.</summary>
    public IReadOnlyList<PathMarker> Markers { get; }

    public bool IsEmpty => CurrentPath.Count == 0 && QueuedChain.Count == 0 && Markers.Count == 0;

    /// <summary>
    /// Builds the route <paramref name="robot"/> shows now, from its own Side's route in the local
    /// viewer's match view (a LAN Guest's comes from the Host); empty when the view has none.
    /// </summary>
    public static PathMarkerRoute For(Robot robot)
    {
        ArgumentNullException.ThrowIfNull(robot);
        return robot.ShownDetail?.Route is RouteView route
            ? FromView(robot, route)
            : new PathMarkerRoute(robot, [], [], []);
    }

    /// <summary>
    /// Builds the route of <paramref name="robot"/> from its own Side's <paramref name="route"/> in
    /// the match view, starting the line where the Robot is drawn.
    /// </summary>
    public static PathMarkerRoute FromView(Robot robot, RouteView route)
    {
        ArgumentNullException.ThrowIfNull(robot);
        ArgumentNullException.ThrowIfNull(route);
        MoveToTarget? mover = robot.Mover;
        List<Vector3> currentPath = new();
        List<Vector3> queuedChain = new();
        List<PathMarker> markers = new();
        Vector3 chainStart = robot.GlobalPosition;

        if (route.Destination is System.Numerics.Vector3 destination)
        {
            currentPath.Add(robot.GlobalPosition);
            if (route.Path.Count == 0)
            {
                currentPath.Add(OnGround(mover, destination.ToGodot()));
            }

            foreach (System.Numerics.Vector3 waypoint in route.Path)
            {
                currentPath.Add(OnGround(mover, waypoint.ToGodot()));
            }

            chainStart = currentPath[^1];
        }

        if (route.Current is RoutePoint current)
        {
            Vector3 point = OnGround(mover, current.Point.ToGodot());
            markers.Add(new PathMarker(point, PathMarkerKinds.ForOrder(current.Kind)));
            chainStart = point;
        }

        if (route.Queued.Count > 0)
        {
            queuedChain.Add(chainStart);
            foreach (RoutePoint order in route.Queued)
            {
                Vector3 point = OnGround(mover, order.Point.ToGodot());
                queuedChain.Add(point);
                markers.Add(new PathMarker(point, PathMarkerKinds.ForOrder(order.Kind)));
            }
        }

        return new PathMarkerRoute(robot, currentPath, queuedChain, markers);
    }

    /// <summary>Puts a navigation point on the ground the Robot walks, not the navmesh's approximate height.</summary>
    private static Vector3 OnGround(MoveToTarget? mover, Vector3 point) =>
        mover?.GroundHeight != null ? new Vector3(point.X, mover.GroundHeight(point), point.Z) : point;
}
