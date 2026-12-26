using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Research;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>
/// Where the player makes offers, authored in trade_panel.tscn: the other Sides, what is known of the picked one and whether its offers are heard, an offer to put together, and below it all
/// that is open or runs. A Spectator picks a Side instead, and reads what it has going. It stands where the selection panel does, so one closes the other.
/// </summary>
public sealed partial class TradePanel : PanelContainer
{
    private const float LeastHeight = 160f;

    [Export] private ScrollContainer _scroll = null!;
    [Export] private Control _content = null!;
    [Export] private Container _partnersRoot = null!;
    [Export] private PackedScene _partnerScene = null!;
    [Export] private Label _about = null!;
    [Export] private UiButton _muteButton = null!;
    [Export] private TradeItemRow _gives = null!;
    [Export] private TradeItemRow _asks = null!;
    [Export] private Label _timesLabel = null!;
    [Export] private UiButton _riskButton = null!;
    [Export] private UiButton _promiseButton = null!;
    [Export] private UiButton _portButton = null!;
    [Export] private Label _plan = null!;
    [Export] private UiButton _offerButton = null!;
    [Export] private Container _rowsRoot = null!;

    /// <summary>What only a player needs, who makes offers.</summary>
    [Export] private Control[] _makers = [];
    [Export] private PackedScene _rowScene = null!;

    private readonly List<UiButton> _partners = [];
    private readonly List<TradeDealRow> _rows = [];
    private MatchController? _match;
    private SideId? _partner;
    private OfferRisk _risk = OfferRisk.Sender;
    private int _times = 1;
    private bool _isPromise;
    private bool _isAtPort;
    private bool _isOpen;
    private SideId[] _tabs = [];

    /// <summary>Raised when the player opens it.</summary>
    public event Action? Opened;

    public bool IsOpen => _isOpen;
    public TradeItemRow Gives => _gives;
    public TradeItemRow Asks => _asks;
    public UiButton OfferButton => _offerButton;
    public UiButton MuteButton => _muteButton;
    public UiButton PromiseButton => _promiseButton;
    public string PlanText => _plan.Text;
    public string AboutText => _about.Text;
    public IReadOnlyList<UiButton> Tabs => [.. _partners.Where(tab => tab.Visible)];
    public IReadOnlyList<TradeDealRow> Rows => [.. _rows.Where(row => row.Visible)];

    /// <summary>How high it may be at most, before it scrolls.</summary>
    public float Room { get; set; } = 392f;

    private SideId? Side => _match != null && IsInstanceValid(_match) ? _match.ControlledSeat : null;

    /// <summary>The Side a Spectator reads; null for a player.</summary>
    private SideId? Watched => Side == null && _match != null && IsInstanceValid(_match) && _match.IsSpectating ? Readable.Contains(_partner ?? SideId.Neutral) ? _partner : Readable.FirstOrDefault() : null;

    /// <summary>The Sides whose offers a Spectator may read now.</summary>
    private SideId[] Readable => [.. _match!.LastView?.Sides.Where(side => side.Offers is { Partners.Count: > 0 }).Select(side => side.Side) ?? []];

    /// <summary>What the player has going with others, or the Side a Spectator reads; null where nobody trades.</summary>
    public OffersView? Offers => (Side ?? Watched) is SideId side ? _match!.LastView?.SideOf(side)?.Offers : null;

    private PartnerView? Partner => Offers?.Partners.FirstOrDefault(partner => partner.Side == _partner);

    public override void _Ready()
    {
        _gives.Changed += Refresh;
        _asks.Changed += Refresh;
        UiKit.AddTooltip(_riskButton, new TooltipContent
        {
            Title = "Who bears a loss",
            Body = "Carts can be raided on the way. Click to say who bears that: whoever sends the Goods, and sends them again, or whoever was to get them. The other reads it before it says yes.",
        });
        UiKit.AddTooltip(_promiseButton, () => new TooltipContent
        {
            Title = "Promise it before the Storm",
            Body = $"You get {Offers?.AdvancePercent ?? 0}% of what you ask for at once, and needn't have your Goods yet. They have to be there before the next Storm breaks. If they aren't, that Side pays you nothing in advance until you have kept as many deals with it as you broke.",
            Warning = Partner is { Distrusts: true } ? "It pays you nothing in advance: you broke your word" : null,
        });
        UiKit.AddTooltip(_portButton, new TooltipContent
        {
            Title = "Meet at a free port",
            Body = "Carts of both drive to the port of a third Side, where nobody can rob them. Part of the Goods stays there. Without this, one of you drives to the other's Market Post.",
        });
        UiKit.AddTooltip(_muteButton, () => Partner is { IsMuted: true }
            ? new TooltipContent { Title = "Hear its offers again", Body = "It can make you offers again." }
            : new TooltipContent { Title = "Take no offers from it", Body = "It can't make you any offers. Yours still reach it, and deals that run go on." });
    }

    public void Bind(MatchController? match)
    {
        (_match, _partner, _isOpen, _times, _isPromise, _isAtPort) = (match, null, false, 1, false, false);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    public void Toggle()
    {
        _isOpen = !_isOpen;
        Refresh();
        if (_isOpen)
        {
            Opened?.Invoke();
        }
    }

    public void Close()
    {
        _isOpen = false;
        Refresh();
    }

    /// <summary>Opens it with <paramref name="partner"/> picked.</summary>
    public void OpenFor(SideId partner)
    {
        _partner = partner;
        if (!_isOpen)
        {
            Toggle();
        }
    }

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        OffersView? offers = Offers;
        bool isShown = _isOpen && offers is { Partners.Count: > 0 };
        UiKit.SetActive(this, isShown);
        if (!isShown || _match!.Config.Offers is not OffersDefinition rules)
        {
            return;
        }

        SideId? watched = Watched;
        foreach (Control maker in _makers)
        {
            UiKit.SetActive(maker, watched == null);
        }

        if (watched is SideId read)
        {
            _partner = read;
            ShowTabs(Readable);
            UiKit.SetText(_about, offers!.Open.Count + offers.Deals.Count + offers.Lodgings.Count == 0 ? $"{SideNames.Of(read)} has no offers or deals now" : $"Offers and deals of {SideNames.Of(read)}");
            _about.ThemeTypeVariation = UiTextStyle.SmallMuted.Variation;
        }
        else
        {
            ShowMaker(offers!, rules);
        }

        ShowRows(offers!, Side ?? watched!.Value, isReadOnly: watched != null);
        float frame = GetCombinedMinimumSize().Y - _scroll.CustomMinimumSize.Y;
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Clamp(_content.GetCombinedMinimumSize().Y, watched == null ? LeastHeight : 0f, Mathf.Max(LeastHeight, Room - frame)));
        Size = Size with { Y = 0f };
    }

    private void ShowMaker(OffersView offers, OffersDefinition rules)
    {
        _partner = Partner == null ? offers.Partners[0].Side : _partner;
        ShowTabs([.. offers.Partners.Select(partner => partner.Side)]);
        PartnerView partner = Partner!;
        UiKit.SetText(_about, OffersText.Of(partner));
        _about.ThemeTypeVariation = (partner.HasRobbed ? UiTextStyle.SmallBoldBad : UiTextStyle.SmallMuted).Variation;
        _muteButton.Text = partner.IsMuted ? "Hear it" : "Mute";
        _muteButton.ThemeTypeVariation = partner.IsMuted ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;

        bool hasPlaces = _match!.LastView!.Weather is { Phase: WeatherPhase.Omen };
        MapEventView? asker = OffersText.AskerOf(_match);
        MatchGoods goods = _match.Config.Goods;
        SideView? own = _match.ControlledSide is SideId side ? _match.LastView.SideOf(side) : null;
        _gives.Bind(goods, [.. goods.ButPapers, .. MatchGoods.PapersIn(own?.Goods ?? [])], hasPlaces, rules.MostGoods, asker);
        _asks.Bind(goods, [.. goods.ButPapers, .. PapersToAskFor(own, partner.Side)], hasPlaces, rules.MostGoods, asker);
        OfferTerms terms = Terms(partner.Side);
        UiKit.SetText(_timesLabel, terms.Times == 1 ? "Once" : $"{terms.Times} times");
        _riskButton.Text = _risk == OfferRisk.Sender ? "Loss: whoever sends" : "Loss: whoever gets";
        UiKit.SetActive(_promiseButton, offers.AdvancePercent > 0);
        _promiseButton.Text = "Half now, the Goods before the Storm";
        _promiseButton.ThemeTypeVariation = _isPromise ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        _promiseButton.Interactable = !partner.Distrusts;
        UiKit.SetActive(_portButton, partner is { CommonPort: not null, Port: null });
        _portButton.Text = partner.CommonPort is SideId host ? $"Meet at {SideNames.Of(host)}'s port" : string.Empty;
        _portButton.ThemeTypeVariation = terms.Port != null ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        _portButton.Interactable = !terms.IsPromise;
        UiKit.SetText(_plan, PlanOf(terms, partner, offers));
        _offerButton.Interactable = terms.Gives.Count + terms.Asks.Count > 0;
        _offerButton.Text = $"Offer it to {SideNames.Of(partner.Side)}";
    }

    /// <summary>The papers that would teach the player something, on what <paramref name="partner"/> is known to know.</summary>
    private IEnumerable<DefinitionId> PapersToAskFor(SideView? own, SideId partner)
    {
        if (own?.Research?.Notes is not ResearchNotesView notes || _match!.LastView!.SideOf(partner)?.Research is not ResearchView theirs || _match.TreeOf(own.Side) is not ResearchTree tree)
        {
            return [];
        }

        TechnologySet known = theirs.Seen.Or(theirs.Heard).Or(theirs.Notes?.Known ?? default);
        return ResearchText.Numbers(notes.Readable.And(known)).Select(number => MatchDefinitions.PaperOn(tree[number].Id));
    }

    /// <summary>Connected in trade_panel.tscn, bound to -1 and 1.</summary>
    public void OnTimesPressed(int by)
    {
        _times = Mathf.Clamp(_times + by, 1, _match?.Config.Offers?.MostTimes ?? 1);
        Refresh();
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnRiskPressed()
    {
        _risk = _risk == OfferRisk.Sender ? OfferRisk.Receiver : OfferRisk.Sender;
        Refresh();
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnPromisePressed()
    {
        _isPromise = !_isPromise;
        Refresh();
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnPortPressed()
    {
        _isAtPort = !_isAtPort;
        Refresh();
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnMutePressed()
    {
        if (Side is SideId side && Partner is PartnerView partner)
        {
            HudOrders.Give(this, _match, MatchOrder.MuteOffers(side, partner.Side, !partner.IsMuted));
        }
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnOfferPressed()
    {
        if (Side is SideId side && Partner is PartnerView partner)
        {
            HudOrders.Give(this, _match, MatchOrder.MakeOffer(side, Terms(partner.Side)));
        }
    }

    /// <summary>Connected in trade_panel.tscn.</summary>
    public void OnClosePressed() => Close();

    /// <summary>What is put together. Places and help are given once and a promise is for one time, so then the count doesn't matter.</summary>
    private OfferTerms Terms(SideId to)
    {
        ValueList<OfferItem> gives = _gives.Items;
        ValueList<OfferItem> asks = _asks.Items;
        bool isTrade = OfferTerms.GoodOf(gives) != null && OfferTerms.GoodOf(asks) != null;
        bool hasPlaces = OfferTerms.PlacesIn(gives) + OfferTerms.PlacesIn(asks) > 0;
        bool isPromise = _isPromise && Offers is { AdvancePercent: > 0 } && Partner is { Distrusts: false } && isTrade;
        return new OfferTerms(to, gives, asks, isPromise || hasPlaces || IsHelp(gives, asks) ? 1 : _times, _risk) { IsPromise = isPromise, Port = _isAtPort && isTrade && !isPromise && !hasPlaces && Partner is { Port: null } ? Partner.CommonPort : null };
    }

    private static bool IsHelp(ValueList<OfferItem> gives, ValueList<OfferItem> asks) => (OfferTerms.HelpIn(gives) ?? OfferTerms.HelpIn(asks)) != null;

    private string PlanOf(OfferTerms terms, PartnerView partner, OffersView offers)
    {
        SideId side = Side!.Value;
        return terms.Gives.Count + terms.Asks.Count == 0 ? "Pick what you give and what you want for it"
            : OffersText.Drives(terms, offers.DriverOf(side, terms), side, partner.Side, terms.IsPromise ? null : terms.Port ?? partner.Port) is { Length: > 0 } drives ? $"{drives}. It has {_match!.Config.Offers!.AnswerSeconds} seconds to answer"
            : IsHelp(terms.Gives, terms.Asks) ? OffersText.Promise(_match!)
            : "The places are kept from the yes on, until the Storm is over";
    }

    private void ShowTabs(SideId[] sides)
    {
        while (_partners.Count < sides.Length)
        {
            UiButton added = _partnerScene.Instantiate<UiButton>();
            int index = _partners.Count;
            _partnersRoot.AddChild(added);
            added.Pressed += () => Pick(index);
            _partners.Add(added);
        }

        _tabs = sides;
        for (int i = 0; i < _partners.Count; i++)
        {
            UiKit.SetActive(_partners[i], i < sides.Length);
            if (i < sides.Length)
            {
                SideId side = sides[i];
                _partners[i].Text = SideNames.Of(side);
                _partners[i].Label.SelfModulate = side == _partner ? Colors.White : ColourOf(side);
                _partners[i].ThemeTypeVariation = side == _partner ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            }
        }
    }

    private void Pick(int index)
    {
        _partner = index < _tabs.Length ? _tabs[index] : _partner;
        Refresh();
    }

    private void ShowRows(OffersView offers, SideId side, bool isReadOnly)
    {
        SideId? watched = isReadOnly ? side : null;
        string Action(string action) => isReadOnly ? string.Empty : action;
        MatchGoods goods = _match!.Config.Goods;
        int count = 0;
        foreach (OfferCardView card in offers.Open.Where(card => card.From == side))
        {
            RowAt(count++).ShowRow(
                ColourOf(card.Terms.To), $"Offered {SideNames.Of(card.Terms.To)}: {OffersText.Of(card.Terms.Gives, goods, view: _match.LastView)} for {OffersText.Of(card.Terms.Asks, goods, view: _match.LastView)}{(card.Terms.Times > 1 ? $", {card.Terms.Times} times" : string.Empty)}",
                $"Waits for an answer, {ShockText.Clock(card.SecondsLeft)}", Action("Take back"), () => Give(MatchOrder.WithdrawOffer(side, card.Id)));
        }

        foreach (DealView deal in offers.Deals)
        {
            RowAt(count++).ShowRow(
                ColourOf(deal.Other), $"{SideNames.Of(deal.Other)}: {(deal.IsDriver || deal.Fetches == null ? OffersText.Short(deal.Brings, deal.Fetches, deal.Times, goods) : OffersText.Short(deal.Fetches.Value, deal.Brings, deal.Times, goods))}",
                OffersText.State(deal, goods, watched), Action(deal.CanCallOff ? "Call off" : string.Empty), () => Give(MatchOrder.EndDeal(side, deal.Id)));
        }

        foreach (LodgingView lodging in offers.Lodgings)
        {
            RowAt(count++).ShowRow(
                ColourOf(lodging.Other), $"{(lodging.IsHost ? "Guests" : "Shelter")}: {SideNames.Of(lodging.Other)}", OffersText.Of(lodging, watched), Action(lodging.CanCallOff ? "Call off" : string.Empty), () => Give(MatchOrder.EndDeal(side, lodging.Id)));
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            UiKit.SetActive(_rows[i], i < count);
        }

        UiKit.SetActive(_rowsRoot, count > 0);
    }

    private TradeDealRow RowAt(int index)
    {
        while (_rows.Count <= index)
        {
            TradeDealRow added = _rowScene.Instantiate<TradeDealRow>();
            _rowsRoot.AddChild(added);
            _rows.Add(added);
        }

        return _rows[index];
    }

    private static Color ColourOf(SideId side) => SidePaletteResource.Default.Of(side).Colour;

    private void Give(MatchOrder order) => HudOrders.Give(this, _match, order);
}
