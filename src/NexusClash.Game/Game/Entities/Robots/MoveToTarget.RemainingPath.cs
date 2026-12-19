using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.Entities.Robots;

public sealed partial class MoveToTarget
{
    /// <summary>
    /// The waypoints still ahead on the path being walked, next first, ending at the destination;
    /// empty when the Robot is not moving along a path. Follows Ramps, as the path does.
    /// </summary>
    public IReadOnlyList<Vector3> RemainingPath =>
        HasActivePath && _waypointIndex < _path.Length ? new ArraySegment<Vector3>(_path, _waypointIndex, _path.Length - _waypointIndex) : [];
}
