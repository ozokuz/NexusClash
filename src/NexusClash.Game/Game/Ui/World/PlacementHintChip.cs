using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>
/// The pill under the Stockpile bar while placing a building:
/// "Placing Wood Station · Left-click to place · [Shift] keep placing · [Esc] cancel".
/// Turns amber ("waiting for 12 Ore") when unaffordable and clears automatically.
/// Authored in placement_hint_chip.tscn.
/// </summary>
public sealed partial class PlacementHintChip : Node
{
    public const string ScenePath = "res://Game/Ui/World/placement_hint_chip.tscn";
    public const float TopOffset = 70f;
    public const string ReadyText = "Left-click to place";

    [Export] private UiPanel panel = null!;
    [Export] private Label placingPrefixLabel = null!;
    [Export] private Label buildingNameLabel = null!;
    [Export] private Label actionLabel = null!;
    private string buildingName = string.Empty;
    private string missingGoods = string.Empty;

    public UiPanel Panel => panel;
    public bool IsVisible => panel != null && GodotObject.IsInstanceValid(panel) && panel.Visible;
    public bool IsWaiting => IsVisible && !string.IsNullOrEmpty(missingGoods);
    public string BuildingName => buildingName;
    public string ActionText => actionLabel != null ? actionLabel.Text : string.Empty;
    public Color ActionColor => actionLabel != null ? actionLabel.GetThemeColor("font_color") : Colors.Transparent;
    public string PlainText => $"Placing {buildingName} · {ActionText} · Shift keep placing · Esc cancel";

    /// <summary>Adds the authored placement hint chip (placement_hint_chip.tscn), hidden.</summary>
    public static PlacementHintChip Create(Node parent, string name = "PlacementHint")
    {
        UiPanel panel = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<UiPanel>();
        panel.Name = name;
        panel.Visible = false;
        parent.AddChild(panel);
        return panel.GetNode<PlacementHintChip>("%PlacementHintLogic");
    }

    public void Show(BuildingType type, string missing)
    {
        buildingName = BuildingCatalog.GetDisplayName(type);
        missingGoods = missing ?? string.Empty;

        UiKit.SetText(buildingNameLabel, buildingName);

        bool waiting = missingGoods.Length > 0;
        string action = waiting ? $"waiting for {missingGoods}" : ReadyText;
        UiKit.SetText(actionLabel, action);

        actionLabel.ThemeTypeVariation = (waiting ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;

        if (!panel.Visible)
        {
            panel.Visible = true;
        }
    }

    public void Hide()
    {
        if (panel != null && panel.Visible)
        {
            panel.Visible = false;
        }
    }
}
