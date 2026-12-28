using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Spectator;

namespace NexusClash.Ui.Hud;

/// <summary>The HUD of whoever only watches: a Spectator, a defeated player, or one who plays a Replay back.</summary>
public sealed partial class ArenaHudController
{
    [Export] private SideLinesView _sideLines = null!;
    [Export] private WatchedSideView _watchedSide = null!;

    public SideLinesView SideLines => _sideLines;
    public WatchedSideView WatchedSide => _watchedSide;

    private void ReadySpectating()
    {
        _sideLines.Panels = _panels;
        _watchedSide.Panels = _panels;
        _sideLines.Picked += side =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _watchedSide.Toggle(side);
            MarkWatchedSide();
        };
        _panels.LayoutChanged += MarkWatchedSide;
    }

    private void MarkWatchedSide() => _sideLines.OpenSide = _panels.IsOpen(HudPanelTable.WatchedSide) ? _watchedSide.Side : null;

    /// <summary>
    /// Shows the Spectator's HUD for <paramref name="match"/>: a line for each Side and the choice of Fog of war in
    /// place of the own Side's Stockpile bar and build bar.
    /// </summary>
    public void BindSpectating(MatchController match)
    {
        _stockpileBar.Panel.Visible = false;
        _power.Bind(null, null);
        _buildBar.Panel.Visible = false;
        UseLayoutOf(match);
        _sideLines.Bind(match);
        _watchedSide.Bind(match);
    }

    /// <summary>A Defeated player switches to the Spectator's HUD; a later defeat may open more fog views.</summary>
    private void HandleSideDefeated(SideId side)
    {
        if (_boundMatch != null && _boundMatch.HoldsSeat && _boundMatch.IsSpectating && !_boundMatch.HasMatchEnded)
        {
            BindSpectating(_boundMatch);
        }
    }

    /// <summary>Shows the playback bar when no human holds a Seat of <paramref name="match"/>; hides it otherwise.</summary>
    public void BindPlayback(MatchController match) => _playbackBar.Bind(match);

    /// <summary>Adds the Replay controls (Restart, timeline) for <paramref name="player"/> to the playback bar.</summary>
    public void BindReplay(ReplayPlayer player) => _playbackBar.BindReplay(player);
}
