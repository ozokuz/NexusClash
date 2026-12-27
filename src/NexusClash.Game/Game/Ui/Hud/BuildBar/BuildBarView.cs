using System.Collections.Generic;
using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Market;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>
/// The build bar at the bottom of the HUD, authored in build_bar.tscn: one card (build_card.tscn)
/// per building the Side's Faction can place, in the Faction's order. When there are more than there are keys, it shows one page of
/// them at a time, with a tab (build_tab.tscn) for each. The script binds affordability and the active placement to the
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

    /// <summary>With more tabs than this they stand in two columns, or they would be too low to read.</summary>
    private const int MostTabsInColumn = 5;

    [Export] private UiPanel _panel = null!;
    [Export] private Control _cardRow = null!;
    [Export] private PackedScene _cardScene = null!;
    [Export] private Control _tabArea = null!;
    [Export] private Control _leftTabs = null!;
    /// <summary>Takes every second tab when there are too many for one column.</summary>
    [Export] private Control _rightTabs = null!;
    /// <summary>Stands for the tab missing on the right with an odd number of them, so that the others stay level with the left.</summary>
    [Export] private Control _rightFiller = null!;
    [Export] private PackedScene _tabScene = null!;

    private readonly List<BuildCard> _cards = [];
    private readonly List<UiButton> _tabs = [];
    private readonly List<UiHotkeyBadge> _tabBadges = [];
    private BuildKeys _keys;
    private BuildMenu _menu = BuildMenu.OnOnePage([]);
    private int _page;
    private readonly HashSet<DefinitionId> _unwanted = [];
    private float _authoredCardWidth;
    private int _authoredSeparation;
    private float _shownCardWidth;
    private BuildingCatalog? _shownBuildings;
    private IReadOnlyList<DefinitionId> _shownRoster = [];

    private Func<GoodAmounts?> _availableProvider = () => null;

    /// <summary>Raised when the player clicks a card.</summary>
    public event Action<DefinitionId>? BuildingPicked;

    /// <summary>Raised when the player clicks the tab of a page, with its place.</summary>
    public event Action<int>? PagePicked;

    public UiPanel Panel => _panel;

    /// <summary>The cards of every page, by page.</summary>
    public IReadOnlyList<BuildCard> Cards => _cards;

    /// <summary>One for each page; none when there is only one.</summary>
    public IReadOnlyList<UiButton> Tabs => _tabs;

    /// <summary>The page that shows, from 0.</summary>
    public int Page => _page;

    private IEnumerable<BuildCard> ShownCards => _cards.Where(card => card.Button.Visible);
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

    /// <summary>Shows page <paramref name="page"/> of the build menu, from 0.</summary>
    public void ShowPage(int page)
    {
        _page = Mathf.Clamp(page, 0, _menu.Pages.Count - 1);
        foreach (BuildCard card in _cards)
        {
            UiKit.SetActive(card.Button, _menu.PageOf(card.Type) == _page && !_unwanted.Contains(card.Type));
        }

        for (int i = 0; i < _tabs.Count; i++)
        {
            _tabs[i].ThemeTypeVariation = i == _page ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
        }

        _shownCardWidth = 0f;
        UpdateHorizontalPosition();
    }

    /// <summary>Shows the page that <paramref name="keys"/> pick from, and puts key caps only on what they pick now: on the tabs, on the cards of the open page, or on nothing.</summary>
    public void ShowKeys(BuildKeys keys)
    {
        _keys = keys;
        if (keys.OpenPage is int page && page != _page)
        {
            ShowPage(page);
        }

        foreach (BuildCard card in _cards)
        {
            bool isLive = keys.IsBuilding && (!_menu.HasPages || _menu.PageOf(card.Type) == keys.OpenPage);
            card.Badge.ShowAction(isLive ? _menu.ActionOf(card.Type) : null);
        }

        for (int i = 0; i < _tabBadges.Count; i++)
        {
            _tabBadges[i].ShowAction(keys is { IsBuilding: true, OpenPage: null } ? BuildMenu.PageAction(i) : null);
        }
    }

    /// <summary>Gives each page of <paramref name="menu"/> its tab, when it has several.</summary>
    private void ShowTabs(BuildMenu menu)
    {
        foreach (UiButton tab in _tabs)
        {
            tab.GetParent().RemoveChild(tab);
            tab.QueueFree();
        }

        _tabs.Clear();
        _tabBadges.Clear();
        UiKit.SetActive(_tabArea, menu.HasPages);
        bool hasTwoColumns = menu.Pages.Count > MostTabsInColumn;
        UiKit.SetActive(_rightTabs, hasTwoColumns);
        float gap = _leftTabs.GetThemeConstant("separation");
        int rows = hasTwoColumns ? (menu.Pages.Count + 1) / 2 : menu.Pages.Count;
        float mostHeight = Mathf.Floor((CardHeight + gap) / rows) - gap;
        for (int i = 0; menu.HasPages && i < menu.Pages.Count; i++)
        {
            int page = i;
            UiButton tab = _tabScene.Instantiate<UiButton>();
            tab.Name = $"BuildTab_{i}";
            (hasTwoColumns && i % 2 == 1 ? _rightTabs : _leftTabs).AddChild(tab);
            tab.CustomMinimumSize = tab.CustomMinimumSize with { Y = Mathf.Min(tab.CustomMinimumSize.Y, mostHeight) };
            tab.Text = menu.Pages[i].Title;
            _tabBadges.Add(tab.Badge!);
            tab.Pressed += () => ClickTab(page);
            _tabs.Add(tab);
        }

        UiKit.SetActive(_rightFiller, menu.Pages.Count % 2 == 1);
        _rightTabs.MoveChild(_rightFiller, -1);
    }

    private void ClickTab(int page)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ShowPage(page);
        PagePicked?.Invoke(page);
    }

    /// <summary>Gives each building of <paramref name="roster"/> its card, in the order of its page in <paramref name="menuOf"/>, and fits the panel to them.</summary>
    private void ShowBuildings(BuildingCatalog buildings, IReadOnlyList<DefinitionId> roster, Func<BuildMenu> menuOf, MatchConfig? config = null, SideId side = SideId.Cyan)
    {
        if (ReferenceEquals(_shownBuildings, buildings) && _shownRoster.SequenceEqual(roster))
        {
            return;
        }

        _shownBuildings = buildings;
        _shownRoster = roster;
        _menu = menuOf();
        ShowTabs(_menu);
        foreach (BuildCard card in _cards)
        {
            _cardRow.RemoveChild(card.Button);
            card.Button.QueueFree();
        }

        _cards.Clear();
        foreach (DefinitionId id in _menu.Pages.SelectMany(page => page.Buildings))
        {
            UiButton button = _cardScene.Instantiate<UiButton>();
            button.Name = $"BuildBtn_{id}";
            _cardRow.AddChild(button);
            BuildCard card = button.GetNode<BuildCard>("%CardLogic");
            if (RoadTools.IsTool(id))
            {
                card.Bind(id, RoadTools.ShownAs(id, config), () => TooltipFor(id, _availableProvider(), this, _keys));
            }
            else
            {
                BuildingDefinition building = buildings.Find(id)!;
                card.Bind(building, config != null ? config.PreviewOf(building, side) : building.PreviewIcon, () => TooltipFor(id, _availableProvider(), this, _keys));
            }

            card.Picked += OnCardPicked;
            _authoredCardWidth = button.CustomMinimumSize.X;
            _cards.Add(card);
        }

        ShowPage(0);
        ShowKeys(_keys);
    }

    /// <summary>Makes the cards of the page as wide as authored, or as narrow as it takes to fit them all in <paramref name="room"/> beside the tabs.</summary>
    private void FitCards(float room)
    {
        int count = ShownCards.Count();
        if (count == 0)
        {
            return;
        }

        int gaps = count - 1;
        float tabs = _menu.HasPages ? _tabArea.GetCombinedMinimumSize().X + _authoredSeparation : 0f;
        float inner = room - (Padding * 2f) - tabs;
        bool isNarrow = (count * _authoredCardWidth) + (gaps * _authoredSeparation) > inner;
        int separation = isNarrow ? NarrowSeparation : _authoredSeparation;
        float cardWidth = isNarrow ? Mathf.Floor((inner - (gaps * separation)) / count) : _authoredCardWidth;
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

        float width = (Padding * 2f) + tabs + (count * cardWidth) + (gaps * separation);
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
            ShowBuildings(config.Buildings, config.BuildableBy(side), () => config.BuildMenuOf(side), config, side);
        }
        else if (_shownBuildings == null)
        {
            ShowBuildings(BuildingCatalog.Default, BuildingCatalog.Default.Buildable, () => BuildMenu.OnOnePage(BuildingCatalog.Default.Buildable));
        }

        MatchController? match = config != null ? MatchController.FindFor(_panel) : null;
        HideUnwanted(match, side);
        for (int i = 0; i < _cards.Count; i++)
        {
            BuildCard card = _cards[i];
            if (RoadTools.IsTool(card.Type))
            {
                RefreshRoadTool(card, match, side, available, activeType);
                continue;
            }

            GoodAmounts cost = match?.BillFor(side, card.Type) ?? config?.GetBuildingCost(card.Type) ?? default;
            int credits = config?.GetBuildingCredits(card.Type) ?? 0;
            bool affordable = config == null || !available.HasValue
                || (string.IsNullOrEmpty(config.Goods.FormatMissing(cost, available.Value)) && CreditsWarning(match, credits) == null);
            bool withinLimit = LimitWarning(match, card.Type) == null;
            card.Refresh(cost, available, affordable, activeType.HasValue && activeType.Value == card.Type, withinLimit, config?.Goods, credits, LockOf(match, side, card.Type));
        }
    }

    /// <summary>What only a neutral people wants has no card where no such people lives.</summary>
    private void HideUnwanted(MatchController? match, SideId side)
    {
        if (match?.LastView == null)
        {
            return;
        }

        bool isChanged = false;
        foreach (BuildCard card in _cards)
        {
            bool isUnwanted = match.MayMake(side, card.Type, isBuilding: true) is { Lock: LockReason.NeedsPeople };
            isChanged |= isUnwanted ? _unwanted.Add(card.Type) : _unwanted.Remove(card.Type);
        }

        if (isChanged)
        {
            ShowPage(_page);
        }
    }

    /// <summary>Why the local Side may not place another <paramref name="type"/> (e.g. two HQs already), or null.</summary>
    private static string? LimitWarning(MatchController? match, DefinitionId type)
    {
        if (match == null || match.ControlledSide is not SideId side)
        {
            return null;
        }

        return BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string message) ? message : TooEarlyWarning(match, type);
    }

    /// <summary>What the Tier or the technology is called that opens <paramref name="id"/> for <paramref name="side"/>; null for what is open.</summary>
    private static string? LockOf(MatchController? match, SideId side, DefinitionId id) => match?.MayMake(side, id) switch
    {
        { Lock: LockReason.NeedsTier, Tier: int tier } => match.Config.TierNameOf(side, tier),
        { Lock: LockReason.NeedsTechnology, Technology: DefinitionId technology } => match.Config.TechnologyNameOf(technology),
        { Lock: LockReason.NeedsGlade } => "a Glade",
        _ => null,
    };

    /// <summary>"Heroes come at 3:00" for a Hero building that nobody may build yet, or null.</summary>
    private static string? TooEarlyWarning(MatchController match, DefinitionId type) =>
        match.Config.Buildings.Find(type) is { IsHeroHome: true } && match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Heroes is { } rules && match.LastView is { } view && rules.IsTooEarly(view.Tick)
            ? $"Heroes come at {TickerText.Span(rules.FromSeconds)}"
            : null;

    /// <summary>"Not enough Credits" when the local Side can't pay <paramref name="credits"/>, on Debt neither, or null.</summary>
    private static string? CreditsWarning(MatchController? match, int credits) =>
        credits > 0 && match?.ControlledSide is SideId side && match.LastView?.SideOf(side)?.Books is { } books && books.SpendingRoom < Credits.Of(credits)
            ? PlacementRejectionText.OfGround(PlacementRejection.NotEnoughCredits)
            : null;

    public static TooltipContent TooltipFor(DefinitionId type, GoodAmounts? available, Node? context = null, BuildKeys keys = default)
    {
        var match = MatchController.FindFor(context);
        MatchConfig? config = match != null ? match.Config : null;
        BuildingCatalog buildings = config?.Buildings ?? BuildingCatalog.Default;
        if (RoadTools.IsTool(type))
        {
            return RoadTooltip(type, available, match, keys);
        }

        TooltipContent content = new()
        {
            Title = buildings.GetDisplayName(type),
            Hotkey = (match != null && config != null ? config.BuildMenuOf(match.LocalSide) : BuildMenu.OnOnePage(buildings.Buildable)).LabelOf(type, keys),
            Body = buildings.Find(type)?.Describe() ?? string.Empty
        };

        if (config != null)
        {
            GoodAmounts cost = match?.BillFor(match.LocalSide, type) ?? config.GetBuildingCost(type);
            content.Cost = cost;
            content.Available = available;
            content.Goods = config.Goods;
            content.CostEffect = match?.DescribePurchase(cost);
            int credits = config.GetBuildingCredits(type);
            content.Credits = credits > 0 ? $"{credits} Credits" : null;
            content.Warning = CreditsWarning(match, credits);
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
