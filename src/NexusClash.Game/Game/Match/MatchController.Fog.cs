using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.Simulation.Replays;

namespace NexusClash.Match;

/// <summary>
/// What the match's Fog of war needs from the game: which Sides know the enemy starting HQs (fixed
/// when the match is made) and, on a LAN Guest, where its views of the Host's Team entities see from.
/// </summary>
public sealed partial class MatchController : IInterimSightSources
{
    /// <summary>
    /// The Bots' Sides outside LAN: every Side not on the local player's Team, or every Side while
    /// spectating from the start. Over LAN no Side does, so a Guest never knows the Host's HQ.
    /// Playing a Replay, the recorded match's Sides, whoever watches it.
    /// </summary>
    private IReadOnlyList<SideId> SidesKnowingEnemyHqs()
    {
        if (_recordedOrders != null)
        {
            return _recordedSidesKnowingEnemyHqs;
        }

        LanSession? lan = ActiveLanSession;
        if (lan != null && lan.IsLanMatch)
        {
            return [];
        }

        List<SideId> sides = new();
        foreach (SideId side in Sides)
        {
            if (!HoldsSeat || !AreAllies(side, LocalSide))
            {
                sides.Add(side);
            }
        }

        return sides;
    }

    void IInterimSightSources.AddSightSources(SideId side, List<SightSource> sources)
    {
        foreach (Robot robot in GetRobots(side))
        {
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive && !robot.IsBound)
            {
                sources.Add(new SightSource(PositionOf(robot).ToNumerics(), robot.SightRange));
            }
        }

        foreach (Building building in GetBuildings(side))
        {
            if (building != null && GodotObject.IsInstanceValid(building) && building.IsAlive && !building.IsBound)
            {
                sources.Add(new SightSource(PositionOf(building).ToNumerics(), building.SightRange));
            }
        }
    }

    private static Vector3 PositionOf(Node3D node) => node.IsInsideTree() ? node.GlobalPosition : node.Position;
}
