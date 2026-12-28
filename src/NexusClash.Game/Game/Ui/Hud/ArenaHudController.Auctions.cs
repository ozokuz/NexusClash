using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Auctions;

namespace NexusClash.Ui.Hud;

/// <summary>Auctions in the HUD: the gavel when one begins, who won it, and a sound when the player is outbid or offered a licence, and for shocks. What goes on stands in the notices.</summary>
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

    private void TellOfBidding() => NexusClashAudio.PlayCue(this, AudioCue.Outbid);

    private void TellOfShock() => NexusClashAudio.PlayCue(this, AudioCue.Forecast);

    private void TellOfAuction(TickEvent news)
    {
        SideId? reader = _auctionsOf!.ControlledSeat;
        switch (news)
        {
            case AuctionOpened:
                NexusClashAudio.PlayCue(this, AudioCue.Gavel);
                break;
            case AuctionClosed sold:
                NexusClashAudio.PlayCue(this, AudioCue.Gavel);
                ShowNotice(AuctionText.Closed(sold, reader, reader is SideId player && !_auctionsOf.AreAllies(sold.Side, player) && !_auctionsOf.IsDefeated(player)));
                break;
        }
    }
}
