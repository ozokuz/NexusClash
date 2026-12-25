using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>Buying and selling Shares from the rivals panel, and sending a partner Credits.</summary>
public sealed partial class RivalsPanelView
{
    /// <summary>
    /// How much dearer than the price shown a Share may have become when the Order arrives, and how much cheaper one that is sold, in thousandths. It has to be less than what a Share
    /// costs more once another is sold, so that nobody pays for a rival being quicker.
    /// </summary>
    [Export] private int _priceRoomPerMille;

    private static ShareRecord? SharesOf(MatchController match) => match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Shares;

    private void BuyShare(int index, SideId? holder)
    {
        if (SideAt(index) is not { Shares: SideSharesView shares } side || _match?.ControlledSeat is not SideId player)
        {
            return;
        }

        if (holder == player)
        {
            _match.ReportRefusal("You hold that Share. Right-click it to sell");
            return;
        }

        Credits seen = holder == null ? shares.Prices.Open : shares.Prices.Held;
        Give(MatchOrder.BuyShare(player, side.Side, holder, seen + RoomOf(seen)));
    }

    private void SellShare(int index, SideId? holder)
    {
        if (SideAt(index) is { Shares: SideSharesView shares } side && _match?.ControlledSeat is SideId player && holder == player)
        {
            Give(MatchOrder.SellShare(player, side.Side, shares.Prices.Sale - RoomOf(shares.Prices.Sale)));
        }
    }

    private void ShowSends(RivalRow row, SideView side, MatchController match)
    {
        bool isPartner = side.Side == match.PartnerToSendTo && !match.HasMatchEnded;
        row.ShowSends(isPartner ? side.Side : null, _shown?.SideOf(match.LocalSide)?.Books?.Credits ?? default, match.PartnerRules?.SendFeePerMille ?? 0);
    }

    private void SendCredits(SideId partner, Credits amount)
    {
        if (_match?.ControlledSeat is SideId player)
        {
            Give(MatchOrder.SendCredits(player, partner, amount));
        }
    }

    private Credits RoomOf(Credits price) => new(price.Hundredths * _priceRoomPerMille / 1000);

    private void Give(MatchOrder order)
    {
        if (_match is not MatchController match || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
