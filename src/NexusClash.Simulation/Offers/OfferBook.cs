using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Offers;

/// <summary>What one Side remembers of another, and whether it listens to it.</summary>
internal sealed class SideTies
{
    private bool _isMuted;
    private int _kept;
    private int _broken;
    private long _robbedAt = -1;
    private bool _hasCrossed;

    /// <summary>True when it takes no offers from the other.</summary>
    public bool IsMuted { get => _isMuted; set => _isMuted = value; }

    /// <summary>How many deals the two kept.</summary>
    public int Kept { get => _kept; set => _kept = value; }

    /// <summary>How many deals the other called off, didn't have its Goods for, or robbed.</summary>
    public int Broken { get => _broken; set => _broken = value; }

    /// <summary>The tick at which the other last robbed a deal of the two or its Market Post; -1 for never.</summary>
    public long RobbedAt { get => _robbedAt; set => _robbedAt = value; }

    /// <summary>True when fighters of the other crossed its border (<see cref="BorderRecord"/>) before its own had crossed one of theirs.</summary>
    public bool HasCrossed { get => _hasCrossed; set => _hasCrossed = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isMuted);
        walker.Walk(ref _kept);
        walker.Walk(ref _broken);
        walker.Walk(ref _robbedAt);
        walker.Walk(ref _hasCrossed);
    }
}

/// <summary>Every open offer, deal and lodging of the match in the order they began, and what the Sides remember of each other.</summary>
internal sealed class OfferBook(int sideCount)
{
    private readonly SideTies[] _ties = NewTies(sideCount * sideCount);

    public List<OfferCard> Cards { get; } = [];

    public List<DealState> Deals { get; } = [];

    public List<LodgingState> Lodgings { get; } = [];

    /// <summary>What <paramref name="side"/> thinks of <paramref name="other"/>.</summary>
    public SideTies Of(SideId side, SideId other) => _ties[((int)side * sideCount) + (int)other];

    public DealState? DealOf(EntityId id)
    {
        foreach (DealState deal in Deals)
        {
            if (deal.Id == id)
            {
                return deal;
            }
        }

        return null;
    }

    /// <summary>Lodging <paramref name="id"/> while it lasts; null for none.</summary>
    public LodgingState? LodgingOf(EntityId id)
    {
        foreach (LodgingState lodging in Lodgings)
        {
            if (lodging.Id == id && !lodging.IsOver)
            {
                return lodging;
            }
        }

        return null;
    }

    public void Walk(IStateWalker walker)
    {
        Match.WalkList(walker, Cards, card => OfferCard.Walk(walker, card));
        Match.WalkList(walker, Deals, deal =>
        {
            deal ??= new DealState();
            deal.Walk(walker);
            return deal;
        });
        Match.WalkList(walker, Lodgings, lodging =>
        {
            lodging ??= new LodgingState();
            lodging.Walk(walker);
            return lodging;
        });
        foreach (SideTies ties in _ties)
        {
            ties.Walk(walker);
        }
    }

    private static SideTies[] NewTies(int count)
    {
        var ties = new SideTies[count];
        for (int i = 0; i < count; i++)
        {
            ties[i] = new SideTies();
        }

        return ties;
    }
}
