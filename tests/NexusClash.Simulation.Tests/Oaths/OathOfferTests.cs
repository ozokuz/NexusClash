using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Oaths;

/// <summary>When a Side is offered Oaths, which ones, and when it may swear.</summary>
public sealed class OathOfferTests
{
    private const SideId Cyan = SideId.Cyan;

    private static OrderRejection Choose(Match match, SideId side, DefinitionId oath) =>
        TestMatches.Order(match, side, MatchOrder.Choose(side, oath)).Rejection;

    [Fact]
    public void ThreeDifferentOathsAreOfferedOnceAStoneStands()
    {
        Match match = TestSwearers.OnFlatGround();
        TestMatches.RunTicks(match, 3);
        SideOaths oaths = TestSwearers.OathsOf(match);
        Assert.Empty(oaths.Offers);

        TestSwearers.RaiseStone(match);

        Assert.Equal(3, oaths.Offers.Distinct().Count());
        List<DefinitionId> offered = [.. oaths.Offers];
        TestMatches.RunTicks(match, 60);
        Assert.Equal(offered, oaths.Offers);
    }

    [Fact]
    public void TheSameSeedOffersTheSameAndOthersOfferOthers()
    {
        List<string> offers = [.. Enumerable.Range(1, 12).Select(Offers)];

        Assert.Equal(offers, Enumerable.Range(1, 12).Select(Offers));
        Assert.True(offers.Distinct().Count() > 4);
        Assert.Equal(6, offers.SelectMany(offer => offer.Split(' ')).Distinct().Count());

        static string Offers(int seed)
        {
            Match match = TestSwearers.OnFlatGround(seed: seed);
            TestSwearers.RaiseStone(match);
            return string.Join(' ', TestSwearers.OathsOf(match).Offers);
        }
    }

    [Fact]
    public void OneIsSwornAtATimeAndOnlyOneThatIsOffered()
    {
        Match match = TestSwearers.OnFlatGround();
        TestSwearers.RaiseStone(match);
        SideOaths oaths = TestSwearers.OathsOf(match);
        List<DefinitionId> offered = [.. oaths.Offers];
        DefinitionId other = TestSwearers.AllOaths.First(oath => !offered.Contains(oath.Id)).Id;

        Assert.Equal(OrderRejection.NotOffered, Choose(match, Cyan, other));
        Assert.Equal(OrderRejection.NotOffered, Choose(match, Cyan, new("nothing")));
        Assert.Equal(OrderRejection.NotOffered, Choose(match, SideId.Orange, offered[0]));
        Assert.Equal(OrderRejection.None, Choose(match, Cyan, offered[0]));
        Assert.Equal((offered[0], 0), (oaths.Sworn, oaths.Offers.Count));
        Assert.Equal(OrderRejection.NotOffered, Choose(match, Cyan, offered[1]));
    }

    [Fact]
    public void NewOnesAreOfferedAWhileAfterOneEnds()
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.FinishBuildings) with { Seconds = 0.5f };
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        TestMatches.RunTicks(match, 13);
        Assert.NotNull(TestSwearers.OathsOf(match).Sworn);
        TestMatches.RunTicks(match, 1);
        SideOaths oaths = TestSwearers.OathsOf(match);
        Assert.Null(oaths.Sworn);

        TestMatches.RunTicks(match, (int)(TestSwearers.RestSeconds * TickRate.TicksPerSecond) - 1);
        Assert.Empty(oaths.Offers);
        TestMatches.RunTicks(match, 1);
        Assert.Equal([oath.Id], oaths.Offers);
    }

    [Fact]
    public void LosingTheStoneNeitherBreaksNorSavesAnOathButStopsTheNext()
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.FinishBuildings) with { Count = 1, Seconds = 5f };
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        EntityId stone = TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        TestDamage.Destroy(match, stone);
        SideOaths oaths = TestSwearers.OathsOf(match);
        Assert.Equal(oath.Id, oaths.Sworn);

        TestMatches.RunTicks(match, oaths.TicksLeft);
        Assert.Equal((null, false), (oaths.Sworn, oaths.LastKept));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Empty(oaths.Offers);

        stone = TestSwearers.RaiseStone(match);
        TestDamage.Destroy(match, stone);
        Assert.Equal(OrderRejection.NeedsRuleBuilding, Choose(match, Cyan, oath.Id));
        TestSwearers.RaiseStone(match);
        Assert.Equal(OrderRejection.None, Choose(match, Cyan, oath.Id));
    }

    [Fact]
    public void ADefeatedSideHasNoOathLeft()
    {
        Match match = TestSwearers.OnFlatGround(MatchFormat.FreeForAllFour);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, TestSwearers.OathsOf(match).Offers[0]);

        TestMatches.Order(match, Cyan, MatchOrder.Surrender(Cyan));

        SideOaths oaths = TestSwearers.OathsOf(match);
        Assert.Equal((null, 0, 0), (oaths.Sworn, oaths.Offers.Count, oaths.WeakTicks));
    }
}
