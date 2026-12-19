using System.Collections.Generic;
using Godot;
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
    /// Builds the route <paramref name="robot"/> shows now. A LAN Guest's own Robot has no
    /// navigation path of its own: its line to the replicated destination is worked out here on
    /// the Guest's navigation map, or drawn straight when there is none.
    /// </summary>
    public static PathMarkerRoute For(Robot robot)
    {
        List<Vector3> currentPath = new();
        List<Vector3> queuedChain = new();
        List<PathMarker> markers = new();
        Vector3 chainStart = robot.GlobalPosition;
        RobotOrderRoute orders = robot.DescribeOrderRoute();

        if (orders.Destination is Vector3 destination)
        {
            currentPath.Add(robot.GlobalPosition);
            AddRemainingPath(robot, destination, currentPath);
            chainStart = currentPath[^1];
        }

        if (orders.Current is OrderPoint current)
        {
            markers.Add(new PathMarker(current.Point, PathMarkerKinds.ForOrder(current.Kind)));
            chainStart = current.Point;
        }

        if (orders.Queued.Count > 0)
        {
            queuedChain.Add(chainStart);
            foreach (OrderPoint order in orders.Queued)
            {
                queuedChain.Add(order.Point);
                markers.Add(new PathMarker(order.Point, PathMarkerKinds.ForOrder(order.Kind)));
            }
        }

        return new PathMarkerRoute(robot, currentPath, queuedChain, markers);
    }

    private static void AddRemainingPath(Robot robot, Vector3 destination, List<Vector3> into)
    {
        MoveToTarget? mover = robot.Mover;
        IReadOnlyList<Vector3> remaining = robot.IsNetworkProxy || mover == null
            ? PathOnGuest(robot, destination)
            : mover.RemainingPath;
        if (remaining.Count == 0)
        {
            into.Add(destination);
            return;
        }

        foreach (Vector3 waypoint in remaining)
        {
            into.Add(OnGround(mover, waypoint));
        }
    }

    /// <summary>The navigation path from a proxy Robot to <paramref name="destination"/> on the Guest's own map; empty when none.</summary>
    private static IReadOnlyList<Vector3> PathOnGuest(Robot robot, Vector3 destination)
    {
        Rid map = robot.Mover != null ? robot.Mover.ResolveNavigationMap() : default;
        if (!map.IsValid || NavigationServer3D.MapGetIterationId(map) == 0)
        {
            return [];
        }

        Vector3[] path = NavigationServer3D.MapGetPath(map, robot.GlobalPosition, destination, optimize: true);
        return path.Length > 1 ? path[1..] : [];
    }

    /// <summary>Puts a navigation point on the ground the Robot walks, not the navmesh's approximate height.</summary>
    private static Vector3 OnGround(MoveToTarget? mover, Vector3 point) =>
        mover?.GroundHeight != null ? new Vector3(point.X, mover.GroundHeight(point), point.Z) : point;
}
