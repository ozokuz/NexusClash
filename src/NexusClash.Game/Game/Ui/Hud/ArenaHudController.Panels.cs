using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud;

/// <summary>The panels in the HUD, what opens them besides their buttons and keys, and the bars that they keep clear of.</summary>
public sealed partial class ArenaHudController
{
    [Export] private HudPanels _panels = null!;

    public HudPanels Panels => _panels;

    private void ReadyPanels()
    {
        _panels.KeepClearOf(_topLeftButtons, _idleFinderRoot, _stockpileBar.Panel, _weather.Pill, _matchTimer, _notices, _sideLines.Panel, _playbackBar.Panel, _selectionView.Panel, _buildBar.Panel, _inputMode.Button, Ticker.Panel, MinimapPanel);
        _panels.LayoutChanged += PlaceUnderStockpileBar;
        _stockpileBar.MoodPressed += () => PressPanel(HudPanelTable.Mood);
        _weather.Pressed += () => PressPanel(HudPanelTable.Weather);
        _peoples.LookAsked += LookAt;
    }

    private void PressPanel(HudPanelDefinition panel)
    {
        NexusClash.App.NexusClashAudio.PlayCue(this, NexusClash.App.AudioCue.UiClick);
        _panels.Toggle(panel);
    }

    /// <summary>Takes up the layout of the match's mode, or the one for watching it: a player who is Defeated gets that, too.</summary>
    private void UseLayoutOf(MatchController match) => _panels.UseLayout(match.Config.PlayedMode.Value, match.IsSpectating);

    /// <summary>Which panels the match has now. The rest see to that themselves.</summary>
    private void RefreshPanels()
    {
        _panels[HudPanelTable.Stock].IsAvailable = _stockpileBar.Panel.Visible && (_stockpileBar.LeavesGoodsOut || _power.HasPower);
        _panels[HudPanelTable.Mood].IsAvailable = _mood.HasMood;
        _panels[HudPanelTable.Weather].IsAvailable = _weather.HasWeather;
        _panels[HudPanelTable.Peoples].IsAvailable = _peoples.HasPeoples;
        _panels[HudPanelTable.Standstills].IsAvailable = _alarms.HasAlarms;
        _panels[HudPanelTable.Effects].IsAvailable = _effects.HasEffects;
        _panels[HudPanelTable.RuleStates].IsAvailable = _ruleStates.HasStates;
        _panels.KeepButton(HudPanelTable.RuleStates, _ruleStates.MayHaveStates);
        _panels[HudPanelTable.Research].IsAvailable = _research.HasResearch;
    }
}
