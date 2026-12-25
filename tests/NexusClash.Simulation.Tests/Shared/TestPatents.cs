using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestBuyouts"/>'s Match mode with an Auction House, on flat ground.</summary>
internal static class TestPatents
{
    public const int FirstAtSeconds = 5;
    public const int SecondAtSeconds = 25;
    public const int OpenSeconds = 6;
    public const int BidSeconds = 3;
    public const int LicenceSeconds = 5;
    public const int MostLicenceCredits = 60;

    public static readonly DefinitionId First = new("test_patent_first");
    public static readonly DefinitionId Second = new("test_patent_second");

    /// <summary>A Patent at 5 s; at 25 s another and a Claim. Steps of 20, half to the losers.</summary>
    public static PatentsRecord Patents(params CardRecord[] catalogue) => new()
    {
        Catalogue = [.. catalogue],
        Lots = [new LotRecord(FirstAtSeconds, LotKind.Patent), new LotRecord(SecondAtSeconds, LotKind.Patent), new LotRecord(SecondAtSeconds, LotKind.Claim)],
        OpenSeconds = OpenSeconds,
        BidSeconds = BidSeconds,
        BidStep = 20,
        LosersPerMille = 500,
        LicenceSeconds = LicenceSeconds,
        MostLicenceCredits = MostLicenceCredits,
    };

    public static CardRecord Card(DefinitionId id, params CardEffect[] effects) => new() { Id = id, Target = CardTargetKind.OwnSide, Effects = [.. effects] };

    /// <summary>Two Patents that lower the interest.</summary>
    public static PatentsRecord Plain { get; } = Patents(Card(First, new LowerSideCost(LoweredCost.Interest, 500)), Card(Second, new LowerSideCost(LoweredCost.Interest, 500)));

    /// <summary>A match in which every Side has 5000 Credits, and with that the same Worth, one second old.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree, PatentsRecord? patents = null, Func<EconomyRecord, EconomyRecord>? edit = null) =>
        TestBuyouts.OnFlatGround(format, economy: (edit ?? (same => same))(TestBuyouts.Economy with { Patents = patents ?? Plain }));

    public static Auction RunToAuction(Match match)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.AuctionHouse!.Current != null, 60f));
        return match.AuctionHouse!.Current!;
    }

    /// <summary>What <paramref name="side"/> orders when it bids what the lot asks for next.</summary>
    public static MatchOrder BidOrder(Match match, SideId side) => MatchOrder.Bid(side, match.AuctionHouse!.Current!.Id, match.NextBid);

    public static OrderRejection Bid(Match match, SideId side) => TestMatches.Order(match, side, BidOrder(match, side)).Rejection;

    /// <summary>Has <paramref name="one"/> and <paramref name="other"/> outbid each other until <paramref name="one"/> leads with <paramref name="credits"/>.</summary>
    public static void BidUpTo(Match match, SideId one, SideId other, int credits)
    {
        for (int bids = credits / 20; bids > 0; bids--)
        {
            Assert.Equal(OrderRejection.None, Bid(match, bids % 2 == 1 ? one : other));
        }
    }

    public static void RunToEndOfAuction(Match match)
    {
        EntityId auction = match.AuctionHouse!.Current!.Id;
        Assert.True(TestMatches.RunUntil(match, () => match.AuctionHouse.Current?.Id != auction, 60f));
    }

    /// <summary>Has <paramref name="side"/> win the next Patent for 20 Credits, which it gets back, and nobody a share.</summary>
    public static DefinitionId Win(Match match, SideId side)
    {
        RunToAuction(match);
        Dictionary<SideId, Credits> before = MatchFormats.Sides(match.Settings.Format).ToDictionary(each => each, each => TestLand.CreditsOf(match, each));
        DefinitionId patent = match.AuctionHouse!.Current!.Patent!.Value;
        Assert.Equal(OrderRejection.None, Bid(match, side));
        RunToEndOfAuction(match);
        foreach ((SideId each, Credits had) in before)
        {
            if (!match.IsBranch(each))
            {
                match.BooksOf(each)!.Receive(had - TestLand.CreditsOf(match, each));
            }
        }

        return patent;
    }

    public static OrderRejection OfferLicence(Match match, SideId owner, DefinitionId patent, SideId to, int credits) =>
        TestMatches.Order(match, owner, MatchOrder.OfferLicence(owner, patent, to, Credits.Of(credits))).Rejection;

    public static OrderRejection TakeLicence(Match match, SideId side, DefinitionId patent, int credits) =>
        TestMatches.Order(match, side, MatchOrder.TakeLicence(side, patent, Credits.Of(credits))).Rejection;
}
