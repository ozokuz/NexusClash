using System.Collections.Generic;
using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>
/// The build bar at the bottom of the HUD, authored in build_bar.tscn: one card (build_card.tscn)
/// per building the Side's Faction can place, in the Faction's order. The script binds affordability and the active placement to the
/// cards, keeps the bar between the minimap and the screen edge, and narrows the cards when they would not fit there.
/// </summary>
public sealed partial class BuildBarView : Node
{
    public const float CardHeight = 98f;
    public const float BottomOffset = 14f;
    public const int Padding = 10;
    private const float ReservedLeft = MinimapView.ScreenMargin + MinimapView.PanelSize + 12f;
    private const float ReservedRight = 14f;
    private const int NarrowSeparation = 4;

    [Export] private UiPanel _panel = null!;
    [Export] private Control _cardRow = null!;
    [Export] private PackedScene _cardScene = null!;

    private readonly List<BuildCard> _cards = [];
    private float _authoredCardWidth;
    private int _authoredSeparation;
    private float _shownCardWidth;
    private BuildingCatalog? _shownBuildings;
    private IReadOnlyList<DefinitionId> _shownRoster = [];

    private Func<GoodAmounts?> _availableProvider = () => null;

    /// <summary>Raised when the player clicks a card.</summary>
    public event Action<DefinitionId>? BuildingPicked;

    public UiPanel Panel => _panel;
    public IReadOnlyList<BuildCard> Cards => _cards;
    public float TopEdge => BottomOffset + CardHeight + Padding * 2f;

    public BuildCard? CardFor(DefinitionId type)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Type == type)
            {
                return _cards[i];
            }
        }

        return null;
    }

    public override void _Ready()
    {
        _authoredSeparation = _cardRow.GetThemeConstant("separation");
        Refresh(null, null, null);
        UpdateHorizontalPosition();
    }

    private void OnCardPicked(string buildingId) => BuildingPicked?.Invoke(new DefinitionId(buildingId));

    /// <summary>Gives each building of <paramref name="roster"/> its card, in order, and fits the panel to them.</summary>
    private void ShowBuildings(BuildingCatalog buildings, IReadOnlyList<DefinitionId> roster)
    {
        if (ReferenceEquals(_shownBuildings, buildings) && _shownRoster.SequenceEqual(roster))
        {
            return;
        }

        _shownBuildings = buildings;
        _shownRoster = roster;
        foreach (BuildCard card in _cards)
        {
            _cardRow.RemoveChild(card.Button);
            card.Button.QueueFree();
        }

        _cards.Clear();
        foreach (DefinitionId id in roster)
        {
            UiButton button = _cardScene.Instantiate<UiButton>();
            button.Name = $"BuildBtn_{id}";
            _cardRow.AddChild(button);
            BuildCard card = button.GetNode<BuildCard>("%CardLogic");
            card.Bind(buildings.Find(id)!, roster, () => _availableProvider());
            card.Picked += OnCardPicked;
            _authoredCardWidth = button.CustomMinimumSize.X;
            _cards.Add(card);
        }

        _shownCardWidth = 0f;
        UpdateHorizontalPosition();
    }

    /// <summary>Makes the cards as wide as authored, or as narrow as it takes to fit them all in <paramref name="room"/>.</summary>
    private void FitCards(float room)
    {
        if (_cards.Count == 0)
        {
            return;
        }

        int gaps = _cards.Count - 1;
        float inner = room - (Padding * 2f);
        bool isNarrow = (_cards.Count * _authoredCardWidth) + (gaps * _authoredSeparation) > inner;
        int separation = isNarrow ? NarrowSeparation : _authoredSeparation;
        float cardWidth = isNarrow ? Mathf.Floor((inner - (gaps * separation)) / _cards.Count) : _authoredCardWidth;
        if (cardWidth == _shownCardWidth)
        {
            return;
        }

        _shownCardWidth = cardWidth;
        _cardRow.AddThemeConstantOverride("separation", separation);
        foreach (BuildCard card in _cards)
        {
            card.SetWidth(cardWidth, isNarrow);
        }

        float width = (Padding * 2f) + (_cards.Count * cardWidth) + (gaps * separation);
        _panel.ConfigureSizing(width, 0f, 0f, 0f);
        _panel.CustomMinimumSize = new Vector2(width, _panel.CustomMinimumSize.Y);
    }

    /// <summary>Sets where the cards read the Stockpile for tooltips.</summary>
    public void SetAvailableProvider(Func<GoodAmounts?> available)
    {
        _availableProvider = available;
    }

    public override void _Process(double delta)
    {
        UpdateHorizontalPosition();
    }

    public void UpdateHorizontalPosition()
    {
        if (!_panel.IsInsideTree())
        {
            return;
        }

        Viewport vp = _panel.GetViewport();
        float canvasWidth = vp != null ? vp.GetVisibleRect().Size.X : UiKit.ReferenceResolution.X;
        float halfCanvas = canvasWidth * 0.5f;
        FitCards(canvasWidth - ReservedLeft - ReservedRight);
        float barWidth = _panel.CustomMinimumSize.X;
        float halfBar = barWidth * 0.5f;
        float centerX = Mathf.Min(0f, halfCanvas - ReservedRight - halfBar);
        centerX = Mathf.Max(centerX, -halfCanvas + ReservedLeft + halfBar);

        _panel.OffsetLeft = centerX - halfBar;
        _panel.OffsetRight = centerX + halfBar;
    }

    /// <summary>
    /// Shows what <paramref name="side"/>'s Faction can place, against its <paramref name="available"/>
    /// Goods. Without a match (<paramref name="config"/> null) the shown cards stay.
    /// </summary>
    public void Refresh(GoodAmounts? available, MatchConfig? config, DefinitionId? activeType, SideId side = SideId.Cyan)
    {
        if (config != null)
        {
            ShowBuildings(config.Buildings, config.BuildableBy(side));
        }
        else if (_shownBuildings == null)
        {
            ShowBuildings(BuildingCatalog.Default, BuildingCatalog.Default.Buildable);
        }

        MatchController? match = config != null ? MatchController.FindFor(_panel) : null;
        for (int i = 0; i < _cards.Count; i++)
        {
            BuildCard card = _cards[i];
            GoodAmounts cost = config != null ? config.GetBuildingCost(card.Type) : default;
            bool affordable = config == null || !available.HasValue
                || string.IsNullOrEmpty(config.Goods.FormatMissing(cost, available.Value));
            bool withinLimit = LimitWarning(match, card.Type) == null;
            card.Refresh(cost, available, affordable, activeType.HasValue && activeType.Value == card.Type, withinLimit, config?.Goods);
        }
    }

    /// <summary>Why the local Side may not place another <paramref name="type"/> (e.g. two HQs already), or null.</summary>
    private static string? LimitWarning(MatchController? match, DefinitionId type)
    {
        if (match == null || match.ControlledSide is not SideId side)
        {
            return null;
        }

        return BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string message) ? message : null;
    }

    public static TooltipContent TooltipFor(DefinitionId type, GoodAmounts? available, Node? context = null)
    {
        var match = MatchController.FindFor(context);
        MatchConfig? config = match != null ? match.Config : null;
        BuildingCatalog buildings = config?.Buildings ?? BuildingCatalog.Default;
        TooltipContent content = new()
        {
            Title = buildings.GetDisplayName(type),
            Hotkey = ControlBindings.PickBuildingLabel(type, match != null && config != null ? config.BuildableBy(match.LocalSide) : buildings.Buildable),
            Body = buildings.Find(type)?.Describe() ?? string.Empty
        };

        if (config != null)
        {
            GoodAmounts cost = config.GetBuildingCost(type);
            content.Cost = cost;
            content.Available = available;
            content.Goods = config.Goods;
            content.CostEffect = match?.DescribePurchase(cost);
            if (available.HasValue)
            {
                string missing = config.Goods.FormatMissing(cost, available.Value, "more ");
                if (!string.IsNullOrEmpty(missing))
                {
                    content.Warning = $"Need {missing}";
                }
            }
        }

        if (LimitWarning(match, type) is string limit)
        {
            content.Warning = limit;
        }

        if (match != null && match.HasMatchEnded)
        {
            content.Warning = "The match has ended";
        }

        return content;
    }
}
