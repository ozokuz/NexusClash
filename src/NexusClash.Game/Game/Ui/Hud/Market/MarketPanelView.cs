using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The Market in the HUD: a <see cref="MarketList"/> of the Goods in use and a small one of those with a star, the panel of the picked Good beside the list it was picked in, and the ticker, in the
/// full Market or pinned above the Build bar. It shows only in a match that has a Market. A Spectator sees every Side's Goods and lines, and trades nothing.
/// <para>All of it works by keyboard (MarketPanelView.Keys.cs), in either list.</para>
/// </summary>
public sealed partial class MarketPanelView : Node
{
    /// <summary>What the pinned ticker is called in the layout.</summary>
    private const string TickerPart = "ticker";

    /// <summary>Under which name a Spectator's stars are kept.</summary>
    private const string WatchingStars = "watching";

    [Export] private MarketList _full = null!;
    [Export] private MarketList _small = null!;
    [Export] private MarketGoodPanel _goodPanel = null!;

    /// <summary>In the full Market: shows every Good, or only those in use.</summary>
    [Export] private UiButton _allButton = null!;
    [Export] private TickerView _ticker = null!;
    [Export] private UiButton _pinTicker = null!;
    [Export] private TickerView _looseTicker = null!;

    private readonly UsedGoods _used = new();
    private MatchController? _match;
    private MatchView? _shown;
    private IReadOnlyList<MarketGood> _goods = [];
    private (SideId Side, IReadOnlyList<DefinitionId> Goods)? _first;
    private DefinitionId? _picked;
    private bool _picksInSmall;
    private bool _showsAll;
    private bool _mustChange;
    private HudPanels? _panels;

    /// <summary>The player sold a Good by hand, or set a line that sells it.</summary>
    public event Action? SaleMade;

    /// <summary>Raised with the news the player wants to look into, on either ticker.</summary>
    public event Action<TickerEntry>? NewsAsked;

    /// <summary>Told of a Good clicked; when it answers true, the click was for a Scheme that waits for its Good.</summary>
    public Func<DefinitionId, bool>? AimedAt { get; set; }

    /// <summary>The panel system both lists are in.</summary>
    public HudPanels? Panels
    {
        get => _panels;
        set
        {
            if (_panels == null && value != null)
            {
                _panels = value;
                value.OpenedByPlayer += TakeKeysWhenOpened;
                value.LayoutChanged += FollowPanels;
            }
        }
    }

    public MarketList Full => _full;
    public MarketList Small => _small;
    public MarketGoodPanel GoodPanel => _goodPanel;
    public TickerView LooseTicker => _looseTicker;

    /// <summary>Pins the ticker to the screen on its own, or puts it back.</summary>
    public UiButton PinTickerButton => _pinTicker;

    /// <summary>Shows every Good in the full Market, or only those in use.</summary>
    public UiButton AllButton => _allButton;

    /// <summary>The Good whose panel is open; null for none.</summary>
    public DefinitionId? Picked => _picked;

    private MarketList PickedIn => _picksInSmall ? _small : _full;
    private HudPanelDefinition PickedPanel => _picksInSmall ? HudPanelTable.SmallMarket : HudPanelTable.Market;

    public override void _Ready()
    {
        _goodPanel.OrderAsked += Give;
        _goodPanel.CloseAsked += Close;
        foreach (MarketList list in new[] { _full, _small })
        {
            list.Clicked += good => Click(good, list);
            list.TradeAsked += _goodPanel.Trade;
            list.StarAsked += ToggleStar;
        }

        foreach (TickerView ticker in new[] { _ticker, _looseTicker })
        {
            ticker.LookAsked += news => NewsAsked?.Invoke(news);
        }

        _allButton.Pressed += () =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _showsAll = !_showsAll;
            _mustChange = true;
            Refresh();
        };
        _pinTicker.Pressed += () =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _panels?.SetPartPinned(TickerPart, !_panels.IsPartPinned(TickerPart));
        };
        UiKit.AddTooltip(_allButton, new TooltipContent { Title = "Which Goods", Body = "At first only those that you have or that somebody trades." });
        UiKit.AddTooltip(_pinTicker, () => new TooltipContent
        {
            Title = _panels?.IsPartPinned(TickerPart) == true ? "Pinned to the screen" : "Pin the news",
            Body = "Pinned, the news of the Market also stand above the build bar, whether the Market is open or not.",
        });
    }

    /// <summary>Shows the Market in <paramref name="match"/>'s views from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        _used.Clear();
        _first = null;
        _showsAll = false;
        _picked = null;
        _ticker.Bind(match);
        _looseTicker.Bind(match);
        SetKeys(false);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }

        // A field that the mouse went into needs the letters too, which the camera would otherwise read.
        HoldKeyboard((_hasKeys && !IsHidden) || _goodPanel.IsTyping);
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        _goods = match != null ? MarketGood.AllOf(match) : [];
        if (_shown != null && _goods.Count > 0)
        {
            var normal = _goods.ToDictionary(good => good.Id, good => good.Good.NormalShelf);
            _used.Learn(_shown, good => normal[good]);
        }

        _full.Panel.IsAvailable = _goods.Count > 0;
        _small.Panel.IsAvailable = _goods.Count > 0;
        HashSet<DefinitionId> stars = [.. Stars()];
        _full.ShowGoods(_goods, good => _showsAll || _used.Contains(good) || stars.Contains(good), _picksInSmall ? null : _picked, stars.Contains, _mustChange);
        _small.ShowGoods(_goods, stars.Contains, _picksInSmall ? _picked : null, stars.Contains, _mustChange);
        _mustChange = false;
        _allButton.Text = _showsAll ? "Only in use" : $"Show all {_goods.Count}";
        _goodPanel.ShowGood(_goods.FirstOrDefault(good => good.Id == _picked), _hasKeys);
        FollowPanels();
    }

    /// <summary>Opens the panel of <paramref name="good"/> beside the list that is open, the full one first; without any it opens that.</summary>
    public void Pick(DefinitionId good)
    {
        if (OpenList() is MarketList open)
        {
            Pick(good, open);
        }
        else if (Panels?.Open(HudPanelTable.Market) == true)
        {
            Pick(good, _full);
        }
    }

    /// <summary>Closes the Good's panel and gives the keyboard back.</summary>
    public void Close()
    {
        _goodPanel.StopTyping();
        SetKeys(false);
        _picked = null;
        Refresh();
    }

    private void Pick(DefinitionId good, MarketList list)
    {
        (_picked, _picksInSmall) = (good, list == _small);
        Refresh();
        list.Reveal(good);
    }

    private MarketList? OpenList() => Panels?.IsOpen(HudPanelTable.Market) == true ? _full : Panels?.IsOpen(HudPanelTable.SmallMarket) == true ? _small : null;

    /// <summary>The Goods of the small Market: those the player starred, or the ones the Faction needs first.</summary>
    private IReadOnlyList<DefinitionId> Stars() => StarsKey() is not string key ? [] : GameSettings.From(this)?.StarsOf(key) ?? FirstStars();

    private string? StarsKey() => _goods.Count == 0 ? null : _match!.IsSpectating ? WatchingStars : _match.Config.FactionOf(_match.LocalSide).Id.Value;

    private IReadOnlyList<DefinitionId> FirstStars()
    {
        SideId side = _match!.IsSpectating ? _shown!.Sides[0].Side : _match.LocalSide;
        if (_first?.Side != side)
        {
            _first = (side, FirstGoods.Of(_match.Config, side, _goods.Select(good => good.Id)));
        }

        return _first!.Value.Goods;
    }

    private void ToggleStar(DefinitionId good)
    {
        if (StarsKey() is string key)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            IReadOnlyList<DefinitionId> stars = Stars();
            GameSettings.From(this)?.SetStarsOf(key, stars.Contains(good) ? stars.Where(each => each != good) : stars.Append(good));
            Refresh();
        }
    }

    /// <summary>The Good's panel goes with the list it belongs to, and stands beside it wherever that is.</summary>
    private void FollowPanels()
    {
        if (_panels == null)
        {
            return;
        }

        bool isPinned = _panels.IsPartPinned(TickerPart);
        _looseTicker.IsWanted = isPinned;
        _looseTicker.Refresh();
        _pinTicker.ThemeTypeVariation = isPinned ? UiStyles.PanelHeaderButtonOn : UiStyles.PanelHeaderButton;
        if ((_picked != null || _hasKeys) && !_panels.IsOpen(PickedPanel))
        {
            Close();
        }
        else if (_goodPanel.Panel.Visible)
        {
            _panels.PlaceBeside(_goodPanel.Panel, PickedPanel);
        }
    }

    private void Click(DefinitionId good, MarketList list)
    {
        if (AimedAt?.Invoke(good) == true)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (good == _picked && list == PickedIn)
        {
            Close();
        }
        else
        {
            Pick(good, list);
        }
    }

    private void Give(Func<SideId, MatchOrder> order)
    {
        if (_match is { IsSpectating: false } match)
        {
            MatchOrder given = order(match.LocalSide);
            HudOrders.Give(this, match, given, outcome => HearOutcome(given, outcome));
        }
    }

    /// <summary>Only a sale by hand is heard: a line may sell every few seconds. Every trade by hand has its slip.</summary>
    private void HearOutcome(MatchOrder order, OrderOutcome outcome)
    {
        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood or MatchOrderKind.BuyGood })
        {
            _goodPanel.ShowSlip(order, outcome.Sum);
        }

        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood })
        {
            NexusClashAudio.PlayCue(this, AudioCue.Sale);
        }

        if (outcome is { Succeeded: true, Kind: MatchOrderKind.SellGood or MatchOrderKind.SetSellLine })
        {
            SaleMade?.Invoke();
        }
    }
}
