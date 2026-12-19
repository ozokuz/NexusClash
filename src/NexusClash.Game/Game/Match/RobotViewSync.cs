using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Makes the node for a Robot of the match, the same on the Host, a LAN Guest and in a Replay:
/// named, placed and listed by entity id, and shown or hidden by the local player's fog. The caller
/// ties it to where it runs: bound to the match on the Host, a remote view on a Guest.
/// </summary>
internal sealed class RobotViewSync
{
    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;

    /// <param name="match">The match the nodes draw.</param>
    /// <param name="nodes">The nodes this sync fills.</param>
    public RobotViewSync(MatchController match, MatchViewNodes nodes)
    {
        _match = match;
        _nodes = nodes;
    }

    /// <summary>
    /// A new node drawing Robot <paramref name="id"/>, a <paramref name="definition"/> of
    /// <paramref name="side"/> standing at <paramref name="at"/>, listed with its Side once
    /// <paramref name="adopt"/> has tied it to where it runs.
    /// </summary>
    public Robot Make(EntityId id, SideId side, DefinitionId definition, Vector3 at, float yaw, Action<Robot> adopt)
    {
        RobotType type = DefinitionIds.RobotTypeOf(definition);
        Robot robot = ArenaBuilder.CreateRobotNode(side, type, at, yaw, _match.Config, _nodes.RobotParent);
        robot.Name = $"{side}_{type}_{id.Value}";
        robot.SetId(id);
        adopt(robot);
        _nodes.Add(robot);
        if (_match.FogOfWar is { IsInitialized: true } fog)
        {
            SideId local = _match.LocalSide;
            robot.SetVisibleToPlayer(side == local || fog.IsFullMapRevealEnabled || fog.IsEntityVisibleTo(local, robot));
        }

        return robot;
    }
}
