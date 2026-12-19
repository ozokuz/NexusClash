using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;

namespace NexusClash.Systems.FogOfWar;

public sealed partial class FogOfWarSystem
{
    /// <summary>
    /// Fog of war in a keyframe (ADR 0009): Exploration grids, discovered Deposits and buildings, and
    /// the timed reveals, whose countdowns decide what a Side may target. Entities go by NetId.
    /// </summary>
    internal sealed record Keyframe(
        VisibilityState[]? PlayerGrid,
        Dictionary<SideId, VisibilityState[]> SideGrids,
        int[] DiscoveredDeposits,
        Dictionary<TeamId, int[]> DiscoveredBuildings,
        Dictionary<TeamId, (int NetId, float Seconds)[]> Reveals);

    internal Keyframe CaptureKeyframe()
    {
        Dictionary<SideId, VisibilityState[]> grids = new();
        foreach (KeyValuePair<SideId, VisibilityState[]> pair in sideGrids)
        {
            grids[pair.Key] = (VisibilityState[])pair.Value.Clone();
        }

        List<int> deposits = new();
        foreach (Deposit deposit in playerDiscoveredDeposits)
        {
            deposits.Add(deposit.NetId);
        }

        Dictionary<TeamId, int[]> buildings = new();
        foreach (KeyValuePair<TeamId, HashSet<Building>> pair in discoveredEnemyBuildings)
        {
            List<int> ids = new();
            foreach (Building building in pair.Value)
            {
                if (GodotObject.IsInstanceValid(building) && building.IsAlive)
                {
                    ids.Add(building.NetId);
                }
            }
            buildings[pair.Key] = ids.ToArray();
        }

        Dictionary<TeamId, (int, float)[]> reveals = new();
        foreach (KeyValuePair<TeamId, Dictionary<SideEntity, float>> pair in revealedEnemies)
        {
            List<(int, float)> entries = new();
            foreach (KeyValuePair<SideEntity, float> reveal in pair.Value)
            {
                if (GodotObject.IsInstanceValid(reveal.Key) && reveal.Key.IsAlive)
                {
                    entries.Add((reveal.Key.NetId, reveal.Value));
                }
            }
            reveals[pair.Key] = entries.ToArray();
        }

        return new Keyframe((VisibilityState[]?)playerGrid?.Clone(), grids, deposits.ToArray(), buildings, reveals);
    }

    /// <summary>Puts the fog back to <paramref name="keyframe"/>; the match's entities must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController controller)
    {
        if (keyframe.PlayerGrid != null && playerGrid != null && keyframe.PlayerGrid.Length == playerGrid.Length)
        {
            keyframe.PlayerGrid.CopyTo(playerGrid, 0);
        }

        sideGrids.Clear();
        foreach (KeyValuePair<SideId, VisibilityState[]> pair in keyframe.SideGrids)
        {
            sideGrids[pair.Key] = (VisibilityState[])pair.Value.Clone();
        }

        playerDiscoveredDeposits.Clear();
        foreach (int netId in keyframe.DiscoveredDeposits)
        {
            if (controller.TryGetDepositByNetId(netId, out Deposit? deposit) && deposit != null)
            {
                playerDiscoveredDeposits.Add(deposit);
            }
        }

        discoveredEnemyBuildings.Clear();
        foreach (KeyValuePair<TeamId, int[]> pair in keyframe.DiscoveredBuildings)
        {
            HashSet<Building> set = new();
            foreach (int netId in pair.Value)
            {
                if (controller.TryGetBuildingByNetId(netId, out Building? building) && building != null)
                {
                    set.Add(building);
                }
            }
            discoveredEnemyBuildings[pair.Key] = set;
        }

        revealedEnemies.Clear();
        foreach (KeyValuePair<TeamId, (int NetId, float Seconds)[]> pair in keyframe.Reveals)
        {
            Dictionary<SideEntity, float> revealed = new();
            foreach ((int netId, float seconds) in pair.Value)
            {
                if (controller.TryGetEntityByNetId(netId, out SideEntity? entity) && entity != null)
                {
                    revealed[entity] = seconds;
                }
            }
            revealedEnemies[pair.Key] = revealed;
        }

        RefreshVisibility();
    }
}
