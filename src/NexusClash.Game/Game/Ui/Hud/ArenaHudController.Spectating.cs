using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation;
using NexusClash.Systems.Replays;

namespace NexusClash.Ui.Hud;

/// <summary>The HUD of whoever only watches: a Spectator, a defeated player, or one who plays a Replay back.</summary>
public sealed partial class ArenaHudController
{
    /// <summary>
    /// Shows the Spectator's HUD for <paramref name="match"/>: the side panel and fog switcher in
    /// place of the own Side's Stockpile bar and build bar.
    /// </summary>
    public void BindSpectating(MatchController match)
    {
        _stockpileBar.Panel.Visible = false;
        _power.Bind(null, null);
        _buildBar.Panel.Visible = false;
        _spectatorPanel.Bind(match);
        UseLayoutOf(match);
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
