using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Auctions;

/// <summary>
/// The Patent the player opened, authored in licence_row.tscn: whose it is, and what the player can do about a licence. An owner picks a rival and a price and offers it,
/// the rival takes it, and either ends it. One name and two buttons are enough for all of that, as a Patent is in one of these states at a time.
/// </summary>
public sealed partial class LicenceRow : HBoxContainer
{
    private const int PriceStep = 10;

    [Export] private Label _text = null!;
    [Export] private Control _offer = null!;
    [Export] private UiButton _rivalButton = null!;
    [Export] private Label _priceText = null!;
    [Export] private UiButton _actButton = null!;
    [Export] private UiButton _endButton = null!;

    private MatchController? _match;
    private PatentView? _patent;
    private SideId[] _rivals = [];
    private SideId? _rival;
    private int _most;
    private int _price;

    public string Text => _text.Text;
    public UiButton RivalButton => _rivalButton;
    public UiButton ActButton => _actButton;
    public UiButton EndButton => _endButton;

    /// <summary>What the next offer asks for each time, in Credits.</summary>
    public int Price => _price;

    /// <summary>Shows <paramref name="patent"/>, or nothing for null.</summary>
    public void Refresh(MatchController match, MatchView view, PatentsRecord rules, PatentView? patent)
    {
        UiKit.SetActive(this, patent != null);
        _match = match;
        if (patent?.Patent != _patent?.Patent)
        {
            _most = rules.MostLicenceCredits;
            _price = _most / 2 / PriceStep * PriceStep;
        }

        _patent = patent;
        if (patent == null)
        {
            return;
        }

        SideId? reader = match.HasMatchEnded ? null : match.ControlledSeat;
        _rivals = reader is SideId player ? [.. view.Sides.Where(side => IsRival(match, side, player)).Select(side => side.Side)] : [];
        _rival = _rival is SideId picked && _rivals.Contains(picked) ? picked : _rivals.Length > 0 ? _rivals[0] : null;
        UiKit.SetText(_text, $"{MatchConfig.GetCardDisplayName(patent.Patent)}: {AuctionText.Licence(patent, match.ControlledSeat, rules.LicenceSeconds)}{AuctionText.Named(patent, view, match.ControlledSeat, match.Config.Goods)}");

        bool isOwner = reader == patent.Owner;
        bool canOffer = isOwner && patent.Licensee == null && _rival != null;
        bool canTake = reader != null && patent.Offer?.To == reader;
        bool isOffered = canOffer && patent.Offer is LicenceOffer offer && offer.To == _rival && offer.Each == Credits.Of(_price);
        UiKit.SetActive(_offer, canOffer);
        if (_rival is SideId rival)
        {
            _rivalButton.Text = SideNames.Of(rival);
            _rivalButton.Interactable = _rivals.Length > 1;
        }

        UiKit.SetText(_priceText, _price.ToString(System.Globalization.CultureInfo.InvariantCulture));
        UiKit.SetActive(_actButton, canOffer || canTake);
        _actButton.Text = canTake ? "Take" : isOffered ? "Offered" : "Offer";
        _actButton.Interactable = canTake ? view.SideOf(reader!.Value)?.Books is SideBooksView books && books.SpendingRoom >= patent.Offer!.Value.Each : !isOffered;
        UiKit.SetActive(_endButton, reader != null && (isOwner || canTake || patent.Licensee == reader) && (patent.Offer != null || (patent.Licensee != null && !patent.IsLicenceEnding)));
        _endButton.Text = patent.Licensee != null ? "End" : isOwner ? "Take back" : "No";
    }

    /// <summary>Connected to the button with the rival's name: picks the next one.</summary>
    public void OnRivalPressed()
    {
        _rival = _rivals[(System.Array.IndexOf(_rivals, _rival!.Value) + 1) % _rivals.Length];
        RefreshAgain();
    }

    /// <summary>Connected to the button that asks for less.</summary>
    public void OnLessPressed() => AskFor(_price - PriceStep);

    /// <summary>Connected to the button that asks for more.</summary>
    public void OnMorePressed() => AskFor(_price + PriceStep);

    /// <summary>Connected to the button that offers the licence or takes the one offered.</summary>
    public void OnActPressed()
    {
        if (_match?.ControlledSeat is not SideId player || _patent is not PatentView patent)
        {
            return;
        }

        if (patent.Offer is LicenceOffer offer && offer.To == player)
        {
            HudOrders.Give(this, _match, MatchOrder.TakeLicence(player, patent.Patent, offer.Each));
        }
        else if (_rival is SideId rival)
        {
            HudOrders.Give(this, _match, MatchOrder.OfferLicence(player, patent.Patent, rival, Credits.Of(_price)));
        }
    }

    /// <summary>Connected to the button that ends a licence or an offer.</summary>
    public void OnEndPressed()
    {
        if (_match?.ControlledSeat is SideId player && _patent is PatentView patent)
        {
            HudOrders.Give(this, _match, MatchOrder.EndLicence(player, patent.Patent));
        }
    }

    private void AskFor(int price)
    {
        _price = Mathf.Clamp(price, PriceStep, Mathf.Max(PriceStep, _most));
        RefreshAgain();
    }

    private void RefreshAgain()
    {
        if (_match is { LastView: MatchView view } match && match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Patents is PatentsRecord rules)
        {
            Refresh(match, view, rules, _patent);
        }
    }

    private static bool IsRival(MatchController match, SideView side, SideId player) =>
        !side.IsDefeated && side.Owner == null && !match.AreAllies(side.Side, player);
}
