using Godot;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>One icon-and-amount pair inside a <see cref="UiCostRow"/>, authored in ui_cost_row.tscn.</summary>
public sealed partial class UiCostEntry : HBoxContainer
{
    [Export] private GoodType _good;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _amount = null!;

    public GoodType Good => _good;
    public TextureRect Icon => _icon;
    public Label Amount => _amount;
    public Color AmountColor => _amount.GetThemeColor("font_color");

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
