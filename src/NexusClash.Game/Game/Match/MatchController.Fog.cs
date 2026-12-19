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
/// when the match is made).
/// </summary>
public sealed partial class MatchController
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
}
