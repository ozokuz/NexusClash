using System;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>
/// The local viewer's <see cref="MatchView"/>: taken once after every tick, after a keyframe
/// restore and after an order applied between ticks. The minimap, the Path markers and the
/// selection read it; a LAN Guest, which does not run the simulation yet, has none.
/// </summary>
public sealed partial class MatchController
{
    private MatchView? _lastView;

    /// <summary>Raised with each new <see cref="LastView"/>.</summary>
    public event Action<MatchView>? ViewUpdated;

    /// <summary>Who the local player watches as: their Side's Team, or a spectator once they hold no Seat or are Defeated.</summary>
    public Viewer LocalViewer => IsSpectating ? Viewer.Spectator : Viewer.Of(_fogOfWar?.LocalViewerSide ?? LocalSide);

    /// <summary>What the local viewer may know of the match as of the last tick; null on a LAN Guest or before the match starts.</summary>
    public MatchView? LastView => _lastView;

    /// <summary>
    /// Takes a new <see cref="LastView"/> after a change made between ticks (a Robot spawned, a
    /// building placed, a test's set-up); inside a tick the view waits for the tick's end.
    /// </summary>
    internal void RefreshViewBetweenTicks()
    {
        if (!_inTick && _lastView != null)
        {
            RefreshView();
        }
    }

    /// <summary>Takes a new <see cref="LastView"/> from the simulation and raises <see cref="ViewUpdated"/>.</summary>
    internal void RefreshView()
    {
        if (_simulation == null || (ActiveLanSession != null && ActiveLanSession.IsLanGuest))
        {
            _lastView = null;
            return;
        }

        _lastView = Observer.Observe(_simulation, LocalViewer);
        ViewUpdated?.Invoke(_lastView);
    }
}
