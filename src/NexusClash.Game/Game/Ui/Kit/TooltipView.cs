using System.Linq;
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

    [Export] private UiPanel _panel = null!;
    [Export] private HBoxContainer _header = null!;
    [Export] private Label _title = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private Label _body = null!;
    [Export] private UiCostRow _cost = null!;
    [Export] private Label _costEffect = null!;
    [Export] private Label _warning = null!;

    public UiPanel Panel => _panel;
    public Label Title => _title;
    public Label Body => _body;
    public Label CostEffect => _costEffect;
    public Label Warning => _warning;

    /// <summary>Fills the parts of <paramref name="content"/> that are set and hides the rest.</summary>
    public void Apply(TooltipContent content)
    {
        bool hasTitle = !string.IsNullOrEmpty(content.Title);
        bool hasHotkey = !string.IsNullOrEmpty(content.Hotkey);
        UiKit.SetActive(_header, hasTitle || hasHotkey);
        UiKit.SetText(_title, content.Title);
        UiKit.SetActive(_title, hasTitle);
        UiKit.SetActive(_badge, hasHotkey);
        if (hasHotkey)
        {
            _badge.Key = content.Hotkey!;
        }

        string body = string.Join("\n", new[] { content.Body, content.Credits }.Where(line => !string.IsNullOrEmpty(line)));
        UiKit.SetText(_body, body);
        UiKit.SetActive(_body, body.Length > 0);

        bool hasCost = content.HasCost;
        UiKit.SetActive(_cost, hasCost);
        if (hasCost)
        {
            _cost.SetCost(content.Cost!.Value, content.Available, content.Goods);
        }

        UiKit.SetText(_costEffect, content.CostEffect);
        UiKit.SetActive(_costEffect, hasCost && !string.IsNullOrEmpty(content.CostEffect));

        UiKit.SetText(_warning, content.Warning);
        UiKit.SetActive(_warning, !string.IsNullOrEmpty(content.Warning));
    }

    /// <summary>Sizes the cost row; called once after the scene is instanced.</summary>
    public void ConfigureCost()
    {
        _cost.Configure(CostIconSize, CostFontSize);
        _cost.SetCost(default);
    }
}
