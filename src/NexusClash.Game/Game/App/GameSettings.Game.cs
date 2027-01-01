using System;
using NexusClash.Match;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;

namespace NexusClash.App;

/// <summary>What the player set about what the game shows.</summary>
public sealed partial class GameSettings
{
    private readonly ChoiceSetting<string> _look = new("look", UiLook.Names[0], UiLook.Names);
    private readonly NumberSetting _uiScale = new("ui_scale", 1f, 0.75f, 1.5f);
    private string? _shownLook;
    private readonly SwitchSetting _hints = new("hints", true);
    private readonly ChoiceSetting<HealthBarRule> _healthBars = new("health_bars", HealthBarRule.WhenDamaged, Enum.GetValues<HealthBarRule>());
    private readonly ChoiceSetting<SideColours> _sideColours = new("side_colours", Match.SideColours.Standard, Enum.GetValues<Match.SideColours>());

    /// <summary>The name of the look the UI has.</summary>
    public ChoiceSetting<string> Look => Loaded(_look);

    public NumberSetting UiScale => Loaded(_uiScale);

    /// <summary>Whether the hints for a first match come at all.</summary>
    public SwitchSetting Hints => Loaded(_hints);

    /// <summary>Over which Units and buildings a health bar hangs.</summary>
    public ChoiceSetting<HealthBarRule> HealthBars => Loaded(_healthBars);

    public ChoiceSetting<SideColours> SideColours => Loaded(_sideColours);

    private void AddGame()
    {
        Add(_look, ApplyLook);
        Add(_uiScale, ApplyUiScale);
        Add(_hints);
        Add(_healthBars);
        Add(_sideColours, () => SidePaletteResource.Default.Use(_sideColours.Value));
    }

    private void ApplyLook()
    {
        // Each scene applies all settings when it opens, and dressing the whole UI again takes a moment.
        if (_shownLook != _look.Value)
        {
            _shownLook = _look.Value;
            UiTheme.Show(UiLook.Named(_shownLook));
        }
    }

    private void ApplyUiScale()
    {
        if (Root is Godot.Window root)
        {
            root.ContentScaleFactor = _uiScale.Value;
        }
    }
}
