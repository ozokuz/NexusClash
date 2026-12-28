using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Player;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Definitions;
using NexusClash.Match;

namespace NexusClash.Ui.World;

/// <summary>
/// The pill under the Stockpile bar while placing a building:
/// "Placing Wood Station · Left-click to place · [Shift] keep placing · [RMB] cancel".
/// What else the player should know of the spot stands on a second line, wrapped to the room there is.
/// Turns amber ("waiting for 12 Ore") when unaffordable and clears automatically.
/// Authored in placement_hint_chip.tscn.
/// </summary>
public sealed partial class PlacementHintChip : Node
{
    public const string ScenePath = "res://Game/Ui/World/placement_hint_chip.tscn";
    public const float TopOffset = 70f;
    public const string ReadyText = "Left-click to place";
    public const string DrawText = "Drag to draw";
    public const string StakeText = "Left-click to set a stake";
    public const string MoveText = "Left-click to fold it up and open it there";

    [Export] private UiPanel _panel = null!;
    [Export] private Label _placingPrefixLabel = null!;
    [Export] private Label _buildingNameLabel = null!;
    [Export] private Label _actionLabel = null!;
    [Export] private Control _line = null!;
    [Export] private Control _keys = null!;
    [Export] private UiHotkeyBadge _firstKeyBadge = null!;
    [Export] private Label _firstKeyMeaningLabel = null!;
    [Export] private Label _firstKeyDot = null!;
    [Export] private Label _detailLabel = null!;
    private string _buildingName = string.Empty;
    private string _missingGoods = string.Empty;

    public UiPanel Panel => _panel;
    public bool IsVisible => _panel != null && GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public bool IsWaiting => IsVisible && !string.IsNullOrEmpty(_missingGoods);
    public string BuildingName => _buildingName;
    public string ActionText => _detailLabel.Text.Length > 0 ? $"{_actionLabel.Text} · {_detailLabel.Text}" : _actionLabel.Text;
    public Color ActionColor => _actionLabel != null ? _actionLabel.GetThemeColor("font_color") : Colors.Transparent;
    public string PlainText => $"Placing {_buildingName} · {ActionText} · {_firstKeyBadge.Key} {_firstKeyMeaningLabel.Text} · {FixedInputs.RightClick} cancel";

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
    /// <param name="isMove">It is a building the player has, which costs nothing to move.</param>
    /// <param name="costEffect">What paying for it would do to the player's Side, when it can.</param>
    /// <param name="spot">What it would get from the buildings it touches there and the Deposit under it.</param>
    public void Show(DefinitionId type, string missing, MatchConfig? config = null, string costEffect = "", string spot = "", bool setsStake = false, string freight = "", bool isMove = false)
    {
        _buildingName = (config?.Buildings ?? BuildingCatalog.Default).GetDisplayName(type);
        _missingGoods = missing ?? string.Empty;

        UiKit.SetText(_buildingNameLabel, _buildingName);

        ShowFirstKey(GameActions.AddModifier, "keep placing");
        bool waiting = _missingGoods.Length > 0;
        UiKit.SetText(_placingPrefixLabel, isMove ? "Moving" : "Placing");
        UiKit.SetText(_actionLabel, isMove ? MoveText : setsStake ? StakeText : waiting ? $"waiting for {_missingGoods}" : ReadyText);
        string payment = !waiting ? (setsStake ? string.Empty : costEffect) : setsStake ? $"then waiting for {_missingGoods}" : string.Empty;
        UiKit.SetText(_detailLabel, string.Join(" · ", new[] { payment, spot, freight }.Where(part => part.Length > 0)));
        _detailLabel.Visible = _detailLabel.Text.Length > 0;

        _actionLabel.ThemeTypeVariation = (waiting && !setsStake ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;

        if (!_panel.Visible)
        {
            _panel.Visible = true;
        }
    }

    /// <summary>Shows the road tool in hand and, as <paramref name="road"/>, what letting go would lay.</summary>
    public void ShowRoad(string tool, string missing, string road)
    {
        ShowTool(tool, missing, missing.Length > 0 ? $"needs {missing} more" : DrawText, road);
        ShowFirstKey(GameActions.RotatePlacement, "turn at the other corner");
    }

    /// <summary>Shows a tool for Carts, which needs one click or a drag from one building to another: <paramref name="how"/>, and what letting go would do.</summary>
    public void ShowCartTool(string tool, string how, string effect)
    {
        ShowTool(tool, string.Empty, how, effect);
        ShowFirstKey(null, string.Empty);
    }

    private void ShowTool(string tool, string missing, string action, string detail)
    {
        _buildingName = tool;
        _missingGoods = missing;
        UiKit.SetText(_buildingNameLabel, tool);
        UiKit.SetText(_actionLabel, action);
        UiKit.SetText(_detailLabel, detail);
        _detailLabel.Visible = detail.Length > 0;
        _actionLabel.ThemeTypeVariation = (missing.Length > 0 ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;
        _panel.Visible = true;
    }

    /// <summary>What else a key does with it, before the right-click that puts it back; null for nothing.</summary>
    private void ShowFirstKey(GameAction? action, string meaning)
    {
        _firstKeyBadge.ShowAction(action);
        UiKit.SetActive(_firstKeyMeaningLabel, _firstKeyBadge.Visible);
        UiKit.SetActive(_firstKeyDot, _firstKeyBadge.Visible);
        UiKit.SetText(_firstKeyMeaningLabel, meaning);
    }

    /// <summary>Makes it as wide as it needs to be, up to <paramref name="width"/>: the second line wraps, and the keys go when even the first line is too long.</summary>
    /// <returns>Its size.</returns>
    public Vector2 FitTo(float width)
    {
        float padding = _panel.GetCombinedMinimumSize().X - _panel.Content.GetCombinedMinimumSize().X;
        _keys.Visible = true;
        _keys.Visible = _line.GetCombinedMinimumSize().X + padding <= width;

        Font font = _detailLabel.GetThemeFont("font");
        int fontSize = _detailLabel.GetThemeFontSize("font_size");
        float natural = font.GetStringSize(_detailLabel.Text, HorizontalAlignment.Left, -1f, fontSize).X;
        float room = Mathf.Floor(Mathf.Min(Mathf.Ceil(natural) + 1f, width - padding));
        _detailLabel.CustomMinimumSize = new Vector2(room, font.GetMultilineStringSize(_detailLabel.Text, HorizontalAlignment.Left, room, fontSize).Y);

        // Until the next layout the label counts its lines at the width it had before.
        Vector2 size = _panel.GetCombinedMinimumSize();
        return _detailLabel.Visible ? size with { Y = size.Y - _detailLabel.GetCombinedMinimumSize().Y + _detailLabel.CustomMinimumSize.Y } : size;
    }

    public void Hide()
    {
        if (_panel != null && _panel.Visible)
        {
            _panel.Visible = false;
        }
    }
}
