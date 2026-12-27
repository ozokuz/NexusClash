using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The highest bidder pays its bid and gets the lot. Everybody else whose bid counts pays <paramref name="LosersPerMille"/> thousandths of theirs for nothing.</summary>
public sealed record SellLot(int LosersPerMille) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (FinalBid bid in result.Bids)
        {
            if (bid.Counts)
            {
                host.Charge(bid.Side, bid.IsWinner ? bid.Price : new Credits(bid.Price.Hundredths * LosersPerMille / 1000));
            }

            if (bid.IsWinner && result.Lot is GoodAmount lot)
            {
                host.GiveGoods(bid.Side, lot.Good, lot.Amount);
            }
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && LosersPerMille is >= 0 and <= 1000, owner);
}
