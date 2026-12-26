using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Schemes on the paperwork of a Side and on the pace of its buildings: a search of its pocket, a closed Share window, an insurance, overtime and an open day.</summary>
public sealed class OfficeSchemeTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    [Fact]
    public void ASearchTakesAHeldSchemeAndEverybodyReadsWhichButNotWhoAskedForIt()
    {
        Match match = TestLateSchemes.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, _spot);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Search, SideId.Orange));
        Assert.Empty(TestLateSchemes.CardsSeenBy(match, SideId.Lime));
        TellView tell = Assert.Single(TestDeals.Seen(match, SideId.Orange).Tells);
        Assert.Null(tell.Sender);

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds - 1);
        Assert.Single(match.BackMarket!.PocketOf(SideId.Orange));
        TestLand.RunSeconds(match, 1.1f);

        Assert.Empty(match.BackMarket!.PocketOf(SideId.Orange));
        PocketSearched news = Assert.IsType<PocketSearched>(TestDeals.Seen(match, SideId.Lime).Market!.Ticker[^1]);
        Assert.Equal((SideId.Orange, TestSchemes.Stop), (news.Side!.Value, news.Found!.Value));
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Orange));
    }

    /// <summary>One used before the search comes is not there to be found, and then the sender pays.</summary>
    [Fact]
    public void ASearchThatFindsNothingCostsItsSenderWhichItsWorthDoesNotShowAtOnce()
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Lime, _spot);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Search, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Orange, TestSchemes.Stop, factory));
        Credits sender = TestLand.CreditsOf(match, SideId.Cyan);
        Credits victim = TestLand.CreditsOf(match, SideId.Orange);
        TestLand.RunSeconds(match, 1);
        SideWorthView?[] before = [.. WorthsSentTo(match)];

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);

        Assert.Equal(sender - Credits.Of(TestLateSchemes.NoneCredits), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(victim + Credits.Of(TestLateSchemes.NoneCredits), TestLand.CreditsOf(match, SideId.Orange));
        Assert.Contains(TestDeals.Seen(match, SideId.Lime).Market!.Ticker, news => news is PocketSearched { Found: null });
        Assert.Equal(before, WorthsSentTo(match));
        TestEconomy.RunToSettlement(match);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(TestLand.CreditsOf(match, SideId.Cyan), WorthsSentTo(match).First()!.Worth);

        static System.Collections.Generic.IEnumerable<SideWorthView?> WorthsSentTo(Match match) =>
            new[] { SideId.Cyan, SideId.Orange }.Select(side => TestDeals.Seen(match, SideId.Lime).SideOf(side)!.Worth);
    }

    /// <summary>A Side may close its own window too, but not twice in a row, whoever does it: a Final Call would never end.</summary>
    [Fact]
    public void AClosedWindowStopsEveryTradeInTheSharesOfASideAndItsFinalCall()
    {
        Match match = TestLateSchemes.OnFlatGround();
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        TestLand.RunSeconds(match, 1);
        long left = Assert.Single(match.FinalCalls).EndsAt - match.Tick;

        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Closed, SideId.Orange));
        TestLand.RunSeconds(match, TestLateSchemes.Seconds - 1);
        Assert.Equal(left, Assert.Single(match.FinalCalls).EndsAt - match.Tick);
        Assert.Equal(OrderRejection.SharesClosed, TestShares.Buy(match, SideId.Orange, SideId.Orange, SideId.Cyan));
        Assert.Equal(OrderRejection.SharesClosed, TestShares.Sell(match, SideId.Cyan, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Lime));
        Assert.Equal([TestLateSchemes.Closed], TestLateSchemes.CardsSeenBy(match, SideId.Lime));
        Assert.Empty(TestDeals.Seen(match, SideId.Cyan).Tells);

        TestLand.RunSeconds(match, 2);
        Assert.InRange(Assert.Single(match.FinalCalls).EndsAt - match.Tick, left - (2 * TickRate.TicksPerSecond), left - 1);
        Assert.Equal(OrderRejection.SideHitLately, TestLateSchemes.PlayOn(match, SideId.Lime, TestLateSchemes.Closed, SideId.Orange));
        TestLand.RunSeconds(match, (left / (float)TickRate.TicksPerSecond) + 1);
        Assert.Equal(SideId.Cyan, match.OwnerOf(SideId.Orange));
    }

    /// <summary>It pays once, and only for what a rival's card was announced for after it was taken out: whoever sees the brazier can't insure against it any more. Overtime and its rest are the Side's own doing.</summary>
    [Fact]
    public void AnInsurancePaysForTheFirstBuildingARivalCloses()
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId first = TestSchemes.Factory(match, SideId.Orange, _spot);
        EntityId second = TestSchemes.Factory(match, SideId.Orange, -_spot);
        EntityId own = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(-8f, 0f, 8f));
        TestSchemes.Give(match, SideId.Cyan, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, first));
        TestLand.RunSeconds(match, 1);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Orange, TestLateSchemes.Overtime, own));
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Policy, SideId.Orange));
        Assert.Equal(OrderRejection.AlreadySet, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Policy, SideId.Orange));
        TestLand.RunSeconds(match, 1);
        Assert.Contains(TestLateSchemes.Policy, TestLateSchemes.CardsSeenBy(match, SideId.Cyan));

        TestSchemes.Give(match, SideId.Lime, TestSchemes.Halt);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, second));
        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        ClosingInsured? told = null;
        for (int i = 0; i < (TestSchemes.NoticeSeconds + 1) * TickRate.TicksPerSecond; i++)
        {
            told ??= match.Step().Events.OfType<ClosingInsured>().SingleOrDefault();
        }

        Assert.Equal((SideId.Orange, second), (told!.Side, told.Building));
        Assert.True(TestLand.CreditsOf(match, SideId.Orange) >= before + Credits.Of(TestLateSchemes.InsuredCredits - 20));
        Assert.DoesNotContain(TestLateSchemes.Policy, TestLateSchemes.CardsSeenBy(match, SideId.Orange));
    }

    /// <summary>A shock that only slows a building down closes nothing.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnInsurancePaysForAShockThatClosesABuilding(bool isHard)
    {
        Match match = TestShocks.OnFlatGround(isHard, schemes: TestLateSchemes.Schemes);
        EntityId factory = TestShocks.Factory(match, SideId.Orange, _spot);
        TestMatches.RunUntil(match, () => match.Forecast?.HitsAt < match.Tick + TickRate.TicksPerSecond, 60);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Policy, SideId.Orange));

        ClosingInsured? told = null;
        for (int i = 0; i < 2 * TickRate.TicksPerSecond; i++)
        {
            told ??= match.Step().Events.OfType<ClosingInsured>().SingleOrDefault();
        }

        Assert.NotNull(match.Shock);
        Assert.Equal(isHard ? factory : null, told?.Building);
    }

    /// <summary>Two players may agree on a small accident, but not live on it: the cheapest one costs them more than it brings.</summary>
    [Fact]
    public void AnInsuranceThatPaysMoreThanAnAccidentCostsIsRefused()
    {
        SchemesRecord schemes = TestLateSchemes.Schemes;
        SchemeRecord policy = schemes.Find(TestLateSchemes.Policy)!;
        SchemesRecord generous = schemes with
        {
            Catalogue = [.. schemes.Catalogue.Where(scheme => scheme != policy), policy with { Card = policy.Card with { Effects = [new InsureClosings(130)] } }],
        };

        Assert.Throws<ArgumentException>(() => TestLand.Definitions(economy: TestLateSchemes.Economy with { Schemes = generous }));
    }

    [Fact]
    public void OvertimeDoublesTheSpeedOfABuildingAndThenClosesIt()
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Cyan, _spot);
        EntityId other = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, -_spot);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Overtime, factory));
        Assert.Equal(match.WorkSpeedOf(match.GetBuilding(other)) * 2f, match.WorkSpeedOf(match.GetBuilding(factory)));

        TestLand.RunSeconds(match, TestLateSchemes.Seconds);
        Assert.Equal(ProductionBlock.Stopped, match.GetBuilding(factory).AutomaticFactory!.Block);
        Assert.True(TestDeals.Seen(match, SideId.Cyan).Cards.Single().IsAfter);
        Assert.Equal(OrderRejection.AlreadySet, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Overtime, factory));

        TestLand.RunSeconds(match, TestLateSchemes.RestSeconds);
        Assert.Equal(match.WorkSpeedOf(match.GetBuilding(other)), match.WorkSpeedOf(match.GetBuilding(factory)));
    }

    /// <summary>What an open day adds to a Share, the Side that gives it pays: a friend who sells then takes it from its purse, and it earns nothing with its own.</summary>
    [Theory]
    [InlineData(SideId.Cyan)]
    [InlineData(SideId.Orange)]
    public void AnOpenDayLiftsTheSharesOfASideWithoutMakingCredits(SideId seller)
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestMatches.SetGoods(match, SideId.Orange, []);
        float speed = match.WorkSpeedOf(match.GetBuilding(factory));
        Credits start = Purses(match);
        TestBuyouts.Hold(match, seller, SideId.Orange, match.SharesOf(SideId.Orange)!.HeldBy(seller) + 1);
        Assert.Equal(start, Purses(match));
        Credits usual = match.SharePricesOf(SideId.Orange)!.Value.Sale;

        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Party, SideId.Orange));
        Assert.Equal(speed / 2f, match.WorkSpeedOf(match.GetBuilding(factory)));
        Assert.Equal(usual.Hundredths * 5 / 4, match.SharePricesOf(SideId.Orange)!.Value.Sale.Hundredths);
        Credits before = TestLand.CreditsOf(match, seller);
        Assert.Equal(OrderRejection.None, TestShares.Sell(match, seller, SideId.Orange));

        Assert.Equal(start + usual, Purses(match));
        Assert.Equal(seller == SideId.Orange ? usual.Hundredths : usual.Hundredths * 5 / 4, (TestLand.CreditsOf(match, seller) - before).Hundredths);
    }

    /// <summary>A Scheme stays with its building and its time goes on, whatever its owner does with that meanwhile, and one being taken down can't be hit. Whoever has it finds the Tell and is paid for it.</summary>
    [Theory]
    [InlineData("sold")]
    [InlineData("made bigger")]
    [InlineData("switched")]
    [InlineData("taken down")]
    public void ASchemeStaysWithABuildingThatChanges(string change)
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestSchemes.Stop, factory));
        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);
        long endsAt = Assert.Single(match.CardsInPlay).EndsAt;
        switch (change)
        {
            case "sold":
                TestMatches.Order(match, SideId.Orange, MatchOrder.OfferBuilding(SideId.Orange, factory, 10));
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Lime, MatchOrder.BuyBuilding(SideId.Lime, factory, 10)).Rejection);
                Assert.Empty(TestDeals.Seen(match, SideId.Orange).Tells);
                Assert.Equal(SideId.Lime, Assert.Single(TestDeals.Seen(match, SideId.Lime).Tells).Victim);
                Credits before = TestLand.CreditsOf(match, SideId.Lime);
                Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Lime));
                Assert.True(TestLand.CreditsOf(match, SideId.Lime) > before);
                break;
            case "made bigger":
                match.GetBuilding(factory).Works.Begin(UpgradeKind.Bigger, TestSchemes.StopSeconds / 2);
                break;
            case "switched":
                match.GetBuilding(factory).AutomaticFactory!.SwitchTo(match.ActiveRecipeOf(match.GetBuilding(factory))!.Id, 2f);
                break;
            default:
                TestMatches.Order(match, SideId.Orange, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Orange, factory));
                TestSchemes.Give(match, SideId.Lime, TestSchemes.Halt);
                Assert.Equal(OrderRejection.NotOperational, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, factory));
                TestLand.RunSeconds(match, TestLand.TakeDownSeconds + 1);
                Assert.Empty(match.CardsInPlay);
                return;
        }

        Assert.Equal(endsAt, Assert.Single(match.CardsInPlay).EndsAt);
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(factory)));
        TestLand.RunSeconds(match, TestSchemes.StopSeconds);
        Assert.True(match.WorkSpeedOf(match.GetBuilding(factory)) > 0f);
        Assert.Equal(change == "sold" ? SideId.Lime : SideId.Orange, match.GetBuilding(factory).Side);
    }

    private static Credits Purses(Match match) => TestLand.CreditsOf(match, SideId.Cyan) + TestLand.CreditsOf(match, SideId.Orange) + TestLand.CreditsOf(match, SideId.Lime);
}
