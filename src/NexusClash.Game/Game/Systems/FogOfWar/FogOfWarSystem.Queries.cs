using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.World;
using SimulationFog = NexusClash.Simulation.Fog.FogOfWar;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// Sight questions about nodes, answered by the match's Fog of war through the nodes' entity ids.
/// Nodes the match does not hold (a LAN Guest's views of the Host's entities) are judged by where they stand.
/// </summary>
public sealed partial class FogOfWarSystem
{
    public VisibilityState GetPlayerVisibilityAt(Vector3 worldPosition)
    {
        if (!_initialized || _playerGrid == null)
        {
            return VisibilityState.Visible;
        }

        if (!WorldToCell(worldPosition, out int cx, out int cz))
        {
            return VisibilityState.Unexplored;
        }

        return _playerGrid[cz * _gridWidth + cx];
    }

    public bool IsExploredByPlayer(Vector3 worldPosition)
    {
        return GetPlayerVisibilityAt(worldPosition) != VisibilityState.Unexplored;
    }

    public bool IsVisibleToPlayer(Vector3 worldPosition)
    {
        return IsPositionVisibleTo(LocalViewerSide, worldPosition);
    }

    /// <summary>A LAN Guest was sent <paramref name="deposit"/> by the Host, so the Guest knows of it.</summary>
    internal void MarkDepositDiscoveredForLocalPlayer(Deposit? deposit)
    {
        if (deposit != null && GodotObject.IsInstanceValid(deposit) && !deposit.IsDepleted)
        {
            _remoteDiscoveredDeposits.Add(deposit);
        }
    }

    public VisibilityState GetDepositPlayerVisibility(Deposit? deposit)
    {
        if (!_initialized || deposit == null || !GodotObject.IsInstanceValid(deposit))
        {
            return VisibilityState.Unexplored;
        }

        SideId local = LocalViewerSide;
        if (IsDepositVisibleTo(local, deposit))
        {
            return VisibilityState.Visible;
        }

        SimulationFog? fog = Fog;
        bool discovered = deposit.IsBound && fog != null && IsPlaying(local)
            ? fog.TeamOf(local).HasDiscoveredDeposit(new EntityId(deposit.NetId))
            : _remoteDiscoveredDeposits.Contains(deposit) || IsExploredByPlayer(GetWorldPosition(deposit));
        return discovered ? VisibilityState.Explored : VisibilityState.Unexplored;
    }

    public bool IsPositionVisibleTo(SideId viewingSide, Vector3 worldPosition)
    {
        SimulationFog? fog = Fog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return true;
        }

        AdoptStagedPoses();
        return fog.IsVisible(viewingSide, worldPosition.ToNumerics());
    }

    public bool IsEntityVisibleTo(SideId viewingSide, SideEntity? target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive || !target.Visible)
        {
            return false;
        }

        if (MatchController.AreAllied(_match, target.Side, viewingSide))
        {
            return true;
        }

        SimulationFog? fog = Fog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return true;
        }

        AdoptStagedPoses();
        if (TryGetEntityId(target, out EntityId id))
        {
            return fog.IsVisibleTo(viewingSide, id);
        }

        // On a seated LAN Guest, the Host filters the enemy views for its Team in its match view
        // (including timed High-ground reveals), so any live visible enemy view is visible.
        if (IsHostFilteredFor(viewingSide) && IsRemoteView(target))
        {
            return true;
        }

        return fog.IsVisible(viewingSide, GetWorldPosition(target).ToNumerics());
    }

    public bool IsDepositVisibleTo(SideId viewingSide, Deposit? deposit)
    {
        if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
        {
            return false;
        }

        SimulationFog? fog = Fog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return true;
        }

        AdoptStagedPoses();
        return deposit.IsBound
            ? fog.IsDepositVisible(viewingSide, new EntityId(deposit.NetId))
            : fog.IsVisible(viewingSide, GetWorldPosition(deposit).ToNumerics());
    }

    public bool CanSideTargetEntity(SideId attackerSide, SideEntity? target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive || !target.Visible)
        {
            return false;
        }

        if (MatchController.AreAllied(_match, target.Side, attackerSide))
        {
            return false;
        }

        SimulationFog? fog = Fog;
        if (fog != null && IsPlaying(attackerSide) && TryGetEntityId(target, out EntityId id))
        {
            AdoptStagedPoses();
            return fog.CanTarget(attackerSide, id);
        }

        return IsEntityVisibleTo(attackerSide, target);
    }

    public bool QuerySideSightAndRecordDiscovery(SideId viewingSide, SideEntity? target) => IsEntityVisibleTo(viewingSide, target);

    public bool HasSideDiscoveredBuilding(SideId viewingSide, Building? building)
    {
        if (building == null || !GodotObject.IsInstanceValid(building) || !building.IsAlive)
        {
            return false;
        }

        if (MatchController.AreAllied(_match, building.Side, viewingSide))
        {
            return true;
        }

        SimulationFog? fog = Fog;
        if (fog != null && IsPlaying(viewingSide) && TryGetEntityId(building, out EntityId id))
        {
            return fog.HasDiscovered(viewingSide, id);
        }

        return IsEntityVisibleTo(viewingSide, building);
    }

    public void GetVisibleEnemyRobots(SideId viewingSide, List<Robot> results)
    {
        results.Clear();
        if (_match == null)
        {
            return;
        }

        foreach (SideId enemySide in _match.EnemiesOf(viewingSide))
        {
            IReadOnlyList<Robot> enemyRobots = _match.GetRobots(enemySide);
            for (int i = 0; i < enemyRobots.Count; i++)
            {
                Robot r = enemyRobots[i];
                if (IsEntityVisibleTo(viewingSide, r))
                {
                    results.Add(r);
                }
            }
        }
    }

    public void GetVisibleEnemyBuildings(SideId viewingSide, List<Building> results)
    {
        results.Clear();
        if (_match == null)
        {
            return;
        }

        foreach (SideId enemySide in _match.EnemiesOf(viewingSide))
        {
            IReadOnlyList<Building> enemyBuildings = _match.GetBuildings(enemySide);
            for (int i = 0; i < enemyBuildings.Count; i++)
            {
                Building b = enemyBuildings[i];
                if (IsEntityVisibleTo(viewingSide, b))
                {
                    results.Add(b);
                }
            }
        }
    }

    /// <summary>The live enemy buildings <paramref name="viewingSide"/>'s Team has found, in entity-id order.</summary>
    public void GetDiscoveredEnemyBuildings(SideId viewingSide, List<Building> results)
    {
        results.Clear();
        SimulationFog? fog = Fog;
        if (fog == null || _match == null || !IsPlaying(viewingSide))
        {
            return;
        }

        foreach (EntityId id in fog.TeamOf(viewingSide).DiscoveredBuildings)
        {
            if (_match.TryGetBuildingByNetId(id.Value, out Building? building) && building != null
                && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                results.Add(building);
            }
        }
    }

    public bool TryWorldToCell(Vector3 worldPos, out int cx, out int cz)
    {
        return WorldToCell(worldPos, out cx, out cz);
    }

    /// <summary>Temporarily reveals <paramref name="entity"/> to <paramref name="viewingSide"/>'s Team for <paramref name="durationSeconds"/>.</summary>
    public void RevealEntityToSide(SideId viewingSide, SideEntity? entity, float durationSeconds)
    {
        SimulationFog? fog = Fog;
        if (fog == null || entity == null || !GodotObject.IsInstanceValid(entity) || !entity.IsAlive
            || !IsPlaying(viewingSide) || !TryGetEntityId(entity, out EntityId id))
        {
            return;
        }

        fog.Reveal(viewingSide, id, durationSeconds);
        if (_match == null || !_match.IsInTick)
        {
            Redraw();
        }
    }

    /// <summary>True when <paramref name="entity"/> currently has an active timed reveal for <paramref name="viewingSide"/>'s Team.</summary>
    public bool IsEntityTemporarilyRevealedTo(SideId viewingSide, SideEntity? entity)
    {
        SimulationFog? fog = Fog;
        return fog != null && entity != null && GodotObject.IsInstanceValid(entity) && entity.IsAlive && IsPlaying(viewingSide)
            && TryGetEntityId(entity, out EntityId id)
            && fog.TeamOf(viewingSide).Reveals.TryGetValue(id, out float remaining) && remaining > 0f;
    }

    /// <summary>The entity id of <paramref name="entity"/> when it is the view of a Robot or building the match holds.</summary>
    private bool TryGetEntityId(SideEntity entity, out EntityId id)
    {
        id = new EntityId(entity.NetId);
        Simulation.Matches.Match? simulation = _match?.Simulation;
        return simulation != null && entity switch
        {
            Robot robot => robot.IsBound && simulation.TryGetRobot(id, out _),
            Building building => building.IsBound && simulation.TryGetBuilding(id, out _),
            _ => false,
        };
    }

    /// <summary>Outside a tick, pushes poses set on Robot nodes (staging, tests) into the match before it is asked about them.</summary>
    private void AdoptStagedPoses()
    {
        if (_match != null && !_match.IsInTick)
        {
            _match.AdoptStagedRobotPosesOutsideTick();
        }
    }

    private static bool IsRemoteView(SideEntity entity) =>
        (entity is Robot robot && robot.IsRemoteView) || (entity is Building building && building.IsRemoteView);

    private bool WorldToCell(Vector3 worldPos, out int cx, out int cz)
    {
        cx = Mathf.FloorToInt((worldPos.X - _arenaOrigin.X) / _cellSize);
        cz = Mathf.FloorToInt((worldPos.Z - _arenaOrigin.Y) / _cellSize);
        return cx >= 0 && cx < _gridWidth && cz >= 0 && cz < _gridHeight;
    }

    private static Vector3 GetWorldPosition(Node3D node)
    {
        return node.IsInsideTree() ? node.GlobalPosition : node.Position;
    }
}
