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
/// the badge with the key that picks it now, the live cost row and the ring while placing. The script binds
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
    [Export] private float _costLineHeight = 18f;
    /// <summary>How far the picture moves up to leave room for a second line.</summary>
    [Export] private float _pictureLift = 7f;
    [Export] private Panel _ring = null!;
    [Export] private int _costFontSize = 14;
    [Export] private float _costIconSize = 14f;
    /// <summary>The room between two amounts, as a share of the icon's size.</summary>
    [Export] private float _costGap = 0.3f;
    /// <summary>A card narrower than this shows its cost smaller.</summary>
    [Export] private float _narrowWidth = 78f;
    [Export] private int _narrowCostFontSize = 12;
    [Export] private float _narrowCostIconSize = 11f;
    /// <summary>A card narrower than this shows its cost smaller still.</summary>
    [Export] private float _tinyWidth = 62f;
    [Export] private int _tinyCostFontSize = 10;
    [Export] private float _tinyCostIconSize = 8f;

    private GoodAmounts _cost;
    private GoodAmounts? _available;
    private MatchGoods? _goods;
    private int _fontSize;
    private float _pictureTop;
    private float _pictureEnd;
    private float _costTop;
    private UiCostAmountState _creditsState;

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

    public override void _Ready()
    {
        _fontSize = _costFontSize;
        _pictureTop = _preview.OffsetTop;
        _pictureEnd = _preview.OffsetBottom;
        _costTop = _costRow.OffsetTop;
    }

    /// <summary>Binds the card to a road tool, as <paramref name="tool"/> shows it.</summary>
    public void Bind(DefinitionId type, RoadToolDefinition? tool, Func<TooltipContent> tooltip)
    {
        Type = type;
        Bind(tool?.Picture, tool?.DisplayName ?? string.Empty, tooltip);
    }

    /// <summary>Binds the preview and <paramref name="tooltip"/> of the card's building.</summary>
    public void Bind(BuildingDefinition building, Texture2D? preview, Func<TooltipContent> tooltip)
    {
        Type = building.DefinitionId;
        Bind(preview, building.DisplayName, tooltip);
    }

    private void Bind(Texture2D? texture, string name, Func<TooltipContent> tooltip)
    {
        _preview.Texture = texture;
        _preview.Visible = texture != null;
        _fallbackName.Visible = texture == null;
        _fallbackName.Text = name;
        Tooltip = UiKit.AddTooltip(_button, tooltip);
    }

    /// <summary>Makes the card <paramref name="width"/> wide, with its cost as large as fits.</summary>
    public void SetWidth(float width)
    {
        _button.CustomMinimumSize = new Vector2(width, _button.CustomMinimumSize.Y);
        (_fontSize, float iconSize) = width < _tinyWidth ? (_tinyCostFontSize, _tinyCostIconSize)
            : width < _narrowWidth ? (_narrowCostFontSize, _narrowCostIconSize)
            : (_costFontSize, _costIconSize);
        // A long name is cut short on the narrowest cards. The tooltip has all of it.
        bool isTiny = width < _tinyWidth;
        _lock.AutowrapMode = isTiny ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.Word;
        _lock.ClipText = isTiny;
        _costRow.Configure(iconSize, _fontSize, _costGap);
        _moreCostRow.Configure(iconSize, _fontSize, _costGap);
        ShowCost();
    }

    /// <summary>
    /// Shows the cost against the Stockpile, and whether this building is being placed. A card past
    /// its building limit (<paramref name="withinLimit"/> false) has a dim picture, and so has one that waits for <paramref name="neededTier"/>, whose name it shows; one that is only too dear stays clear and its price says so.
    /// </summary>
    public void Refresh(GoodAmounts cost, GoodAmounts? available, bool affordable, bool active, bool withinLimit = true, MatchGoods? goods = null, int credits = 0, string? neededTier = null)
    {
        IsAffordable = affordable;
        UiKit.SetActive(_lock, neededTier != null);
        UiKit.SetText(_lock, neededTier);
        withinLimit &= neededTier == null;
        IsAvailable = withinLimit;
        IsActive = active;
        UiCostAmountState state = withinLimit ? UiCostAmountState.Normal : UiCostAmountState.Muted;
        _costRow.SetTextState(state);
        _moreCostRow.SetTextState(state);
        _cost = cost;
        // What can't be built isn't short of anything.
        _available = withinLimit ? available : null;
        _goods = goods;
        bool areCreditsShort = !affordable && (available is not GoodAmounts have || have.Covers(cost));
        _creditsState = withinLimit && areCreditsShort ? UiCostAmountState.Short : state;
        UiKit.SetActive(_creditsCost, credits > 0);
        UiKit.SetText(_creditsCost, $"{credits} Credits");
        ShowCost();
        _button.ThemeTypeVariation = active ? UiStyles.BuildBarCardOn : UiStyles.BuildBarCard;
        _preview.Modulate = withinLimit ? Colors.White : UiTheme.Palette("preview_unavailable");
        _fallbackName.ThemeTypeVariation = (withinLimit ? UiTextStyle.CardName : UiTextStyle.CardNameMuted).Variation;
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
        float top = isLong ? _moreCostRow.OffsetTop - _costLineHeight : _costTop;
        _costRow.OffsetTop = top;
        _costRow.OffsetBottom = top + _costLineHeight;
        float lift = isLong ? _pictureLift : 0f;
        _preview.OffsetTop = _pictureTop - lift;
        _preview.OffsetBottom = _pictureEnd - lift;
        _creditsCost.ThemeTypeVariation = UiStyles.CostAmount(_fontSize, _creditsState);
    }

    /// <summary>Connected to the card button's pressed signal in build_card.tscn.</summary>
    public void OnPressed() => EmitSignal(SignalName.Picked, Type.Value);
}
