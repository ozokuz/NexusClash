using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud;

/// <summary>The panels in the HUD, and the bars that they keep clear of.</summary>
public sealed partial class ArenaHudController
{
    [Export] private HudPanels _panels = null!;

    public HudPanels Panels => _panels;

    private void MakeRoomForPanels()
    {
        _panels.KeepClearOf(_topLeftButtons, _idleFinderRoot, _power, _stockpileBar.Panel, _matchTimer, _spectatorPanel.Panel, _playbackBar.Panel, _selectionView.Panel, _buildBar.Panel, _inputMode.Button, MinimapPanel);

        // These become panels themselves, and leave this list then.
        _panels.KeepClearOf(_market.Panel, _deals.Panel, _effects.Panel);
    }

    /// <summary>Takes up the layout of the match's mode, or the one for watching it: a player who is Defeated gets that, too.</summary>
    private void UseLayoutOf(MatchController match) => _panels.UseLayout(match.Config.PlayedMode.Value, match.IsSpectating);
}
