using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestShares"/>'s Match mode that are won by buying the others out, on flat ground.</summary>
internal static class TestBuyouts
{
    public const int FinalCallSeconds = 10;
    public const int ClosingBellSeconds = 300;

    public static BuyoutRecord Buyouts { get; } = new()
    {
        SharesNeeded = 6,
        FinalCallSeconds = FinalCallSeconds,
        TwoTeamFinalCallSeconds = 6,
        ClosingBellSeconds = ClosingBellSeconds,
        BellNoticeSeconds = 60,
    };

    public static EconomyRecord Economy { get; } = TestShares.Economy with { Buyouts = Buyouts };

    /// <summary>The same with everything two Sides, or a Side and the market, can agree on: contracts, Traders, <see cref="TestDeals.Office"/>s and trades over the fence.</summary>
    public static MatchDefinitions WithDeals()
    {
        MatchDefinitions from = TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with
        {
            Worth = Economy.Worth,
            Debt = Economy.Debt,
            Shares = Economy.Shares,
            Buyouts = Buyouts,
            Contracts = TestDeals.Contracts,
            Traders = TestDeals.Traders,
            Brokerage = TestDeals.Brokerage,
        });
        BuildingRecord office = from.GetBuilding(TestMatches.Shed) with { Id = TestDeals.Office, IsBrokersOffice = true, MaxPerSide = 1 };
        return from.With(buildings: [.. from.Buildings, office]);
    }

    /// <summary>A match with Claims and Freight in which every Side has 5000 Credits and nothing else, and so is worth that.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree, bool fogOfWar = false, EconomyRecord? economy = null)
    {
        Match match = TestLand.OnFlatGround(fogOfWar: fogOfWar, definitions: TestLand.Definitions(economy: economy ?? Economy), format: format);
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestDebt.Give(match, side, 5000, []);
        }

        TestLand.RunSeconds(match, 1);
        return match;
    }

    /// <summary>Has <paramref name="buyer"/> buy open Shares of <paramref name="of"/> until it has <paramref name="count"/>, whatever they cost, without the wait showing in the clock of anybody else.</summary>
    public static void Hold(Match match, SideId buyer, SideId of, int count)
    {
        while (match.SharesOf(of)!.HeldBy(buyer) < count)
        {
            Credits before = TestLand.CreditsOf(match, buyer);
            TestMatches.RunUntil(match, () => match.ShareWaitOf(buyer, of) == 0, TestShares.WaitSeconds + 1);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, buyer, of));
            match.BooksOf(buyer)!.Receive(before - TestLand.CreditsOf(match, buyer));
        }
    }

    /// <summary><paramref name="buyer"/> gets six Shares of <paramref name="of"/> and nobody stops it.</summary>
    public static void BuyOut(Match match, SideId buyer, SideId of)
    {
        Hold(match, buyer, of, 6);
        TestLand.RunSeconds(match, FinalCallSeconds);
        Assert.Equal(buyer, match.OwnerOf(of));
    }
}
