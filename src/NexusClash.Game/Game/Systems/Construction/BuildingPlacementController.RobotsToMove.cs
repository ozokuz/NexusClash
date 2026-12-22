using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's "will move" highlight (#54): the Team's Idle Robots the checked
/// placement would send off its footprint show a ring until the preview moves on or ends.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private readonly List<Robot> _markedToMove = new();

    /// <summary>The Robots the preview shows as stepping off the footprint now.</summary>
    public IReadOnlyList<Robot> RobotsMarkedToMove => _markedToMove;

    /// <summary>Gives the Robots <paramref name="ids"/> names the "will move" ring and takes it off the rest.</summary>
    private void MarkRobotsToMove(MatchController? match, IReadOnlyList<EntityId> ids)
    {
        ClearRobotsToMove();
        if (match == null)
        {
            return;
        }

        foreach (EntityId id in ids)
        {
            if (match.TryGetRobot(id, out Robot? robot))
            {
                robot.SetMarkedToMove(true);
                _markedToMove.Add(robot);
            }
        }
    }

    private void ClearRobotsToMove()
    {
        foreach (Robot robot in _markedToMove)
        {
            if (GodotObject.IsInstanceValid(robot))
            {
                robot.SetMarkedToMove(false);
            }
        }

        _markedToMove.Clear();
    }
}
