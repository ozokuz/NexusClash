using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A lot everybody can prepare for.</summary>
/// <param name="Patent">The Patent, or null for a Claim, and for a Patent while there is none left to sell. For a Deposit that comes, the fill it is a piece of.</param>
/// <param name="OpensAt">The tick in which its auction begins, unless the one before still runs.</param>
public readonly record struct UpcomingLot(LotKind Kind, DefinitionId? Patent, long OpensAt)
{
    internal static UpcomingLot Walk(IStateWalker walker, UpcomingLot lot)
    {
        int kind = (int)lot.Kind;
        DefinitionId? patent = lot.Patent;
        long opensAt = lot.OpensAt;
        walker.Walk(ref kind);
        walker.Walk(ref patent);
        walker.Walk(ref opensAt);
        return new UpcomingLot((LotKind)kind, patent, opensAt);
    }
}

/// <summary>A lot under the hammer. Bids are open: everybody knows who leads.</summary>
/// <param name="Patent">The Patent; null for a Claim. For a Deposit that comes, the fill it is a piece of.</param>
/// <param name="EndsAt">The first tick in which nobody can bid any more.</param>
/// <param name="Leader">Who gets it if nobody bids more; null before the first bid.</param>
/// <param name="Bid">What the leader pays then. Until then it still has these Credits but can't spend them.</param>
public sealed record Auction(EntityId Id, LotKind Kind, DefinitionId? Patent, long EndsAt, SideId? Leader = null, Credits Bid = default)
{
    internal static Auction Walk(IStateWalker walker, Auction? auction)
    {
        int id = auction?.Id.Value ?? 0;
        int kind = (int)(auction?.Kind ?? default);
        DefinitionId? patent = auction?.Patent;
        long endsAt = auction?.EndsAt ?? 0;
        SideId? leader = AuctionHouse.WalkSide(walker, auction?.Leader);
        long bid = auction?.Bid.Hundredths ?? 0;
        walker.Walk(ref id);
        walker.Walk(ref kind);
        walker.Walk(ref patent);
        walker.Walk(ref endsAt);
        walker.Walk(ref bid);
        return auction ?? new Auction(new EntityId(id), (LotKind)kind, patent, endsAt, leader, new Credits(bid));
    }
}

/// <summary>What the owner of a Patent asks one rival for a licence. Only the two of them know.</summary>
public readonly record struct LicenceOffer(SideId To, Credits Each);

/// <summary>A rival uses the Patent and pays for it, which everybody knows.</summary>
/// <param name="Card">The <see cref="CardInPlay"/> that works for it.</param>
/// <param name="Each">What it pays each time.</param>
/// <param name="NextPaymentAt">The tick in which it pays again.</param>
/// <param name="IsEnding">True when one of the two wants no more of it: then it ends in that tick instead.</param>
public readonly record struct Licence(SideId Side, EntityId Card, Credits Each, long NextPaymentAt, bool IsEnding = false);

/// <summary>A Patent that somebody owns.</summary>
/// <param name="Card">The <see cref="CardInPlay"/> that works for the owner.</param>
public sealed record PatentHolding(DefinitionId Patent, SideId Owner, EntityId Card, LicenceOffer? Offer = null, Licence? Licence = null)
{
    internal static PatentHolding Walk(IStateWalker walker, PatentHolding? held)
    {
        DefinitionId patent = held?.Patent ?? default;
        int owner = (int)(held?.Owner ?? default);
        int card = held?.Card.Value ?? 0;
        SideId? offeredTo = AuctionHouse.WalkSide(walker, held?.Offer?.To);
        long asked = held?.Offer?.Each.Hundredths ?? 0;
        SideId? licensee = AuctionHouse.WalkSide(walker, held?.Licence?.Side);
        int licenceCard = held?.Licence?.Card.Value ?? 0;
        long each = held?.Licence?.Each.Hundredths ?? 0;
        long nextPaymentAt = held?.Licence?.NextPaymentAt ?? 0;
        bool isEnding = held?.Licence?.IsEnding ?? false;
        walker.Walk(ref patent);
        walker.Walk(ref owner);
        walker.Walk(ref card);
        walker.Walk(ref asked);
        walker.Walk(ref licenceCard);
        walker.Walk(ref each);
        walker.Walk(ref nextPaymentAt);
        walker.Walk(ref isEnding);
        return held ?? new PatentHolding(
            patent,
            (SideId)owner,
            new EntityId(card),
            offeredTo is SideId to ? new LicenceOffer(to, new Credits(asked)) : null,
            licensee is SideId side ? new Licence(side, new EntityId(licenceCard), new Credits(each), nextPaymentAt, isEnding) : null);
    }
}

/// <summary>Where Patents and spare Claims are sold, and who owns which Patent.</summary>
public sealed class AuctionHouse
{
    private readonly List<UpcomingLot> _upcoming = [];
    private readonly List<PatentHolding> _patents = [];
    private int _lotsAnnounced;

    /// <summary>The lot under the hammer; null while there is none.</summary>
    public Auction? Current { get; internal set; }

    /// <summary>The lots everybody knows of that are still to come, in their order.</summary>
    public IReadOnlyList<UpcomingLot> Upcoming => _upcoming;

    /// <summary>The Patents that have an owner, in the order they were sold.</summary>
    public IReadOnlyList<PatentHolding> Patents => _patents;

    /// <summary>How many of <see cref="PatentsRecord.Lots"/> were announced so far.</summary>
    internal int LotsAnnounced => _lotsAnnounced;

    internal List<UpcomingLot> MutableUpcoming => _upcoming;

    internal List<PatentHolding> MutablePatents => _patents;

    internal void Announce(UpcomingLot lot)
    {
        _upcoming.Add(lot);
        _lotsAnnounced++;
    }

    internal void SkipLot() => _lotsAnnounced++;

    internal void Walk(IStateWalker walker)
    {
        bool isOpen = Current != null;
        walker.Walk(ref isOpen);
        Current = isOpen ? Auction.Walk(walker, walker.IsReading ? null : Current) : null;
        Match.WalkList(walker, _upcoming, lot => UpcomingLot.Walk(walker, lot));
        Match.WalkList<PatentHolding>(walker, _patents, held => PatentHolding.Walk(walker, held));
        walker.Walk(ref _lotsAnnounced);
    }

    internal static SideId? WalkSide(IStateWalker walker, SideId? side)
    {
        const int NoSide = -1;
        int value = (int?)side ?? NoSide;
        walker.Walk(ref value);
        return value == NoSide ? null : (SideId)value;
    }
}
