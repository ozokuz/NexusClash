using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Auctions;

namespace NexusClash.Ui.Hud;

/// <summary>Auctions in the HUD: the bell when one begins, who won it, and a word when the player is outbid or offered a licence. Shocks get the same word.</summary>
public sealed partial class ArenaHudController
{
    private MatchController? _auctionsOf;

    private void BindAuctionNews(MatchController? match)
    {
        if (_auctionsOf != null)
        {
            _deals.AuctionBar.NewsHeard -= TellOfBidding;
            _deals.Forecast.NewsHeard -= TellOfShock;
            if (IsInstanceValid(_auctionsOf))
            {
                _auctionsOf.AuctionNews -= TellOfAuction;
            }
        }

        _auctionsOf = match;
        if (match != null)
        {
            _deals.AuctionBar.NewsHeard += TellOfBidding;
            _deals.Forecast.NewsHeard += TellOfShock;
            match.AuctionNews += TellOfAuction;
        }
    }

    private void TellOfBidding(string news)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Alert);
        ShowNotice(news);
    }

    private void TellOfShock(string news)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Alert);
        ShowNotice(news);
    }

    private void TellOfAuction(TickEvent news)
    {
        SideId? reader = _auctionsOf!.ControlledSeat;
        switch (news)
        {
            case AuctionOpened opened:
                NexusClashAudio.PlayCue(this, AudioCue.Bell);
                string key = reader == null ? string.Empty : $": {ControlBindings.KeyLabel(ControlBindings.Bid)} bids";
                ShowNotice($"The auction for {AuctionText.Lot(opened.Lot, opened.Patent)} begins{key}");
                break;
            case AuctionClosed sold:
                ShowNotice(AuctionText.Closed(sold, reader, reader is SideId player && !_auctionsOf.AreAllies(sold.Side, player) && !_auctionsOf.IsDefeated(player)));
                break;
        }
    }
}
