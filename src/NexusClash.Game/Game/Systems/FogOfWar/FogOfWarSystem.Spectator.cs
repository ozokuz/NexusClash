using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// The Spectator's Fog of war: while the local player controls no Side, every Team keeps its own
/// fog in the match (as for players) and the rendered fog shows the chosen <see cref="FogView"/>, either the whole Map
/// or what a set of Sides sees together. Switching views only changes what is shown.
/// </summary>
public sealed partial class FogOfWarSystem
{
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
        Redraw();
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
        _spectatorView = controller.IsSpectating ? FogView.FullReveal : null;
    }

    /// <summary>
    /// Follows a Side's defeat: a player whose own Side is Defeated switches to the Spectator view,
    /// keeping their Team's view, and a view no longer offered gives way to the first choice.
    /// </summary>
    internal void FollowSpectating()
    {
        if (!_initialized || _match == null || !_match.IsSpectating)
        {
            return;
        }

        _spectatorView ??= FogView.FullReveal;
        IReadOnlyList<FogView> choices = SpectatorViewChoices;
        FogView view = ContainsView(choices, _spectatorView) ? _spectatorView : choices[0];
        _spectatorView = view;
        Redraw();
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

    private void RedrawSpectatorView()
    {
        if (_match == null || _playerGrid == null || _spectatorView == null)
        {
            return;
        }

        bool fullReveal = _spectatorView.IsFullReveal;
        if (fullReveal)
        {
            Array.Fill(_playerGrid, VisibilityState.Visible);
        }
        else
        {
            ComposeGrid(_spectatorView.Sides);
        }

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

        IReadOnlyList<SideId> allSides = _match.SideIds;
        for (int i = 0; i < allSides.Count; i++)
        {
            ApplySpectatorEntityVisibility(allSides[i]);
        }

        UploadFogTexture();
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
