using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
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
    [Export] private Panel _ring = null!;
    [Export] private float _narrowCostIconSize = 10f;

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
    public Panel Ring => _ring;
    public UiTooltipTrigger Tooltip { get; private set; } = null!;
    public bool IsAffordable { get; private set; } = true;
    /// <summary>False while the Side already has as many of this building as it may (e.g. two HQs).</summary>
    public bool IsAvailable { get; private set; } = true;
    public bool IsActive { get; private set; }

    /// <summary>Binds the preview, hotkey (its place in the bar's <paramref name="roster"/>) and tooltip of the card's building.</summary>
    public void Bind(BuildingDefinition building, IReadOnlyList<DefinitionId> roster, Func<GoodAmounts?> available)
    {
        Type = building.DefinitionId;
        Texture2D? texture = building.PreviewIcon;
        _preview.Texture = texture;
        _preview.Visible = texture != null;
        _fallbackName.Visible = texture == null;
        _fallbackName.Text = building.DisplayName;
        Key hotkey = ControlBindings.PickBuildingKey(Type, roster);
        _badge.Visible = hotkey != Key.None;
        _badge.Key = hotkey != Key.None ? ControlBindings.KeyLabel(hotkey) : string.Empty;
        Tooltip = UiKit.AddTooltip(_button, () => BuildBarView.TooltipFor(Type, available(), this));
    }

    /// <summary>Makes the card <paramref name="width"/> wide; a narrow one shows smaller Goods icons so that its cost still fits.</summary>
    public void SetWidth(float width, bool isNarrow)
    {
        _button.CustomMinimumSize = new Vector2(width, _button.CustomMinimumSize.Y);
        _costRow.Configure(isNarrow ? _narrowCostIconSize : UiCostRow.DefaultIconSize, UiCostRow.DefaultFontSize);
    }

    /// <summary>
    /// Shows the cost against the Stockpile, and whether this building is being placed. A card past
    /// its building limit (<paramref name="withinLimit"/> false) is muted like an unaffordable one.
    /// </summary>
    public void Refresh(GoodAmounts cost, GoodAmounts? available, bool affordable, bool active, bool withinLimit = true, MatchGoods? goods = null)
    {
        IsAffordable = affordable;
        IsAvailable = withinLimit;
        IsActive = active;
        affordable = affordable && withinLimit;
        _costRow.SetTextState(affordable ? UiCostAmountState.Normal : UiCostAmountState.Muted);
        _costRow.SetCost(cost, available, goods);
        _button.ThemeTypeVariation = Variation(affordable, active);
        _preview.Modulate = affordable ? Colors.White : UiTheme.Palette("preview_unaffordable");
        _fallbackName.ThemeTypeVariation = (affordable ? UiTextStyle.CardName : UiTextStyle.CardNameMuted).Variation;
        UiKit.SetActive(_ring, active);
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
