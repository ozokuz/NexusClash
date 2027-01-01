using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Auctions;

/// <summary>
/// The Auction House in the panel "Contracts and auctions", authored in auction_bar.tscn: the lot under the hammer or the next one, and who owns which Patent. An auction takes no more room than its
/// announcement did, takes no focus and stops nothing, so it never covers what the player is doing on the Map. Only a Patent the player opens adds a line, and one that asks for a Good the Goods to pick from.
/// </summary>
public sealed partial class AuctionBar : VBoxContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _lotText = null!;
    [Export] private Label _timeText = null!;
    [Export] private UiButton _bidButton = null!;
    [Export] private Control _patentRow = null!;
    [Export] private Container _patents = null!;
    [Export] private LicenceRow _licence = null!;
    [Export] private NamingBar _naming = null!;
    [Export] private Texture2D _claimIcon = null!;
    [Export] private PackedScene _patentScene = null!;

    private readonly List<PatentButton> _patentButtons = [];
    private MatchController? _match;
    private MatchView? _before;
    private DefinitionId? _opened;
    private TooltipContent _tooltip = new();

    /// <summary>Raised when the player is outbid, or a rival offers them a licence. The notices say which.</summary>
    public event Action? NewsHeard;

    public string LotText => _lotText.Text;
    public string TimeText => _timeText.Text;
    public UiButton BidButton => _bidButton;
    public LicenceRow Licence => _licence;
    public NamingBar Naming => _naming;

    /// <summary>The Patents somebody owns, in the order they were sold.</summary>
    public IReadOnlyList<PatentButton> PatentButtons => [.. _patentButtons.Where(button => button.Visible)];

    /// <summary>What the player's Side has to order to bid for the lot in <paramref name="match"/>; null while there is none, or its Team leads.</summary>
    public static MatchOrder? BidIn(MatchController match) =>
        match.ControlledSeat is SideId player && !match.HasMatchEnded && match.LastView?.AuctionHouse?.Current is AuctionView auction
            && (auction.Leader is not SideId leader || !match.AreAllies(leader, player))
            ? MatchOrder.Bid(player, auction.Id, auction.NextBid)
            : null;

    public override void _Ready() => UiKit.AddTooltip(_lotText, () => _tooltip);

    /// <summary>Shows the Auction House of <paramref name="view"/>, or nothing in a mode without one.</summary>
    public void Refresh(MatchController match, MatchView view)
    {
        UiKit.SetActive(this, view.AuctionHouse != null);
        MatchView? before = ReferenceEquals(_match, match) ? _before : null;
        _match = match;
        _before = view;
        if (view.AuctionHouse is not AuctionHouseView house || match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Patents is not PatentsRecord rules)
        {
            return;
        }

        ShowLot(match, view, house, rules);
        ShowPatents(match, view, house, rules);
        if (before != null && before.Tick < view.Tick && !match.EffectsSuppressed && match.ControlledSeat is SideId player)
        {
            TellNews(before, house, player);
        }
    }

    /// <summary>Connected to the button that bids.</summary>
    public void OnBidPressed()
    {
        if (_match != null && BidIn(_match) is MatchOrder bid)
        {
            HudOrders.Give(this, _match, bid);
        }
    }

    private void ShowLot(MatchController match, MatchView view, AuctionHouseView house, PatentsRecord rules)
    {
        AuctionView? auction = house.Current;
        UpcomingLotView? next = house.Upcoming.Count > 0 ? house.Upcoming[0] : null;
        DefinitionId? patent = auction != null ? auction.Patent : next?.Patent;
        CardDefinition? card = patent is DefinitionId id ? MatchConfig.FindCard(id) : null;
        _icon.Texture = card?.Icon ?? ((auction?.Kind ?? next?.Kind) == LotKind.Claim ? _claimIcon : null);
        UiKit.SetText(_lotText, auction != null ? AuctionText.Current(auction, match.ControlledSeat) : AuctionText.Next(house.Upcoming));
        UiKit.SetText(_timeText, auction != null ? $"{Mathf.CeilToInt(auction.SecondsLeft)} s" : next is UpcomingLotView lot ? AuctionText.In(lot.SecondsToOpen) : string.Empty);
        bool isWreck = (auction?.Kind ?? next?.Kind) == LotKind.ComingDeposit;
        _tooltip = new TooltipContent
        {
            Title = card?.DisplayName ?? "Auction House",
            Body = $"{(card != null ? $"{card.Describe()}\n" : isWreck ? "Only the buyer and its allies may take from it once it is down. What nobody buys is everybody's.\n" : string.Empty)}Everybody bids in the open. Rivals of the winner share {rules.LosersPerMille / 10}% of what it pays, the rest leaves the match. What you bid is spoken for while you lead.",
        };

        UiKit.SetActive(_bidButton, auction != null && match.ControlledSeat != null);
        if (auction != null)
        {
            _bidButton.Text = $"Bid {Market.CreditsText.Whole(auction.NextBid)}";
            _bidButton.Interactable = BidIn(match) != null && match.ControlledSeat is SideId player && view.SideOf(player)?.Books is SideBooksView books && books.SpendingRoom >= auction.NextBid;
        }
    }

    private void ShowPatents(MatchController match, MatchView view, AuctionHouseView house, PatentsRecord rules)
    {
        UiKit.SetActive(_patentRow, house.Patents.Count > 0);
        for (int i = 0; i < Mathf.Max(house.Patents.Count, _patentButtons.Count); i++)
        {
            if (i == _patentButtons.Count)
            {
                PatentButton added = _patentScene.Instantiate<PatentButton>();
                _patents.AddChild(added);
                _patentButtons.Add(added);
            }

            UiKit.SetActive(_patentButtons[i], i < house.Patents.Count);
            if (i < house.Patents.Count)
            {
                PatentView patent = house.Patents[i];
                bool waits = patent.Offer is LicenceOffer offer && offer.To == match.ControlledSeat;
                _patentButtons[i].ShowPatent(patent, AuctionText.Licence(patent, match.ControlledSeat, rules.LicenceSeconds) + AuctionText.Named(patent, view, match.ControlledSeat, match.Config.Goods), waits || patent.Patent == _opened, () => Open(patent.Patent));
            }
        }

        _licence.Refresh(match, view, rules, house.Patents.FirstOrDefault(patent => patent.Patent == _opened));
        _naming.Refresh(match, view, _opened);
    }

    /// <summary>Opens the line of <paramref name="patent"/> for a player who asked for it.</summary>
    public void ShowPatent(DefinitionId patent)
    {
        if (_opened != patent)
        {
            Open(patent);
        }
    }

    /// <summary>Opens the line of <paramref name="patent"/>, or closes it again.</summary>
    private void Open(DefinitionId patent)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _opened = _opened == patent ? null : patent;
        if (_match is { LastView: MatchView view } match)
        {
            Refresh(match, view);
        }
    }

    private void TellNews(MatchView before, AuctionHouseView house, SideId player)
    {
        if (house.Current is { Leader: SideId leader } auction && leader != player && before.AuctionHouse?.Current is AuctionView earlier && earlier.Id == auction.Id && earlier.Leader == player)
        {
            NewsHeard?.Invoke();
        }

        foreach (PatentView patent in house.Patents)
        {
            if (patent.Offer is LicenceOffer offer && offer.To == player && before.AuctionHouse?.Patents.Any(known => known.Patent == patent.Patent && known.Offer == offer) == false)
            {
                NewsHeard?.Invoke();
            }
        }
    }
}
