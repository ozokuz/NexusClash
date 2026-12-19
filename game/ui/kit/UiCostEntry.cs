using Godot;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>One icon-and-amount pair inside a <see cref="UiCostRow"/>, authored in ui_cost_row.tscn.</summary>
public sealed partial class UiCostEntry : HBoxContainer
{
    [Export] private GoodType good;
    [Export] private TextureRect icon = null!;
    [Export] private Label amount = null!;

    public GoodType Good => good;
    public TextureRect Icon => icon;
    public Label Amount => amount;
    public Color AmountColor => amount.GetThemeColor("font_color");

    /// <summary>Sizes the icon and spacing for a row with the given icon size.</summary>
    public void SetIconSize(float iconSize)
    {
        icon.CustomMinimumSize = new Vector2(iconSize, iconSize);
        AddThemeConstantOverride("separation", Mathf.Max(2, Mathf.RoundToInt(iconSize * 0.18f)));
    }

    public void SetAmountVariation(string variation)
    {
        if (amount.ThemeTypeVariation != variation)
        {
            amount.ThemeTypeVariation = variation;
        }
    }
}
