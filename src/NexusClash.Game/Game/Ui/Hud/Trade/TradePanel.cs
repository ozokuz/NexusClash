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
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>
/// Where the player makes offers, authored in trade_panel.tscn: the other Sides, what is known of the picked one and whether its offers are heard, an offer to put together, and below it all
/// that is open or runs. It stands where the selection panel does, so one closes the other.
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
    [Export] private Label _plan = null!;
    [Export] private UiButton _offerButton = null!;
    [Export] private Container _rowsRoot = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly List<UiButton> _partners = [];
    private readonly List<TradeDealRow> _rows = [];
    private MatchController? _match;
    private SideId? _partner;
    private OfferRisk _risk = OfferRisk.Sender;
    private int _times = 1;
    private bool _isOpen;

    /// <summary>Raised when the player opens it.</summary>
    public event Action? Opened;

    public bool IsOpen => _isOpen;
    public TradeItemRow Gives => _gives;
    public TradeItemRow Asks => _asks;
    public UiButton OfferButton => _offerButton;
    public UiButton MuteButton => _muteButton;
    public string PlanText => _plan.Text;
    public string AboutText => _about.Text;
    public IReadOnlyList<TradeDealRow> Rows => [.. _rows.Where(row => row.Visible)];

    /// <summary>How high it may be at most, before it scrolls.</summary>
    public float Room { get; set; } = 392f;

    private SideId? Side => _match != null && IsInstanceValid(_match) ? _match.ControlledSeat : null;

    /// <summary>What the player has going with others; null where nobody trades, and for a Spectator.</summary>
    public OffersView? Offers => Side is SideId side ? _match!.LastView?.SideOf(side)?.Offers : null;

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
        UiKit.AddTooltip(_muteButton, () => Partner is { IsMuted: true }
            ? new TooltipContent { Title = "Hear its offers again", Body = "It can make you offers again." }
            : new TooltipContent { Title = "Take no offers from it", Body = "It can't make you any offers. Yours still reach it, and deals that run go on." });
    }

    public void Bind(MatchController? match)
    {
        (_match, _partner, _isOpen, _times) = (match, null, false, 1);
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

        _partner = Partner == null ? offers!.Partners[0].Side : _partner;
        ShowPartners(offers!);
        PartnerView partner = Partner!;
        UiKit.SetText(_about, OffersText.Of(partner));
        _about.ThemeTypeVariation = (partner.HasRobbed ? UiTextStyle.SmallBoldBad : UiTextStyle.SmallMuted).Variation;
        _muteButton.Text = partner.IsMuted ? "Hear it" : "Mute";
        _muteButton.ThemeTypeVariation = partner.IsMuted ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;

        bool hasPlaces = _match.LastView!.Weather is { Phase: WeatherPhase.Omen };
        _gives.Bind(_match.Config.Goods, hasPlaces, rules.MostGoods);
        _asks.Bind(_match.Config.Goods, hasPlaces, rules.MostGoods);
        OfferTerms terms = Terms(partner.Side);
        UiKit.SetText(_timesLabel, terms.Times == 1 ? "Once" : $"{terms.Times} times");
        _riskButton.Text = _risk == OfferRisk.Sender ? "Loss: whoever sends" : "Loss: whoever gets";
        UiKit.SetText(_plan, PlanOf(terms, partner));
        _offerButton.Interactable = terms.Gives.Count + terms.Asks.Count > 0;
        _offerButton.Text = $"Offer it to {SideNames.Of(partner.Side)}";
        ShowRows(offers!);

        float frame = GetCombinedMinimumSize().Y - _scroll.CustomMinimumSize.Y;
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Clamp(_content.GetCombinedMinimumSize().Y, LeastHeight, Mathf.Max(LeastHeight, Room - frame)));
        Size = Size with { Y = 0f };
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

    /// <summary>What is put together. Places are given once, so then the count doesn't matter.</summary>
    private OfferTerms Terms(SideId to)
    {
        ValueList<OfferItem> gives = _gives.Items;
        ValueList<OfferItem> asks = _asks.Items;
        return new OfferTerms(to, gives, asks, OfferTerms.PlacesIn(gives) + OfferTerms.PlacesIn(asks) > 0 ? 1 : _times, _risk);
    }

    private string PlanOf(OfferTerms terms, PartnerView partner)
    {
        bool isTrade = OfferTerms.GoodOf(terms.Gives) != null && OfferTerms.GoodOf(terms.Asks) != null;
        SideId side = Side!.Value;
        SideId? driver = !isTrade ? (OfferTerms.GoodOf(terms.Gives) != null ? side : partner.Side)
            : partner.HasMarketPost ? side
            : HasPost(side) ? partner.Side : null;
        return terms.Gives.Count + terms.Asks.Count == 0 ? "Pick what you give and what you want for it"
            : OffersText.Drives(terms, driver, side, partner.Side) is { Length: > 0 } drives ? $"{drives}. It has {_match!.Config.Offers!.AnswerSeconds} seconds to answer"
            : "The places are kept from the yes on, until the Storm is over";
    }

    private bool HasPost(SideId side)
    {
        foreach (BuildingView building in _match!.LastView!.Buildings)
        {
            if (building.Side == side && building.IsUnderConstruction != true && _match.Config.Buildings.Find(building.Definition) is { IsMarketPost: true })
            {
                return true;
            }
        }

        return false;
    }

    private void ShowPartners(OffersView offers)
    {
        while (_partners.Count < offers.Partners.Count)
        {
            UiButton added = _partnerScene.Instantiate<UiButton>();
            int index = _partners.Count;
            _partnersRoot.AddChild(added);
            added.Pressed += () => Pick(index);
            _partners.Add(added);
        }

        for (int i = 0; i < _partners.Count; i++)
        {
            UiKit.SetActive(_partners[i], i < offers.Partners.Count);
            if (i < offers.Partners.Count)
            {
                SideId side = offers.Partners[i].Side;
                _partners[i].Text = SideNames.Of(side);
                _partners[i].Label.SelfModulate = side == _partner ? Colors.White : ColourOf(side);
                _partners[i].ThemeTypeVariation = side == _partner ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            }
        }
    }

    private void Pick(int index)
    {
        _partner = Offers is OffersView offers && index < offers.Partners.Count ? offers.Partners[index].Side : _partner;
        Refresh();
    }

    private void ShowRows(OffersView offers)
    {
        SideId side = Side!.Value;
        MatchGoods goods = _match!.Config.Goods;
        int count = 0;
        foreach (OfferCardView card in offers.Open.Where(card => card.From == side))
        {
            RowAt(count++).ShowRow(
                ColourOf(card.Terms.To), $"Offered {SideNames.Of(card.Terms.To)}: {OffersText.Of(card.Terms.Gives, goods)} for {OffersText.Of(card.Terms.Asks, goods)}{(card.Terms.Times > 1 ? $", {card.Terms.Times} times" : string.Empty)}",
                $"Waits for an answer, {ShockText.Clock(card.SecondsLeft)}", "Take back", () => Give(MatchOrder.WithdrawOffer(side, card.Id)));
        }

        foreach (DealView deal in offers.Deals)
        {
            RowAt(count++).ShowRow(
                ColourOf(deal.Other), $"{SideNames.Of(deal.Other)}: {(deal.IsDriver || deal.Fetches == null ? OffersText.Short(deal.Brings, deal.Fetches, deal.Times, goods) : OffersText.Short(deal.Fetches.Value, deal.Brings, deal.Times, goods))}",
                OffersText.State(deal, goods), deal.End == null ? "Call off" : string.Empty, () => Give(MatchOrder.EndDeal(side, deal.Id)));
        }

        foreach (LodgingView lodging in offers.Lodgings)
        {
            RowAt(count++).ShowRow(ColourOf(lodging.Other), $"{(lodging.IsHost ? "Guests" : "Shelter")}: {SideNames.Of(lodging.Other)}", OffersText.Of(lodging), "Call off", () => Give(MatchOrder.EndDeal(side, lodging.Id)));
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
