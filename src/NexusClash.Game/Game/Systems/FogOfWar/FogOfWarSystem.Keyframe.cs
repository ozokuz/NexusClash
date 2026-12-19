using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;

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
        foreach (KeyValuePair<SideId, VisibilityState[]> pair in _sideGrids)
        {
            grids[pair.Key] = (VisibilityState[])pair.Value.Clone();
        }

        List<int> deposits = new();
        foreach (Deposit deposit in _playerDiscoveredDeposits)
        {
            deposits.Add(deposit.NetId);
        }

        Dictionary<TeamId, int[]> buildings = new();
        foreach (KeyValuePair<TeamId, HashSet<Building>> pair in _discoveredEnemyBuildings)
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
        foreach (KeyValuePair<TeamId, Dictionary<SideEntity, float>> pair in _revealedEnemies)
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

        return new Keyframe((VisibilityState[]?)_playerGrid?.Clone(), grids, deposits.ToArray(), buildings, reveals);
    }

    /// <summary>Puts the fog back to <paramref name="keyframe"/>; the match's entities must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController controller)
    {
        if (keyframe.PlayerGrid != null && _playerGrid != null && keyframe.PlayerGrid.Length == _playerGrid.Length)
        {
            keyframe.PlayerGrid.CopyTo(_playerGrid, 0);
        }

        _sideGrids.Clear();
        foreach (KeyValuePair<SideId, VisibilityState[]> pair in keyframe.SideGrids)
        {
            _sideGrids[pair.Key] = (VisibilityState[])pair.Value.Clone();
        }

        _playerDiscoveredDeposits.Clear();
        foreach (int netId in keyframe.DiscoveredDeposits)
        {
            if (controller.TryGetDepositByNetId(netId, out Deposit? deposit) && deposit != null)
            {
                _playerDiscoveredDeposits.Add(deposit);
            }
        }

        _discoveredEnemyBuildings.Clear();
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
            _discoveredEnemyBuildings[pair.Key] = set;
        }

        _revealedEnemies.Clear();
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
            _revealedEnemies[pair.Key] = revealed;
        }

        RefreshVisibility();
    }
}
