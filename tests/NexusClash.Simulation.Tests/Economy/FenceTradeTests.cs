using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestNeighbourhood;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Trades over the fence: Cyan's wood Station stands beside Orange's Kitchen, which uses 1 Wood and 1 Ore for each batch.</summary>
public sealed class FenceTradeTests
{
    private const int WoodPrice = 10;

    public enum Ending
    {
        MakerCloses,
        UserCloses,
        MakerIsSold,
        MakerIsTakenDown,
        UserSwitches,
        MakerWithdraws,
        UserCannotPay,
    }

    [Fact]
    public void TheMakerIsPaidThePriceWithoutFeeAndTheShelfStandsStill()
    {
        Match match = Fenced(out EntityId station, out EntityId kitchen);
        Assert.True(Agree(match, SideId.Cyan, station, kitchen).Succeeded);
        TestMatches.RunTicks(match, CycleTicks);
        Assert.Equal(50, WoodOf(match, SideId.Cyan));

        Assert.True(Agree(match, SideId.Orange, station, kitchen).Succeeded);
        int orangesWood = WoodOf(match, SideId.Orange);
        long cyans = TestLand.CreditsOf(match, SideId.Cyan).Hundredths;
        long oranges = TestLand.CreditsOf(match, SideId.Orange).Hundredths;
        int shelf = match.Market!.ShelfOf(ShippedGoods.Wood);
        TestMatches.RunTicks(match, 3 * CycleTicks);

        Assert.Equal((47, orangesWood), (WoodOf(match, SideId.Cyan), WoodOf(match, SideId.Orange)));
        Assert.Equal(cyans + (3 * WoodPrice * 100), TestLand.CreditsOf(match, SideId.Cyan).Hundredths);
        Assert.Equal(oranges - (3 * WoodPrice * 100), TestLand.CreditsOf(match, SideId.Orange).Hundredths);
        Assert.Equal(shelf, match.Market.ShelfOf(ShippedGoods.Wood));
    }

    [Theory]
    [InlineData(Ending.MakerCloses)]
    [InlineData(Ending.UserCloses)]
    [InlineData(Ending.MakerIsSold)]
    [InlineData(Ending.MakerIsTakenDown)]
    [InlineData(Ending.UserSwitches)]
    [InlineData(Ending.MakerWithdraws)]
    [InlineData(Ending.UserCannotPay)]
    public void ItStopsWhen(Ending ending)
    {
        Match match = Running(out EntityId station, out EntityId kitchen, MatchFormat.FreeForAllThree);
        TestMatches.RunTicks(match, 2 * CycleTicks);
        Assert.NotEmpty(match.Fences);

        OrderOutcome? order = ending switch
        {
            Ending.MakerCloses => TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, station),
            Ending.UserCloses => TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, kitchen),
            Ending.MakerIsTakenDown => TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, station),
            Ending.UserSwitches => TestMatches.Order(match, SideId.Orange, MatchOrder.SwitchRecipe(SideId.Orange, kitchen, Stew)),
            Ending.MakerWithdraws => TestMatches.Order(match, SideId.Cyan, MatchOrder.EndFence(SideId.Cyan, station, kitchen, ShippedGoods.Wood)),
            _ => null,
        };
        if (ending == Ending.MakerIsSold)
        {
            TestOrders.OnBuilding(match, MatchOrderKind.OfferBuilding, station, 1);
            order = TestOrders.OnBuilding(match, MatchOrderKind.BuyBuilding, SideId.Lime, station, 1);
        }
        else if (ending == Ending.UserCannotPay)
        {
            SideBooks books = match.BooksOf(SideId.Orange)!;
            books.Owe(books.Credits);
        }

        Assert.NotEqual(false, order?.Succeeded);
        TestMatches.RunTicks(match, CycleTicks);
        Assert.Empty(match.Fences);
        Credits after = TestLand.CreditsOf(match, SideId.Orange);
        int cyans = WoodOf(match, SideId.Cyan);
        TestMatches.RunTicks(match, 2 * CycleTicks);
        Assert.Equal(after, TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal(cyans, WoodOf(match, SideId.Cyan));
        Assert.Empty(match.GetBuilding(kitchen).AutomaticFactory!.Missing);
    }

    [Fact]
    public void WhatTheMakerLacksComesOutOfTheUsersOwnGoods()
    {
        Match match = Running(out _, out _);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        int before = WoodOf(match, SideId.Orange);

        Assert.Equal(2, CrystalMadeIn(match, SideId.Orange, 2 * CycleTicks));

        Assert.Equal(before - 2, WoodOf(match, SideId.Orange));
        Assert.NotEmpty(match.Fences);
    }

    [Fact]
    public void OnlyTheTwoOwnersAgreeOnWhatOneMakesAndTheOtherUses()
    {
        Match match = Fenced(out EntityId station, out EntityId kitchen, MatchFormat.FreeForAllThree);
        EntityId far = match.AddBuilding(SideId.Orange, Kitchen, new Vector3(10.5f, 0f, 0.5f));
        EntityId own = match.AddBuilding(SideId.Cyan, Kitchen, West + West - Middle);

        Assert.Equal(OrderRejection.NotOwned, Agree(match, SideId.Lime, station, kitchen).Rejection);
        Assert.Equal(OrderRejection.NothingOverTheFence, Agree(match, SideId.Cyan, station, far).Rejection);
        Assert.Equal(OrderRejection.NothingOverTheFence, Agree(match, SideId.Cyan, station, own).Rejection);
        Assert.Equal(OrderRejection.NothingOverTheFence, Agree(match, SideId.Cyan, station, kitchen, ShippedGoods.Ore).Rejection);
        Assert.Equal(OrderRejection.NothingOverTheFence, TestMatches.Order(match, SideId.Cyan, MatchOrder.EndFence(SideId.Cyan, station, kitchen, ShippedGoods.Wood)).Rejection);

        Assert.True(Agree(match, SideId.Cyan, station, kitchen).Succeeded);
        Assert.Equal(OrderRejection.AlreadySet, Agree(match, SideId.Cyan, station, kitchen).Rejection);
        Assert.Equal(FenceState.Offered, Assert.Single(match.Fences).State);
    }

    [Theory]
    [InlineData(MatchFormat.FreeForAllThree, SideId.Orange, SideId.Lime)]
    [InlineData(MatchFormat.TwoVsTwo, SideId.Lime, SideId.Orange)] // Cyan's ally.
    public void AThirdSideIsSentTheSameBytesWithAndWithoutIt(MatchFormat format, SideId user, SideId third)
    {
        Match with = Fenced(out EntityId station, out EntityId kitchen, format, user);
        Match without = Fenced(out _, out _, format, user);
        Agree(with, user, station, kitchen);
        TestMatches.RunTicks(without, 1);
        Assert.Equal(Bytes(without, Viewer.Of(third)), Bytes(with, Viewer.Of(third)));

        Agree(with, SideId.Cyan, station, kitchen);
        TestMatches.RunTicks(without, 1);
        TestMatches.RunTicks(with, 3 * CycleTicks);
        TestMatches.RunTicks(without, 3 * CycleTicks);

        Assert.NotEqual(TestLand.CreditsOf(without, SideId.Cyan), TestLand.CreditsOf(with, SideId.Cyan));
        Assert.Equal(Bytes(without, Viewer.Of(third)), Bytes(with, Viewer.Of(third)));
        Assert.All(new[] { Viewer.Of(SideId.Cyan), Viewer.Of(user), Viewer.Spectator }, viewer =>
        {
            FenceView seen = Assert.Single(MatchSnapshot.Decode(Bytes(with, viewer)).View.Fences);
            Assert.Equal(new FenceView(station, kitchen, ShippedGoods.Wood, FenceState.Running, user), seen);
        });
    }

    [Fact]
    public void InAModeWithWorthThatPublicSumIsTheOnlyTraceOfIt()
    {
        MatchDefinitions definitions = NeighbourDefinitions(WithWorth);
        Match with = Fenced(out EntityId station, out EntityId kitchen, MatchFormat.FreeForAllThree, definitions: definitions);
        Match without = Fenced(out _, out _, MatchFormat.FreeForAllThree, definitions: definitions);
        Agree(with, SideId.Orange, station, kitchen);
        Agree(with, SideId.Cyan, station, kitchen);
        TestMatches.RunTicks(with, 3 * CycleTicks);
        TestMatches.RunTicks(without, (3 * CycleTicks) + 2);

        Assert.NotEqual(without.WorthOf(SideId.Cyan), with.WorthOf(SideId.Cyan));
        Assert.Equal(WorthlessBytes(without), WorthlessBytes(with));

        static byte[] WorthlessBytes(Match match)
        {
            MatchView view = Observer.Observe(match, Viewer.Of(SideId.Lime));
            return MatchSnapshot.Encode(view with { Sides = [.. view.Sides.Select(side => side with { Worth = null })] }, []);
        }
    }

    private static byte[] Bytes(Match match, Viewer viewer) => MatchSnapshot.Encode(Observer.Observe(match, viewer), []);

    private static Match Fenced(out EntityId station, out EntityId kitchen, MatchFormat format = MatchFormat.OneVsOne, SideId user = SideId.Orange,
        MatchDefinitions? definitions = null)
    {
        Match match = OnFlatGround(format, definitions);
        station = match.AddBuilding(SideId.Cyan, TestMatches.Station, West);
        kitchen = match.AddBuilding(user, Kitchen, Middle);
        return match;
    }

    private static Match Running(out EntityId station, out EntityId kitchen, MatchFormat format = MatchFormat.OneVsOne)
    {
        Match match = Fenced(out station, out kitchen, format);
        Agree(match, SideId.Cyan, station, kitchen);
        Agree(match, SideId.Orange, station, kitchen);
        return match;
    }

    private static OrderOutcome Agree(Match match, SideId side, EntityId maker, EntityId user, DefinitionId? good = null) =>
        TestMatches.Order(match, side, MatchOrder.AgreeFence(side, maker, user, good ?? ShippedGoods.Wood));

    private static int WoodOf(Match match, SideId side) => TestMatches.GoodsOf(match, side)[ShippedGoods.Wood];
}
