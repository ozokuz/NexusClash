using System;
using Godot;
using NexusClash.Data;
using NexusClash.Player;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tools;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>
/// One square card of the build bar, authored in build_card.tscn: the rendered preview,
/// the B-digit hotkey badge, the live cost row and the teal ring while placing. The script binds
/// the card's building to the authored nodes and reports clicks.
/// </summary>
public sealed partial class BuildCard : Node
{
    [Export] private BuildingType _type;
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _preview = null!;
    [Export] private Label _fallbackName = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private UiCostRow _costRow = null!;
    [Export] private Panel _ring = null!;

    /// <summary>Emitted when the player clicks the card, carrying the BuildingType as an int for scene connections.</summary>
    [Signal]
    public delegate void PickedEventHandler(int buildingType);

    public BuildingType Type => _type;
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

    /// <summary>Binds the preview, hotkey and tooltip of the card's building.</summary>
    public void Bind(Func<GoodAmounts?> available)
    {
        Texture2D? texture = _preview.Texture ?? BuildPreviewSet.Get(_type);
        _preview.Texture = texture;
        _preview.Visible = texture != null;
        _fallbackName.Visible = texture == null;
        _fallbackName.Text = BuildingCatalog.GetDisplayName(_type);
        _badge.Key = ControlBindings.KeyLabel(ControlBindings.PickBuildingKey(_type));
        Tooltip = UiKit.AddTooltip(_button, () => BuildBarView.TooltipFor(_type, available(), this));
    }

    /// <summary>
    /// Shows the cost against the Stockpile, and whether this building is being placed. A card past
    /// its building limit (<paramref name="withinLimit"/> false) is muted like an unaffordable one.
    /// </summary>
    public void Refresh(GoodAmounts cost, GoodAmounts? available, bool affordable, bool active, bool withinLimit = true)
    {
        IsAffordable = affordable;
        IsAvailable = withinLimit;
        IsActive = active;
        affordable = affordable && withinLimit;
        _costRow.SetTextState(affordable ? UiCostAmountState.Normal : UiCostAmountState.Muted);
        _costRow.SetCost(cost, available);
        _button.ThemeTypeVariation = Variation(affordable, active);
        _preview.Modulate = affordable ? Colors.White : UiTheme.Palette("preview_unaffordable");
        _fallbackName.ThemeTypeVariation = (affordable ? UiTextStyle.CardName : UiTextStyle.CardNameMuted).Variation;
        UiKit.SetActive(_ring, active);
    }

    /// <summary>Connected to the card button's pressed signal in build_card.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, (int)_type);

    private static string Variation(bool affordable, bool active)
    {
        if (affordable)
        {
            return active ? UiStyles.BuildCardActiveButton : UiStyles.BuildCardButton;
        }

        return active ? UiStyles.BuildCardUnaffordableActiveButton : UiStyles.BuildCardUnaffordableButton;
    }
}
