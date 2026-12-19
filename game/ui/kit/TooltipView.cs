using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The tooltip authored in tooltip.tscn: [Title ...... Hotkey badge] / Body / cost row / Warning
/// inside a self-sizing panel. <see cref="TooltipService"/> decides when and where it shows.
/// </summary>
public sealed partial class TooltipView : CanvasLayer
{
    public const float CostIconSize = 14f;
    public const int CostFontSize = 13;

    [Export] private UiPanel panel = null!;
    [Export] private HBoxContainer header = null!;
    [Export] private Label title = null!;
    [Export] private UiHotkeyBadge badge = null!;
    [Export] private Label body = null!;
    [Export] private UiCostRow cost = null!;
    [Export] private Label warning = null!;

    public UiPanel Panel => panel;
    public Label Title => title;
    public Label Body => body;
    public Label Warning => warning;

    /// <summary>Fills the parts of <paramref name="content"/> that are set and hides the rest.</summary>
    public void Apply(TooltipContent content)
    {
        bool hasTitle = !string.IsNullOrEmpty(content.Title);
        bool hasHotkey = !string.IsNullOrEmpty(content.Hotkey);
        UiKit.SetActive(header, hasTitle || hasHotkey);
        UiKit.SetText(title, content.Title);
        UiKit.SetActive(title, hasTitle);
        UiKit.SetActive(badge, hasHotkey);
        if (hasHotkey)
        {
            badge.Key = content.Hotkey!;
        }

        UiKit.SetText(body, content.Body);
        UiKit.SetActive(body, !string.IsNullOrEmpty(content.Body));

        bool hasCost = content.HasCost;
        UiKit.SetActive(cost, hasCost);
        if (hasCost)
        {
            cost.SetCost(content.Cost!.Value, content.Available);
        }

        UiKit.SetText(warning, content.Warning);
        UiKit.SetActive(warning, !string.IsNullOrEmpty(content.Warning));
    }

    /// <summary>Sizes the cost row; called once after the scene is instanced.</summary>
    public void ConfigureCost()
    {
        cost.Configure(CostIconSize, CostFontSize);
        cost.SetCost(default);
    }
}
