using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Systems.FogOfWar;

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

    internal void MarkDepositDiscoveredForLocalPlayer(Deposit? deposit)
    {
        if (deposit != null && GodotObject.IsInstanceValid(deposit) && !deposit.IsDepleted)
        {
            _playerDiscoveredDeposits.Add(deposit);
        }
    }

    public VisibilityState GetDepositPlayerVisibility(Deposit? deposit)
    {
        if (!_initialized || deposit == null || !GodotObject.IsInstanceValid(deposit))
        {
            return VisibilityState.Unexplored;
        }

        if (IsDepositVisibleTo(LocalViewerSide, deposit))
        {
            return VisibilityState.Visible;
        }

        return _playerDiscoveredDeposits.Contains(deposit)
            ? VisibilityState.Explored
            : VisibilityState.Unexplored;
    }

    public bool IsPositionVisibleTo(SideId viewingSide, Vector3 worldPosition)
    {
        if (_match == null)
        {
            return true;
        }

        foreach (SideId ally in AlliesOf(viewingSide))
        {
            if (IsPositionVisibleToSide(ally, worldPosition))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when one of <paramref name="viewingSide"/>'s own Robots or Buildings sees <paramref name="worldPosition"/>.</summary>
    private bool IsPositionVisibleToSide(SideId viewingSide, Vector3 worldPosition)
    {
        return AnySightSourceSees(viewingSide, worldPosition, static (fog, target, eyes, sightRange) =>
            IsWithinHorizontalRange(eyes, target, sightRange) && fog.HasTerrainLineOfSight(eyes, target));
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

        if (_match == null)
        {
            return true;
        }

        if (IsEntityTemporarilyRevealedTo(viewingSide, target))
        {
            return true;
        }

        // On a seated LAN Guest, the Host filters enemy proxies for its Team via LanStateSnapshot
        // (including timed High-ground reveals), so any live visible enemy proxy is visible.
        if (IsHostFilteredFor(viewingSide)
            && ((target is Robot proxyRobot && proxyRobot.IsNetworkProxy)
                || (target is Building proxyBuilding && proxyBuilding.IsNetworkProxy)))
        {
            return true;
        }

        foreach (SideId ally in AlliesOf(viewingSide))
        {
            if (IsEntityInSightOfSide(ally, target))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when one of <paramref name="viewingSide"/>'s own Robots or Buildings sees <paramref name="target"/>.</summary>
    private bool IsEntityInSightOfSide(SideId viewingSide, SideEntity target)
    {
        return AnySightSourceSees(viewingSide, target, static (fog, seen, eyes, sightRange) =>
            seen.GetHorizontalDistanceToEdge(eyes) <= sightRange + 0.05f && fog.HasTerrainLineOfSight(eyes, GetWorldPosition(seen)));
    }

    public bool IsDepositVisibleTo(SideId viewingSide, Deposit? deposit)
    {
        if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
        {
            return false;
        }

        if (_match == null)
        {
            return true;
        }

        foreach (SideId ally in AlliesOf(viewingSide))
        {
            if (IsDepositInSightOfSide(ally, deposit))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDepositInSightOfSide(SideId viewingSide, Deposit deposit)
    {
        return AnySightSourceSees(viewingSide, deposit, static (fog, seen, eyes, sightRange) =>
            IsWithinHorizontalRange(eyes, seen.GetClosestEdgePoint(eyes), sightRange) && fog.HasTerrainLineOfSight(eyes, GetWorldPosition(seen)));
    }

    /// <summary>
    /// True when <paramref name="sees"/> holds for one of <paramref name="viewingSide"/>'s live
    /// Robots or Buildings, given where it stands and its sight range: Robots first, then Buildings.
    /// </summary>
    private bool AnySightSourceSees<TTarget>(SideId viewingSide, TTarget target, Func<FogOfWarSystem, TTarget, Vector3, float, bool> sees)
    {
        IReadOnlyList<Robot> robots = _match!.GetRobots(viewingSide);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && sees(this, target, GetWorldPosition(r), r.SightRange))
            {
                return true;
            }
        }

        IReadOnlyList<Building> buildings = _match.GetBuildings(viewingSide);
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && sees(this, target, GetWorldPosition(b), b.SightRange))
            {
                return true;
            }
        }

        return false;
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

        if (IsEntityVisibleTo(attackerSide, target))
        {
            return true;
        }

        // Spec: The Bot knows the enemy starting HQ locations and can advance/attack toward them.
        // In LAN matches, neither side uses the Bot and Guest must not target Host HQ outside sight.
        if (!_isLanMatch && _match != null && !IsLocalTeam(attackerSide)
            && target is Building { Type: Data.BuildingType.HQ } hq && target == _match.GetHq(hq.Side))
        {
            return true;
        }

        return false;
    }

    public bool QuerySideSightAndRecordDiscovery(SideId viewingSide, SideEntity? target)
    {
        bool visible = IsEntityVisibleTo(viewingSide, target);
        if (visible && target is Building building && !MatchController.AreAllied(_match, building.Side, viewingSide))
        {
            HashSet<Building> discovered = GetDiscoveredBuildingsSet(viewingSide);
            discovered.Add(building);
        }

        return visible;
    }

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

        HashSet<Building> discovered = GetDiscoveredBuildingsSet(viewingSide);
        if (discovered.Contains(building))
        {
            return true;
        }

        if (IsEntityVisibleTo(viewingSide, building))
        {
            discovered.Add(building);
            return true;
        }

        return false;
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

        HashSet<Building> discovered = GetDiscoveredBuildingsSet(viewingSide);
        foreach (SideId enemySide in _match.EnemiesOf(viewingSide))
        {
            IReadOnlyList<Building> enemyBuildings = _match.GetBuildings(enemySide);
            for (int i = 0; i < enemyBuildings.Count; i++)
            {
                Building b = enemyBuildings[i];
                if (IsEntityVisibleTo(viewingSide, b))
                {
                    discovered.Add(b);
                    results.Add(b);
                }
            }
        }
    }

    public void GetDiscoveredEnemyBuildings(SideId viewingSide, List<Building> results)
    {
        results.Clear();
        HashSet<Building> discovered = GetDiscoveredBuildingsSet(viewingSide);
        PruneDeadDiscoveredBuildings(discovered);

        foreach (Building b in discovered)
        {
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive)
            {
                results.Add(b);
            }
        }

        // A HashSet iterates in hash order, which differs between runs; NetId order doesn't (ADR 0009).
        results.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
    }

    public bool TryWorldToCell(Vector3 worldPos, out int cx, out int cz)
    {
        return WorldToCell(worldPos, out cx, out cz);
    }

    /// <summary>Temporarily reveals <paramref name="entity"/> to <paramref name="viewingSide"/> for <paramref name="durationSeconds"/>.</summary>
    public void RevealEntityToSide(SideId viewingSide, SideEntity? entity, float durationSeconds)
    {
        if (entity == null || !GodotObject.IsInstanceValid(entity) || !entity.IsAlive
            || MatchController.AreAllied(_match, entity.Side, viewingSide) || durationSeconds <= 0f)
        {
            return;
        }

        Dictionary<SideEntity, float> revealed = GetRevealedEnemiesMap(viewingSide);
        revealed[entity] = revealed.TryGetValue(entity, out float existing)
            ? Mathf.Max(existing, durationSeconds)
            : durationSeconds;

        if (_initialized && (_match == null || !_match.IsInTick))
        {
            RefreshVisibility();
        }
    }

    /// <summary>True when <paramref name="entity"/> currently has an active timed reveal for <paramref name="viewingSide"/>.</summary>
    public bool IsEntityTemporarilyRevealedTo(SideId viewingSide, SideEntity? entity)
    {
        if (entity == null || !GodotObject.IsInstanceValid(entity) || !entity.IsAlive)
        {
            return false;
        }

        Dictionary<SideEntity, float> revealed = GetRevealedEnemiesMap(viewingSide);
        return revealed.TryGetValue(entity, out float remaining) && remaining > 0f;
    }

    private void AdvanceReveals(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
        {
            return;
        }

        foreach (Dictionary<SideEntity, float> revealed in _revealedEnemies.Values)
        {
            AdvanceRevealMap(revealed, deltaSeconds);
        }
    }

    private void AdvanceRevealMap(Dictionary<SideEntity, float> map, float deltaSeconds)
    {
        if (map.Count == 0)
        {
            return;
        }

        _revealPruneBuffer.Clear();
        foreach (SideEntity entity in map.Keys)
        {
            _revealPruneBuffer.Add(entity);
        }

        for (int i = 0; i < _revealPruneBuffer.Count; i++)
        {
            SideEntity entity = _revealPruneBuffer[i];
            if (entity == null || !GodotObject.IsInstanceValid(entity) || !entity.IsAlive)
            {
                map.Remove(entity!);
                continue;
            }

            float remaining = map[entity] - deltaSeconds;
            if (remaining <= 0f)
            {
                map.Remove(entity);
            }
            else
            {
                map[entity] = remaining;
            }
        }
    }

    /// <summary>The timed reveals <paramref name="viewingSide"/>'s Team shares.</summary>
    private Dictionary<SideEntity, float> GetRevealedEnemiesMap(SideId viewingSide)
    {
        TeamId team = TeamOf(viewingSide);
        if (!_revealedEnemies.TryGetValue(team, out Dictionary<SideEntity, float>? revealed))
        {
            revealed = new Dictionary<SideEntity, float>();
            _revealedEnemies[team] = revealed;
        }

        return revealed;
    }

    /// <summary>The enemy buildings <paramref name="viewingSide"/>'s Team has discovered.</summary>
    private HashSet<Building> GetDiscoveredBuildingsSet(SideId viewingSide)
    {
        TeamId team = TeamOf(viewingSide);
        if (!_discoveredEnemyBuildings.TryGetValue(team, out HashSet<Building>? discovered))
        {
            discovered = new HashSet<Building>();
            _discoveredEnemyBuildings[team] = discovered;
        }

        return discovered;
    }

    private TeamId TeamOf(SideId side) => _match != null ? _match.TeamOf(side) : new TeamId((int)side);

    private void UpdateSideBuildingDiscovery(SideId viewingSide)
    {
        if (_match == null)
        {
            return;
        }

        HashSet<Building> discovered = GetDiscoveredBuildingsSet(viewingSide);
        foreach (SideId enemySide in _match.EnemiesOf(viewingSide))
        {
            IReadOnlyList<Building> enemyBuildings = _match.GetBuildings(enemySide);
            for (int i = 0; i < enemyBuildings.Count; i++)
            {
                Building b = enemyBuildings[i];
                if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || discovered.Contains(b))
                {
                    continue;
                }

                if (IsEntityVisibleTo(viewingSide, b))
                {
                    discovered.Add(b);
                }
            }
        }
    }

    private void PruneDeadDiscoveredBuildings(HashSet<Building> set)
    {
        _pruneBuffer.Clear();
        foreach (Building b in set)
        {
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
            {
                _pruneBuffer.Add(b!);
            }
        }

        for (int i = 0; i < _pruneBuffer.Count; i++)
        {
            set.Remove(_pruneBuffer[i]);
        }
    }

    private bool WorldToCell(Vector3 worldPos, out int cx, out int cz)
    {
        cx = Mathf.FloorToInt((worldPos.X - _arenaOrigin.X) / _cellSize);
        cz = Mathf.FloorToInt((worldPos.Z - _arenaOrigin.Y) / _cellSize);
        return cx >= 0 && cx < _gridWidth && cz >= 0 && cz < _gridHeight;
    }

    private bool HasTerrainLineOfSight(Vector3 eyesPos, Vector3 targetPos)
    {
        MapTerrain? terrain = _match?.Map?.Terrain;
        return terrain == null || !terrain.CrossesCliffUpward(eyesPos.ToNumerics(), targetPos.ToNumerics());
    }

    private static Vector3 GetWorldPosition(Node3D node)
    {
        return node.IsInsideTree() ? node.GlobalPosition : node.Position;
    }

    private static bool IsWithinHorizontalRange(Vector3 a, Vector3 b, float range)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        float r = range + 0.05f;
        return dx * dx + dz * dz <= r * r;
    }
}
