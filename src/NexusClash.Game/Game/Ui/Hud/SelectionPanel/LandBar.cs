using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What the Info card adds in a match with Claims, authored in land_bar.tscn. The player's HQ raises Charters and lists what others have for
/// sale, the player's other buildings show their Freight and can be offered at a price, and another Side's building for sale can be bought.
/// </summary>
public sealed partial class LandBar : VBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _charterButton = null!;
    [Export] private Control _priceRow = null!;
    [Export] private UiButton _offerButton = null!;
    [Export] private VBoxContainer _purchases = null!;
    [Export] private PackedScene _purchaseScene = null!;
    /// <summary>How much one press of the buttons beside a price changes it by, in Credits; also the lowest price they reach.</summary>
    [Export] private int _priceStep = 25;

    private readonly FreightPreview _freight = new();
    private readonly List<UiButton> _purchaseButtons = [];
    private ValueList<OfferView> _listed = [];
    private BuildingView? _building;
    private MatchController? _match;
    private int _price;

    /// <summary>The most a rival may pay for the building, in whole steps; a partner may pay more, but the bar offers to everybody.</summary>
    private int _mostPrice = int.MaxValue;

    public bool IsShown => Visible;
    public string StatusText => _statusLabel.Visible ? _statusLabel.Text : string.Empty;
    public UiButton CharterButton => _charterButton;
    public UiButton OfferButton => _offerButton;

    /// <summary>A button for each building that can be bought from here.</summary>
    public IReadOnlyList<UiButton> PurchaseButtons => _purchaseButtons;

    /// <summary>The price the offer button would ask.</summary>
    public int Price => _price;

    /// <summary>Shows what can be done about <paramref name="building"/> in <paramref name="match"/>, or hides the bar when that is nothing.</summary>
    public void Refresh(BuildingView building, MatchController? match)
    {
        if (match is not { LastView: { Land: LandView land } view, Definitions: MatchDefinitions definitions, ControlledSide: SideId side }
            || building.IsRemembered && !land.ForSale.Any(offer => offer.Building == building.Id))
        {
            Clear();
            return;
        }

        bool isNew = _building?.Id != building.Id;
        _building = building;
        _match = match;
        BuildingRecord record = definitions.GetBuilding(building.Definition);
        bool mine = building.Side == side;
        bool isWorking = building.IsUnderConstruction == false && building.IsDeconstructing != true;
        OfferView? offer = land.ForSale.FirstOrDefault(each => each.Building == building.Id);
        bool sellable = mine && isWorking && record.NeedsClaim;
        if (sellable && isNew)
        {
            _price = offer?.Price ?? OpeningPrice(record, view.Market);
        }

        _mostPrice = definitions.ModeOrDefault(match.Config.Mode).Economy is EconomyRecord economy && BuildingWorth.Of(definitions, economy, record, building.Upgrade != null) is Credits most
            ? Math.Max(_priceStep, (int)(most.Whole / _priceStep) * _priceStep) : int.MaxValue;
        _price = Math.Min(_price, _mostPrice);

        // A Branch raises no Charter and buys nothing: its owner does.
        bool isBranch = match.OwnerOf(side) != side;
        ShowCharter(mine && !isBranch && isWorking && record.IsHq, view.SideOf(side)?.Land, definitions.ModeOrDefault(match.Config.Mode).Economy?.Land);
        string status = _charterButton.Visible ? CharterCost(view, definitions.ModeOrDefault(match.Config.Mode), side, view.SideOf(side)!.Land!)
            : sellable ? _freight.TextAt(match, building) : string.Empty;
        UiKit.SetText(_statusLabel, status);
        UiKit.SetActive(_statusLabel, status.Length > 0);

        UiKit.SetActive(_priceRow, sellable);
        _offerButton.Text = offer?.Price == _price ? $"Take off sale ({_price})" : $"Offer for {_price}";
        _offerButton.ThemeTypeVariation = offer != null ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;

        ShowPurchases(land.ForSale.Where(each => !isBranch && match.OwnerOf(each.Side) != side && (each.Building == building.Id || (mine && record.IsHq))), view.SideOf(side)?.Books);
        UiKit.SetActive(this, _charterButton.Visible || _statusLabel.Visible || sellable || _purchaseButtons.Count > 0);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Charter button.</summary>
    public void OnCharterPressed()
    {
        if (_match is MatchController match)
        {
            Give(MatchOrder.RaiseCharter(match.LocalSide));
        }
    }

    /// <summary>Connected to the offer button: asks the price shown, or takes the building off sale when it is asked already.</summary>
    public void OnOfferPressed()
    {
        if (_building is not BuildingView building || _match?.LastView?.Land is not LandView land)
        {
            return;
        }

        bool isAsked = land.ForSale.Any(offer => offer.Building == building.Id && offer.Price == _price);
        Give(MatchOrder.OfferBuilding(building.Side, building.Id, isAsked ? 0 : _price));
    }

    /// <summary>Connected to the button before the price.</summary>
    public void OnLowerPressed() => ChangePrice(-_priceStep);

    /// <summary>Connected to the button after the price.</summary>
    public void OnRaisePressed() => ChangePrice(_priceStep);

    private void ChangePrice(int by)
    {
        _price = Math.Clamp(_price + by, _priceStep, _mostPrice);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_building is BuildingView building)
        {
            Refresh(building, _match);
        }
    }

    private void ShowCharter(bool canRaise, SideLandView? own, LandRecord? rules)
    {
        bool isShown = canRaise && own != null && rules != null;
        UiKit.SetActive(_charterButton, isShown);
        if (!isShown)
        {
            return;
        }

        bool isLeft = own!.Charters < rules!.Charters.Count;
        _charterButton.Interactable = isLeft;
        _charterButton.Text = isLeft ? $"Raise Charter (+{rules.ClaimsPerCharter} Claims)" : "Every Charter raised";
    }

    /// <summary>"Next Charter: 200 Credits, 40 Wood and 40 Ore"; empty when none is left.</summary>
    private string CharterCost(MatchView view, MatchModeRecord mode, SideId side, SideLandView own)
    {
        ValueList<CharterRecord> all = mode.Economy!.Land!.Charters;
        if (own.Charters >= all.Count)
        {
            return string.Empty;
        }

        int perMille = SideCards.CostPerMilleOf(view, mode, side, LoweredCost.Charters);
        CharterRecord next = all[own.Charters].At(perMille);
        string change = perMille > 1000 ? ", dearer for now" : perMille < 1000 ? ", cheaper for now" : string.Empty;
        return $"Next Charter: {next.Credits} Credits, {_match!.Config.Goods.FormatMissing(next.Goods, default)}{change}";
    }

    private void ShowPurchases(IEnumerable<OfferView> offers, SideBooksView? books)
    {
        ValueList<OfferView> now = [.. offers];
        if (now != _listed)
        {
            foreach (UiButton old in _purchaseButtons)
            {
                _purchases.RemoveChild(old);
                old.QueueFree();
            }

            _purchaseButtons.Clear();
            _listed = now;
            foreach (OfferView offer in now)
            {
                UiButton button = _purchaseScene.Instantiate<UiButton>();
                _purchases.AddChild(button);
                button.Text = $"Buy {SideNames.Of(offer.Side)}'s {MatchConfig.DisplayNameOf(offer.Definition, _match!.Config)} for {offer.Price}";
                button.Pressed += () => Give(MatchOrder.BuyBuilding(_match!.LocalSide, offer.Building, offer.Price));
                _purchaseButtons.Add(button);
            }
        }

        for (int i = 0; i < now.Count; i++)
        {
            _purchaseButtons[i].Interactable = books != null && books.SpendingRoom >= Credits.Of(now[i].Price);
        }
    }

    /// <summary>What the building's Goods would cost at the Exchange now, rounded to a step.</summary>
    private int OpeningPrice(BuildingRecord record, MarketView? market)
    {
        long hundredths = market?.Goods.Sum(good => good.Price.Hundredths * record.Cost[good.Good]) ?? 0;
        return Math.Max(1, (int)Math.Round(hundredths / 100.0 / _priceStep)) * _priceStep;
    }

    private void Give(MatchOrder order) => HudOrders.Give(this, _match, order);
}
