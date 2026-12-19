using System;
using Godot;
using NexusClash.Data;
using NexusClash.Player;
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
    [Export] private BuildingType type;
    [Export] private UiButton button = null!;
    [Export] private TextureRect preview = null!;
    [Export] private Label fallbackName = null!;
    [Export] private UiHotkeyBadge badge = null!;
    [Export] private UiCostRow costRow = null!;
    [Export] private Panel ring = null!;

    /// <summary>Emitted when the player clicks the card, carrying the BuildingType as an int for scene connections.</summary>
    [Signal]
    public delegate void PickedEventHandler(int buildingType);

    public BuildingType Type => type;
    public UiButton Button => button;
    public TextureRect Preview => preview;
    public Label? FallbackName => fallbackName.Visible ? fallbackName : null;
    public UiHotkeyBadge Badge => badge;
    public UiCostRow CostRow => costRow;
    public Panel Ring => ring;
    public UiTooltipTrigger Tooltip { get; private set; } = null!;
    public bool IsAffordable { get; private set; } = true;
    /// <summary>False while the Side already has as many of this building as it may (e.g. two HQs).</summary>
    public bool IsAvailable { get; private set; } = true;
    public bool IsActive { get; private set; }

    /// <summary>Binds the preview, hotkey and tooltip of the card's building.</summary>
    public void Bind(Func<GoodAmounts?> available)
    {
        Texture2D? texture = preview.Texture ?? BuildPreviewSet.Get(type);
        preview.Texture = texture;
        preview.Visible = texture != null;
        fallbackName.Visible = texture == null;
        fallbackName.Text = BuildingCatalog.GetDisplayName(type);
        badge.Key = ControlBindings.KeyLabel(ControlBindings.PickBuildingKey(type));
        Tooltip = UiKit.AddTooltip(button, () => BuildBarView.TooltipFor(type, available(), this));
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
        costRow.SetTextState(affordable ? UiCostAmountState.Normal : UiCostAmountState.Muted);
        costRow.SetCost(cost, available);
        button.ThemeTypeVariation = Variation(affordable, active);
        preview.Modulate = affordable ? Colors.White : UiTheme.Palette("preview_unaffordable");
        fallbackName.ThemeTypeVariation = (affordable ? UiTextStyle.CardName : UiTextStyle.CardNameMuted).Variation;
        UiKit.SetActive(ring, active);
    }

    /// <summary>Connected to the card button's pressed signal in build_card.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, (int)type);

    private static string Variation(bool affordable, bool active)
    {
        if (affordable)
        {
            return active ? UiStyles.BuildCardActiveButton : UiStyles.BuildCardButton;
        }

        return active ? UiStyles.BuildCardUnaffordableActiveButton : UiStyles.BuildCardUnaffordableButton;
    }
}
