using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Definitions;
using NexusClash.Match;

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
    public const string StakeText = "Left-click to set a stake";

    [Export] private UiPanel _panel = null!;
    [Export] private Label _placingPrefixLabel = null!;
    [Export] private Label _buildingNameLabel = null!;
    [Export] private Label _actionLabel = null!;
    private string _buildingName = string.Empty;
    private string _missingGoods = string.Empty;

    public UiPanel Panel => _panel;
    public bool IsVisible => _panel != null && GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public bool IsWaiting => IsVisible && !string.IsNullOrEmpty(_missingGoods);
    public string BuildingName => _buildingName;
    public string ActionText => _actionLabel != null ? _actionLabel.Text : string.Empty;
    public Color ActionColor => _actionLabel != null ? _actionLabel.GetThemeColor("font_color") : Colors.Transparent;
    public string PlainText => $"Placing {_buildingName} · {ActionText} · Shift keep placing · Esc cancel";

    /// <summary>Adds the authored placement hint chip (placement_hint_chip.tscn), hidden.</summary>
    public static PlacementHintChip Create(Node parent, string name = "PlacementHint")
    {
        UiPanel panel = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<UiPanel>();
        panel.Name = name;
        panel.Visible = false;
        parent.AddChild(panel);
        return panel.GetNode<PlacementHintChip>("%PlacementHintLogic");
    }

    /// <param name="setsStake">A click sends a Worker to set a stake, whatever the Stockpile holds.</param>
    /// <param name="freight">What bringing Goods from there costs; empty where nothing does.</param>
    /// <param name="costEffect">What paying for it would do to the player's Side, when it can.</param>
    /// <param name="spot">What it would get from the buildings it touches there and the Deposit under it.</param>
    public void Show(DefinitionId type, string missing, MatchConfig? config = null, string costEffect = "", string spot = "", bool setsStake = false, string freight = "")
    {
        _buildingName = (config?.Buildings ?? BuildingCatalog.Default).GetDisplayName(type);
        _missingGoods = missing ?? string.Empty;

        UiKit.SetText(_buildingNameLabel, _buildingName);

        bool waiting = _missingGoods.Length > 0;
        string action = setsStake ? (waiting ? $"{StakeText}, then waiting for {_missingGoods}" : StakeText)
            : waiting ? $"waiting for {_missingGoods}" : costEffect.Length > 0 ? $"{ReadyText} · {costEffect}" : ReadyText;
        action = spot.Length > 0 ? $"{action} · {spot}" : action;
        UiKit.SetText(_actionLabel, freight.Length > 0 ? $"{action} · {freight}" : action);

        _actionLabel.ThemeTypeVariation = (waiting && !setsStake ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;

        if (!_panel.Visible)
        {
            _panel.Visible = true;
        }
    }

    public void Hide()
    {
        if (_panel != null && _panel.Visible)
        {
            _panel.Visible = false;
        }
    }
}
