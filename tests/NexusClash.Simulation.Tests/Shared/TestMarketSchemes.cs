using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestSchemes"/>'s Match mode whose Back Market sells one Scheme for each effect on the Market and on what Sides know of each other.</summary>
internal static class TestMarketSchemes
{
    public const int Seconds = 10;
    public const int AfterSeconds = 4;
    public const int TellSeconds = 5;
    public const int OpenSeconds = 6;

    /// <summary>Doubles the price of a Good, which three quarters of the Shelf hidden do, and makes it a little cheaper afterwards.</summary>
    public static readonly DefinitionId Dearer = new("test_dearer");

    /// <summary>Halves the price of a Good with news of a ship, and makes it dearer afterwards.</summary>
    public static readonly DefinitionId Cheaper = new("test_cheaper");
    public static readonly DefinitionId Rumour = new("test_rumour");
    public static readonly DefinitionId Reader = new("test_reader");
    public static readonly DefinitionId Gentleman = new("test_gentleman");

    public static SchemesRecord Schemes { get; } = TestSchemes.Schemes with
    {
        Catalogue =
        [
            Scheme(Dearer, CardTargetKind.Good, TellPlace.Exchange, new MovePrice(2000, 900)),
            Scheme(Cheaper, CardTargetKind.Good, TellPlace.News, new MovePrice(500, 1200), new SpreadFalseNews(FalseNewsKind.ShipComing)),
            Scheme(Rumour, CardTargetKind.RivalSide, TellPlace.News, new MoveSharePrice(750), new SpreadFalseNews(FalseNewsKind.SideInTrouble)) with { OpenBooksSeconds = OpenSeconds },
            Scheme(Reader, CardTargetKind.RivalSide, TellPlace.Hq, new ReadBooks()),
            Scheme(Gentleman, CardTargetKind.OwnSide, TellPlace.Exchange, new HideTrades(3, TellSeconds)),
        ],
    };

    public static EconomyRecord Economy { get; } = TestSchemes.Economy with { Schemes = Schemes, TickerLength = 12 };

    /// <summary>Every Side has 5000 Credits, 30 Wood and 30 Ore.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree, EconomyRecord? economy = null)
    {
        Match match = TestBuyouts.OnFlatGround(format, economy: economy ?? Economy);
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 30, ore: 30));
        }

        TestLand.RunSeconds(match, 1);
        return match;
    }

    public static OrderRejection PlayOn(Match match, SideId sender, DefinitionId scheme, DefinitionId good)
    {
        Give(match, sender, scheme);
        int index = match.Market!.Goods.ToList().FindIndex(each => each.Id == good);
        return TestMatches.Order(match, sender, MatchOrder.PlaySchemeOnGood(sender, scheme, index)).Rejection;
    }

    public static OrderRejection PlayOn(Match match, SideId sender, DefinitionId scheme, SideId target)
    {
        Give(match, sender, scheme);
        return TestMatches.Order(match, sender, MatchOrder.PlaySchemeOnSide(sender, scheme, target)).Rejection;
    }

    /// <summary>Looks into the Tell that <paramref name="side"/> is sent.</summary>
    public static OrderRejection Expose(Match match, SideId side)
    {
        TellView tell = Assert.Single(TestDeals.Seen(match, side).Tells);
        return TestMatches.Order(match, side, MatchOrder.ExposeScheme(tell.Victim!.Value, tell.Id)).Rejection;
    }

    private static void Give(Match match, SideId side, DefinitionId scheme) =>
        match.BackMarket!.PocketOf(side).Add(new HeldScheme(scheme, Credits.Of(Schemes.Find(scheme)!.Credits)));

    private static SchemeRecord Scheme(DefinitionId id, CardTargetKind target, TellPlace tell, params CardEffect[] effects) => new()
    {
        Card = new CardRecord { Id = id, Target = target, Seconds = effects.Any(effect => effect is HideTrades) ? 0 : Seconds, AfterSeconds = effects.Any(effect => effect is MovePrice) ? AfterSeconds : 0, Effects = [.. effects] },
        Credits = 100,
        Tell = tell,
    };
}
