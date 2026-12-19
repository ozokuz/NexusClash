using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;
using SimulationFog = NexusClash.Simulation.Fog.FogOfWar;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// Sight questions about nodes. The local viewer's Team is answered from the last view (what it
/// sees, its Team fog), the same on a Host, a LAN Guest and a Replay; another Team's sight only
/// the match knows, so only a match that runs here answers for it.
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

    /// <summary>The local viewer's last view, when <paramref name="side"/> is on the Team it sees for.</summary>
    private bool TryGetTeamView(SideId side, [NotNullWhen(true)] out MatchView? view)
    {
        view = View;
        return view?.Viewer.Side is SideId viewer && MatchController.AreAllied(_match, viewer, side);
    }

    public VisibilityState GetDepositPlayerVisibility(Deposit? deposit)
    {
        if (!_initialized || deposit == null || !GodotObject.IsInstanceValid(deposit))
        {
            return VisibilityState.Unexplored;
        }

        MatchView? view = View;
        if (view == null || !view.TryGetDeposit(deposit.Id, out DepositView shown))
        {
            return VisibilityState.Unexplored;
        }

        return shown.IsVisible ? VisibilityState.Visible : VisibilityState.Explored;
    }

    public bool IsPositionVisibleTo(SideId viewingSide, Vector3 worldPosition)
    {
        if (TryGetTeamView(viewingSide, out MatchView? view))
        {
            if (view.Fog is not TeamFog teamFog)
            {
                return true;
            }

            return WorldToCell(worldPosition, out int cx, out int cz)
                && teamFog.Cells[cz * _gridWidth + cx] == VisibilityState.Visible;
        }

        SimulationFog? fog = MatchFog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return IsVisibleInGuestTeamFog(viewingSide, worldPosition);
        }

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

        if (TryGetTeamView(viewingSide, out MatchView? view))
        {
            return view.Sees(target.Id);
        }

        SimulationFog? fog = MatchFog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return IsVisibleInGuestTeamFog(viewingSide, target.GlobalPosition);
        }

        return TryGetEntityId(target, out EntityId id) && fog.IsVisibleTo(viewingSide, id);
    }

    public bool IsDepositVisibleTo(SideId viewingSide, Deposit? deposit)
    {
        if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
        {
            return false;
        }

        if (TryGetTeamView(viewingSide, out MatchView? view))
        {
            return view.TryGetDeposit(deposit.Id, out DepositView shown) && shown.IsVisible;
        }

        SimulationFog? fog = MatchFog;
        if (fog == null || !IsPlaying(viewingSide))
        {
            return IsVisibleInGuestTeamFog(viewingSide, deposit.GlobalPosition);
        }

        return fog.IsDepositVisible(viewingSide, deposit.Id);
    }

    /// <summary>
    /// On a LAN Guest, which runs no match: whether <paramref name="worldPosition"/> is in sight in
    /// <paramref name="viewingSide"/>'s Team fog as the views from the Host show it (what a
    /// Spectator's Team view draws). True when no such fog is known.
    /// </summary>
    private bool IsVisibleInGuestTeamFog(SideId viewingSide, Vector3 worldPosition)
    {
        if (_match?.GuestTeamFogOf(viewingSide) is not TeamFog teamFog)
        {
            return true;
        }

        return WorldToCell(worldPosition, out int cx, out int cz)
            && teamFog.Cells[cz * _gridWidth + cx] == VisibilityState.Visible;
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

        SimulationFog? fog = MatchFog;
        if (fog != null && IsPlaying(attackerSide) && TryGetEntityId(target, out EntityId id))
        {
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

        if (TryGetTeamView(viewingSide, out MatchView? view))
        {
            return view.TryGetBuilding(building.Id, out _);
        }

        SimulationFog? fog = MatchFog;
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
        if (_match == null)
        {
            return;
        }

        IEnumerable<EntityId> found;
        if (TryGetTeamView(viewingSide, out MatchView? view))
        {
            List<EntityId> ids = new();
            foreach (BuildingView building in view.Buildings)
            {
                if (!MatchController.AreAllied(_match, building.Side, viewingSide))
                {
                    ids.Add(building.Id);
                }
            }

            found = ids;
        }
        else if (MatchFog is SimulationFog fog && IsPlaying(viewingSide))
        {
            found = fog.TeamOf(viewingSide).DiscoveredBuildings;
        }
        else
        {
            return;
        }

        foreach (EntityId id in found)
        {
            if (_match.TryGetBuilding(id, out Building? building) && building != null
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

    /// <summary>The entity id of <paramref name="entity"/> when it is the view of a Robot or building the match holds.</summary>
    private bool TryGetEntityId(SideEntity entity, out EntityId id)
    {
        id = entity.Id;
        Simulation.Matches.Match? simulation = _match?.Simulation;
        return simulation != null && entity switch
        {
            Robot robot => robot.IsBound && simulation.TryGetRobot(id, out _),
            Building building => building.IsBound && simulation.TryGetBuilding(id, out _),
            _ => false,
        };
    }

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
