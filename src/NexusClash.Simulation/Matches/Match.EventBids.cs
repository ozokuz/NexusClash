using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Bids at an open Map event whose contest takes them (<see cref="ITakesBids"/>).</summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/>, or the owner whose purse it uses, may have to pay for its bid at the open event. Nobody else may learn of it, not even by what it is refused.</summary>
    private Credits PromisedAtEvent(SideId side) => _event?.Contest is ITakesBids contest ? contest.PromisedBy(OwnerOf(side)) : default;

    private OrderRejection BidAtEvent(SideId side, EntityId id, Credits price)
    {
        if (_event is not { Contest: ITakesBids contest } || _event.Id != id)
        {
            return OrderRejection.EventNotOpen;
        }

        if (price < default(Credits) || price.Hundredths % Credits.Of(1).Hundredths != 0)
        {
            return OrderRejection.InvalidOrder;
        }

        OrderRejection rejection = contest.MayBid(this, side, price);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (contest.IsPaidByBidder && price > SpendableOf(side) + contest.PromisedBy(side))
        {
            return OrderRejection.NotEnoughCredits;
        }

        contest.Bid(this, side, price);
        return OrderRejection.None;
    }

    void IEventHost.Charge(SideId side, Credits credits)
    {
        BooksOf(side)!.Owe(credits);
        NoteGain(side, paid: new Credits(-credits.Hundredths));
    }

    bool IEventHost.Trades(DefinitionId good) => _market!.Trades(good);

    void IEventHost.PutOnShelf(DefinitionId good, int amount) => _market!.Put(good, amount);
}
