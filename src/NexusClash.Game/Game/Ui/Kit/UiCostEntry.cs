using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Kit;

/// <summary>One icon-and-amount pair inside a <see cref="UiCostRow"/>, authored in ui_cost_entry.tscn.</summary>
public sealed partial class UiCostEntry : HBoxContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _amount = null!;

    /// <summary>The Good whose amount this shows; none until <see cref="ShowGood"/>.</summary>
    public DefinitionId Good { get; private set; }
    public TextureRect Icon => _icon;
    public Label Amount => _amount;
    public Color AmountColor => _amount.GetThemeColor("font_color");

    /// <summary>Makes this the entry of <paramref name="good"/>, with its <paramref name="icon"/>.</summary>
    public void ShowGood(DefinitionId good, Texture2D? icon)
    {
        Good = good;
        _icon.Texture = icon;
    }

    /// <summary>Sizes the icon and spacing for a row with the given icon size.</summary>
    public void SetIconSize(float iconSize)
    {
        _icon.CustomMinimumSize = new Vector2(iconSize, iconSize);
        AddThemeConstantOverride("separation", Mathf.Max(2, Mathf.RoundToInt(iconSize * 0.18f)));
    }

    public void SetAmountVariation(string variation)
    {
        if (_amount.ThemeTypeVariation != variation)
        {
            _amount.ThemeTypeVariation = variation;
        }
    }
}
