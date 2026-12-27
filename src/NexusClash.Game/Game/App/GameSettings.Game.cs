using System;
using NexusClash.Match;
using NexusClash.Ui.World;

namespace NexusClash.App;

/// <summary>What the player set about what the game shows.</summary>
public sealed partial class GameSettings
{
    private readonly NumberSetting _uiScale = new("ui_scale", 1f, 0.75f, 1.5f);
    private readonly SwitchSetting _hints = new("hints", true);
    private readonly ChoiceSetting<HealthBarRule> _healthBars = new("health_bars", HealthBarRule.WhenDamaged, Enum.GetValues<HealthBarRule>());
    private readonly ChoiceSetting<SideColours> _sideColours = new("side_colours", Match.SideColours.Standard, Enum.GetValues<Match.SideColours>());

    public NumberSetting UiScale => Loaded(_uiScale);

    /// <summary>Whether the hints for a first match come at all.</summary>
    public SwitchSetting Hints => Loaded(_hints);

    /// <summary>Over which Units and buildings a health bar hangs.</summary>
    public ChoiceSetting<HealthBarRule> HealthBars => Loaded(_healthBars);

    public ChoiceSetting<SideColours> SideColours => Loaded(_sideColours);

    private void AddGame()
    {
        Add(_uiScale, ApplyUiScale);
        Add(_hints);
        Add(_healthBars);
        Add(_sideColours, () => SidePaletteResource.Default.Use(_sideColours.Value));
    }

    private void ApplyUiScale()
    {
        if (Root is Godot.Window root)
        {
            root.ContentScaleFactor = _uiScale.Value;
        }
    }
}
