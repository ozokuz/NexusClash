using System;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>
/// The local viewer's <see cref="MatchView"/>: taken after the last tick of a frame (a player's after
/// every tick, as it decides which events they see), after a keyframe restore and after an order applied between ticks. The minimap, the Path markers and the
/// selection read it. A LAN Guest runs no simulation: its view is the one the Host last sent.
/// </summary>
public sealed partial class MatchController
{
    private MatchView? _lastView;

    /// <summary>Raised with each <see cref="LastView"/> that is drawn: once for all the ticks of a frame.</summary>
    public event Action<MatchView>? ViewUpdated;

    /// <summary>
    /// Who the local player watches as: their Side's Team, or a spectator once they hold no Seat or
    /// are Defeated. A Defeated player whose ally still stands keeps their Team's view. Solo's debug
    /// full-map reveal watches as a spectator too, so every Unit and building is drawn.
    /// </summary>
    public Viewer LocalViewer =>
        (IsSpectating && !(HoldsSeat && HasStandingAlly(SeatSide))) || _fogOfWar is { IsFullMapRevealEnabled: true }
            ? Viewer.Spectator
            : Viewer.Of(_fogOfWar?.LocalViewerSeat ?? SeatSide);

    /// <summary>What the local viewer may know of the match as of the last tick; null before the match starts (or, on a LAN Guest, before the Host's first view).</summary>
    public MatchView? LastView => _lastView;

    /// <summary>
    /// Takes a new <see cref="LastView"/> after a change made between ticks (a Unit spawned, a
    /// building placed, a test's set-up); inside a tick the view waits for the tick's end.
    /// </summary>
    internal void RefreshViewBetweenTicks()
    {
        if (!_inTick && _lastView != null)
        {
            RefreshView();
        }
    }

    /// <summary>Takes a new <see cref="LastView"/> from the simulation, redraws the views from it and raises <see cref="ViewUpdated"/>.</summary>
    internal void RefreshView()
    {
        TakeView();
        _hostViews?.DrawView(_lastView);
        PublishView();
    }

    /// <summary>Takes a new <see cref="LastView"/> from the simulation; the views draw from it before it is published.</summary>
    private void TakeView()
    {
        if (ActiveLanSession != null && ActiveLanSession.IsLanGuest)
        {
            return;
        }

        _lastView = _simulation == null ? null : Observer.Observe(_simulation, LocalViewer);
        WatchStumps();
    }

    /// <summary>Takes each Side's Unit cap reservations and redraws the fog from <see cref="LastView"/>, then raises <see cref="ViewUpdated"/>.</summary>
    private void PublishView()
    {
        if (_lastView == null || (ActiveLanSession != null && ActiveLanSession.IsLanGuest))
        {
            return;
        }

        _nodes.ShowReservations(_lastView);
        _nodes.ShowExchange(_lastView);
        _fogOfWar?.Redraw();
        AnnounceLocalSide();
        ViewUpdated?.Invoke(_lastView);
    }
}
