using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// The Spectator's Fog of war: while the local player controls no Side, every Side keeps its own
/// explored grid (shared with its allies, as for players) and the rendered fog shows the chosen <see cref="FogView"/>, either the whole Map
/// or what a set of Sides sees together. Switching views only changes what is shown.
/// </summary>
public sealed partial class FogOfWarSystem
{
    private readonly Dictionary<SideId, VisibilityState[]> _sideGrids = new();
    private FogView? _spectatorView;

    /// <summary>What the Spectator's fog shows, or null when the local player controls a Side.</summary>
    public FogView? SpectatorView => _spectatorView;

    /// <summary>
    /// The views the Spectator can switch between: full reveal, then each Team in 2v2, then each Side. A Defeated player
    /// whose ally still plays has only their Team's view.
    /// </summary>
    public IReadOnlyList<FogView> SpectatorViewChoices
    {
        get
        {
            if (_match == null || _spectatorView == null)
            {
                return Array.Empty<FogView>();
            }

            if (_match.HoldsSeat && _match.HasStandingAlly(_match.LocalSide))
            {
                return [FogView.Of([.. _match.AlliesOf(_match.LocalSide)])];
            }

            return FogView.ChoicesFor(_match.Format);
        }
    }

    /// <summary>Raised when the Spectator switches to another view.</summary>
    public event Action<FogView>? SpectatorViewChanged;

    /// <summary>Shows <paramref name="view"/> to the Spectator. Does nothing unless spectating.</summary>
    public void ShowSpectatorView(FogView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_spectatorView == null || _spectatorView.Equals(view) || !ContainsView(SpectatorViewChoices, view))
        {
            return;
        }

        _spectatorView = view;
        RefreshVisibility();
        SpectatorViewChanged?.Invoke(view);
    }

    /// <summary>
    /// True when <paramref name="worldPosition"/> is in sight for the local viewer: the local Side's
    /// sight, or for a Spectator the whole Map or what the viewed Sides see.
    /// </summary>
    public bool IsPositionInLocalView(Vector3 worldPosition)
    {
        if (_spectatorView == null)
        {
            return IsPositionVisibleTo(LocalViewerSide, worldPosition);
        }

        if (_spectatorView.IsFullReveal)
        {
            return true;
        }

        for (int i = 0; i < _spectatorView.Sides.Count; i++)
        {
            if (IsPositionVisibleTo(_spectatorView.Sides[i], worldPosition))
            {
                return true;
            }
        }

        return false;
    }

    private void ResetSpectatorView(MatchController controller)
    {
        _sideGrids.Clear();
        _spectatorView = controller.IsSpectating ? FogView.FullReveal : null;
    }

    /// <summary>
    /// Follows a Side's defeat: a player whose own Side is Defeated switches to the Spectator view,
    /// keeping their Team's Exploration, and a view no longer offered gives way to the first choice.
    /// </summary>
    internal void FollowSpectating()
    {
        if (!_initialized || _match == null || !_match.IsSpectating)
        {
            return;
        }

        if (_spectatorView == null && _playerGrid != null)
        {
            foreach (SideId ally in _match.AlliesOf(_match.LocalSide))
            {
                _sideGrids[ally] = (VisibilityState[])_playerGrid.Clone();
            }

            _spectatorView = FogView.FullReveal;
        }

        IReadOnlyList<FogView> choices = SpectatorViewChoices;
        FogView view = ContainsView(choices, _spectatorView!) ? _spectatorView! : choices[0];
        _spectatorView = view;
        RefreshVisibility();
        SpectatorViewChanged?.Invoke(view);
    }

    private static bool ContainsView(IReadOnlyList<FogView> views, FogView view)
    {
        for (int i = 0; i < views.Count; i++)
        {
            if (views[i].Equals(view))
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshSpectatorVisibility()
    {
        if (_match == null || _playerGrid == null || _spectatorView == null)
        {
            return;
        }

        IReadOnlyList<SideId> allSides = _match.SideIds;
        for (int i = 0; i < allSides.Count; i++)
        {
            if (IsFirstOfTeam(allSides[i]))
            {
                RefreshTeamGrid(allSides[i]);
            }
        }

        ComposeViewedGrid(_spectatorView);

        bool fullReveal = _spectatorView.IsFullReveal;
        IReadOnlyList<Deposit> deposits = _match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit deposit = deposits[i];
            if (deposit == null || !GodotObject.IsInstanceValid(deposit) || deposit.IsDepleted)
            {
                continue;
            }

            VisibilityState state = fullReveal || IsDepositSeenByView(deposit)
                ? VisibilityState.Visible
                : GetPlayerVisibilityAt(GetWorldPosition(deposit)) == VisibilityState.Unexplored
                    ? VisibilityState.Unexplored
                    : VisibilityState.Explored;
            deposit.SetPlayerVisibility(state, fullReveal);
        }

        for (int i = 0; i < allSides.Count; i++)
        {
            SideId side = allSides[i];
            ApplySpectatorEntityVisibility(side);
            if (IsFirstOfTeam(side))
            {
                UpdateSideBuildingDiscovery(side);
            }
        }

        foreach (HashSet<Building> discovered in _discoveredEnemyBuildings.Values)
        {
            PruneDeadDiscoveredBuildings(discovered);
        }

        UploadFogTexture();
    }

    private void RefreshTeamGrid(SideId leaderSide)
    {
        if (!_sideGrids.TryGetValue(leaderSide, out VisibilityState[]? grid))
        {
            grid = new VisibilityState[_gridWidth * _gridHeight];
            _sideGrids[leaderSide] = grid;
        }

        for (int i = 0; i < grid.Length; i++)
        {
            if (grid[i] == VisibilityState.Visible)
            {
                grid[i] = VisibilityState.Explored;
            }
        }

        // Sight and Exploration are shared per Team: stamp once and share the grid across allies.
        IReadOnlyList<SideId> allies = AlliesOf(leaderSide);
        for (int i = 0; i < allies.Count; i++)
        {
            _sideGrids[allies[i]] = grid;
        }

        StampTeamVision(grid, leaderSide);
    }

    private void ComposeViewedGrid(FogView view)
    {
        if (_playerGrid == null)
        {
            return;
        }

        if (view.IsFullReveal)
        {
            Array.Fill(_playerGrid, VisibilityState.Visible);
            return;
        }

        Array.Fill(_playerGrid, VisibilityState.Unexplored);
        for (int s = 0; s < view.Sides.Count; s++)
        {
            if (!_sideGrids.TryGetValue(view.Sides[s], out VisibilityState[]? grid))
            {
                continue;
            }

            for (int i = 0; i < _playerGrid.Length; i++)
            {
                if (grid[i] > _playerGrid[i])
                {
                    _playerGrid[i] = grid[i];
                }
            }
        }
    }

    private void ApplySpectatorEntityVisibility(SideId side)
    {
        if (_match == null || _spectatorView == null)
        {
            return;
        }

        bool always = _spectatorView.IsFullReveal || Contains(_spectatorView.Sides, side);
        IReadOnlyList<Robot> robots = _match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive)
            {
                r.SetVisibleToPlayer(always || IsSeenByView(r));
            }
        }

        IReadOnlyList<Building> buildings = _match.GetBuildings(side);
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive)
            {
                b.SetVisibleToPlayer(always || IsSeenByView(b));
            }
        }
    }

    private bool IsSeenByView(SideEntity entity)
    {
        IReadOnlyList<SideId> viewers = _spectatorView!.Sides;
        for (int i = 0; i < viewers.Count; i++)
        {
            if (IsEntityVisibleTo(viewers[i], entity))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDepositSeenByView(Deposit deposit)
    {
        IReadOnlyList<SideId> viewers = _spectatorView!.Sides;
        for (int i = 0; i < viewers.Count; i++)
        {
            if (IsDepositVisibleTo(viewers[i], deposit))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(IReadOnlyList<SideId> sides, SideId side)
    {
        for (int i = 0; i < sides.Count; i++)
        {
            if (sides[i] == side)
            {
                return true;
            }
        }

        return false;
    }
}
