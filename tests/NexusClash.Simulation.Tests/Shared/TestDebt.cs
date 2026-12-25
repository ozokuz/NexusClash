using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestLand"/>'s Match mode in which Sides have a Worth and may go into Debt.</summary>
internal static class TestDebt
{
    /// <summary>A Claim is worth 100 and a building half its cost; Debt counts twice, costs a tenth each settlement and stops at half of what a Side owns.</summary>
    public static EconomyRecord Economy { get; } = TestEconomy.Economy with
    {
        ShelfDriftPerMille = 0,
        Worth = new WorthRecord { ClaimCredits = 100, BuildingSharePerMille = 500, DebtFactor = 2, UpdateSeconds = 1 },
        Debt = new DebtRecord { InterestPerMille = 100, LimitPerMille = 500, SaleOneIn = 3 },
    };

    public static Match OnFlatGround(EconomyRecord? economy = null, bool fogOfWar = false) =>
        TestLand.OnFlatGround(fogOfWar: fogOfWar, definitions: TestLand.Definitions(economy: economy ?? Economy));

    /// <summary>Sets what <paramref name="side"/> has: these whole <paramref name="credits"/>, a Debt when below zero, and these Goods.</summary>
    public static void Give(Match match, SideId side, int credits, GoodAmounts goods)
    {
        SideBooks books = match.BooksOf(side)!;
        books.Owe(books.Credits - Credits.Of(credits));
        TestMatches.SetGoods(match, side, goods);
    }
}
