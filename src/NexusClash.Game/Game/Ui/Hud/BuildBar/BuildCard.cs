using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Definitions;
using NexusClash.Entities.Buildings;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>
/// One square card of the build bar, authored in build_card.tscn: the rendered preview,
/// the B-digit hotkey badge, the live cost row and the teal ring while placing. The script binds
/// the card's building to the authored nodes and reports clicks.
/// </summary>
public sealed partial class BuildCard : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _preview = null!;
    [Export] private Label _fallbackName = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private UiCostRow _costRow = null!;
    /// <summary>The second line of a cost too wide for one.</summary>
    [Export] private UiCostRow _moreCostRow = null!;
    /// <summary>The cost of what is paid for in Credits.</summary>
    [Export] private Label _creditsCost = null!;
    /// <summary>The name of the Tier it waits for.</summary>
    [Export] private Label _lock = null!;
    [Export] private float _costLineHeight = 16f;
    [Export] private Panel _ring = null!;
    [Export] private float _narrowCostIconSize = 8f;
    [Export] private int _narrowCostFontSize = 10;

    private GoodAmounts _cost;
    private GoodAmounts? _available;
    private MatchGoods? _goods;

    /// <summary>Emitted when the player clicks the card, carrying the building's definition id.</summary>
    [Signal]
    public delegate void PickedEventHandler(string buildingId);

    /// <summary>The building this card places.</summary>
    public DefinitionId Type { get; private set; }
    public UiButton Button => _button;
    public TextureRect Preview => _preview;
    public Label? FallbackName => _fallbackName.Visible ? _fallbackName : null;
    public UiHotkeyBadge Badge => _badge;
    public UiCostRow CostRow => _costRow;
    public UiCostRow MoreCostRow => _moreCostRow;
    public string CreditsText => _creditsCost.Visible ? _creditsCost.Text : string.Empty;
    /// <summary>What the Tier is called that opens it; empty when it is open.</summary>
    public string LockText => _lock.Visible ? _lock.Text : string.Empty;
    public Panel Ring => _ring;
    public UiTooltipTrigger Tooltip { get; private set; } = null!;
    public bool IsAffordable { get; private set; } = true;
    /// <summary>False while the Side already has as many of this building as it may (e.g. two HQs), or it is for a higher Tier.</summary>
    public bool IsAvailable { get; private set; } = true;
    public bool IsActive { get; private set; }

    /// <summary>Binds the card to a road tool, as <paramref name="tool"/> shows it.</summary>
    public void Bind(DefinitionId type, RoadToolDefinition? tool, BuildMenu menu, Func<GoodAmounts?> available)
    {
        Type = type;
        Bind(tool?.Picture, tool?.DisplayName ?? string.Empty, menu, available);
    }

    /// <summary>Binds the preview, last hotkey in <paramref name="menu"/> and tooltip of the card's building.</summary>
    public void Bind(BuildingDefinition building, Texture2D? preview, BuildMenu menu, Func<GoodAmounts?> available)
    {
        Type = building.DefinitionId;
        Bind(preview, building.DisplayName, menu, available);
    }

    private void Bind(Texture2D? texture, string name, BuildMenu menu, Func<GoodAmounts?> available)
    {
        _preview.Texture = texture;
        _preview.Visible = texture != null;
        _fallbackName.Visible = texture == null;
        _fallbackName.Text = name;
        Key hotkey = menu.KeyOf(Type);
        _badge.Visible = hotkey != Key.None;
        _badge.Key = hotkey != Key.None ? ControlBindings.KeyLabel(hotkey) : string.Empty;
        Tooltip = UiKit.AddTooltip(_button, () => BuildBarView.TooltipFor(Type, available(), this));
    }

    /// <summary>Makes the card <paramref name="width"/> wide; a narrow one shows its cost smaller so that its cost still fits.</summary>
    public void SetWidth(float width, bool isNarrow)
    {
        _button.CustomMinimumSize = new Vector2(width, _button.CustomMinimumSize.Y);
        float iconSize = isNarrow ? _narrowCostIconSize : UiCostRow.DefaultIconSize;
        int fontSize = isNarrow ? _narrowCostFontSize : UiCostRow.DefaultFontSize;
        _costRow.Configure(iconSize, fontSize);
        _moreCostRow.Configure(iconSize, fontSize);
        ShowCost();
    }

    /// <summary>
    /// Shows the cost against the Stockpile, and whether this building is being placed. A card past
    /// its building limit (<paramref name="withinLimit"/> false) is muted like an unaffordable one, and so is one that waits for <paramref name="neededTier"/>, whose name it shows.
    /// </summary>
    public void Refresh(GoodAmounts cost, GoodAmounts? available, bool affordable, bool active, bool withinLimit = true, MatchGoods? goods = null, int credits = 0, string? neededTier = null)
    {
        IsAffordable = affordable;
        UiKit.SetActive(_lock, neededTier != null);
        UiKit.SetText(_lock, neededTier);
        withinLimit &= neededTier == null;
        IsAvailable = withinLimit;
        IsActive = active;
        affordable = affordable && withinLimit;
        UiCostAmountState state = affordable ? UiCostAmountState.Normal : UiCostAmountState.Muted;
        _costRow.SetTextState(state);
        _moreCostRow.SetTextState(state);
        _cost = cost;
        _available = available;
        _goods = goods;
        ShowCost();
        UiKit.SetActive(_creditsCost, credits > 0);
        UiKit.SetText(_creditsCost, $"{credits} Credits");
        _creditsCost.ThemeTypeVariation = (affordable ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
        _button.ThemeTypeVariation = Variation(affordable, active);
        _preview.Modulate = affordable ? Colors.White : UiTheme.Palette("preview_unaffordable");
        _fallbackName.ThemeTypeVariation = (affordable ? UiTextStyle.CardName : UiTextStyle.CardNameMuted).Variation;
        UiKit.SetActive(_ring, active);
    }

    /// <summary>Shows the cost on one line, or on two when it is wider than the card.</summary>
    private void ShowCost()
    {
        _costRow.SetCost(_cost, _available, _goods);
        bool isLong = _cost.Count > 1 && _costRow.GetCombinedMinimumSize().X > _button.CustomMinimumSize.X;
        if (isLong)
        {
            int first = (_cost.Count + 1) / 2;
            _costRow.SetCost([.. _cost.Take(first)], _available, _goods);
            _moreCostRow.SetCost([.. _cost.Skip(first)], _available, _goods);
        }

        UiKit.SetActive(_moreCostRow, isLong);
        float top = isLong ? _moreCostRow.OffsetTop - _costLineHeight : _moreCostRow.OffsetTop;
        _costRow.OffsetTop = top;
        _costRow.OffsetBottom = top + _costLineHeight;
    }

    /// <summary>Connected to the card button's pressed signal in build_card.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);

    private static string Variation(bool affordable, bool active)
    {
        if (affordable)
        {
            return active ? UiStyles.BuildCardActiveButton : UiStyles.BuildCardButton;
        }

        return active ? UiStyles.BuildCardUnaffordableActiveButton : UiStyles.BuildCardUnaffordableButton;
    }
}
