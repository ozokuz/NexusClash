using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Partners in a match that is won by buying the others out: what they send each other, that nothing can be made of it, and that both play on with the Side that is left.</summary>
public sealed class PartnerTests
{
    private const SideId Own = SideId.Cyan;
    private static readonly SideId _partner = TestPartners.Partner;
    private static readonly SideId _rival = TestPartners.Rival;

    [Fact]
    public void GoodsGoToAPartnerForFreeAndCreditsForAFee()
    {
        Match match = TestPartners.OnFlatGround();
        TestMatches.SetGoods(match, Own, ShippedGoods.Of(wood: 60));
        TestMatches.SetGoods(match, _partner, ShippedGoods.Of(wood: 30));

        Assert.Equal(OrderRejection.None, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Wood, 20));
        Assert.Equal((40, 50), (TestMatches.GoodsOf(match, Own)[ShippedGoods.Wood], TestMatches.GoodsOf(match, _partner)[ShippedGoods.Wood]));
        Assert.Equal(Credits.Of(5000), TestLand.CreditsOf(match, Own));
        Assert.Equal(OrderRejection.None, TestPartners.SendCredits(match, Own, _partner, 1000));
        Assert.Equal((Credits.Of(4000), Credits.Of(5900)), (TestLand.CreditsOf(match, Own), TestLand.CreditsOf(match, _partner)));

        Assert.Equal(OrderRejection.StockpileFull, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Wood, 11));
        Assert.Equal(OrderRejection.NotEnoughGoods, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Ore, 1));
        Assert.Equal(OrderRejection.NotEnoughCredits, TestPartners.SendCredits(match, Own, _partner, 4001));
        Assert.Equal(OrderRejection.InvalidOrder, TestPartners.SendCredits(match, Own, _partner, -100));
        Assert.NotEqual(OrderRejection.None, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Wood, -5));
        Assert.Equal(OrderRejection.NoPartner, TestPartners.SendGoods(match, Own, _rival, ShippedGoods.Wood, 1));
        Assert.Equal(OrderRejection.NoPartner, TestPartners.SendCredits(match, Own, Own, 1));
    }

    /// <summary>What a Debt stands on stays where it is, as Goods and as a building; and what arrives at the limit is sold for it like anything else.</summary>
    [Fact]
    public void ADebtCantBeLeftBehind()
    {
        Match match = TestPartners.OnFlatGround();
        TestDebt.Give(match, Own, 0, ShippedGoods.Of(crystal: 50));
        Credits limit = match.DebtLimitOf(Own);
        match.BooksOf(Own)!.Owe(new Credits(limit.Hundredths * 9 / 10));
        Assert.Equal(OrderRejection.DebtLimitReached, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Crystal, 25));
        Assert.Equal(OrderRejection.None, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Crystal, 1));

        TestDebt.Give(match, Own, 0, []);
        EntityId shed = match.AddBuilding(Own, TestLand.Warehouse, new Vector3(0f, 0f, 0f));
        match.BooksOf(Own)!.Owe(match.DebtLimitOf(Own));
        TestMatches.Order(match, Own, MatchOrder.OfferBuilding(Own, shed, 1));
        Assert.Equal(OrderRejection.DebtLimitReached, TestMatches.Order(match, _partner, MatchOrder.BuyBuilding(_partner, shed, 1)).Rejection);

        TestDebt.Give(match, Own, -5000, []);
        TestMatches.SetGoods(match, _partner, ShippedGoods.Of(wood: 30));
        Credits before = TestLand.CreditsOf(match, Own);
        Assert.Equal(OrderRejection.None, TestPartners.SendGoods(match, _partner, Own, ShippedGoods.Wood, 30));
        Assert.Equal(20, TestMatches.GoodsOf(match, Own)[ShippedGoods.Wood]);
        Assert.True(TestLand.CreditsOf(match, Own) > before);
    }

    /// <summary>The price of a building is another way to give Credits.</summary>
    [Fact]
    public void ABuildingSoldToAPartnerPaysTheFeeToo()
    {
        Match match = TestPartners.OnFlatGround();
        EntityId shed = match.AddBuilding(Own, TestLand.Warehouse, new Vector3(0f, 0f, 0f));
        TestMatches.Order(match, Own, MatchOrder.OfferBuilding(Own, shed, 1000));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, _partner, MatchOrder.BuyBuilding(_partner, shed, 1000)).Rejection);
        Assert.Equal((Credits.Of(5900), Credits.Of(4000)), (TestLand.CreditsOf(match, Own), TestLand.CreditsOf(match, _partner)));
    }

    /// <summary>A Side that gives everything away gets cheap for its rivals, but not for its own Team; and one that was filled up sells for no more.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATeamCantMoveItsOwnSharePrices(bool withABuilding)
    {
        Match match = TestPartners.OnFlatGround();
        SharePrices own = match.SharePricesOf(Own)!.Value;
        SharePrices partners = match.SharePricesOf(_partner)!.Value;
        if (withABuilding)
        {
            EntityId building = match.AddBuilding(Own, TestLand.Warehouse, new Vector3(0f, 0f, 0f));
            TestLand.RunSeconds(match, 1);
            own = match.SharePricesOf(Own)!.Value;
            TestMatches.Order(match, Own, MatchOrder.OfferBuilding(Own, building, 1));
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, _partner, MatchOrder.BuyBuilding(_partner, building, 1)).Rejection);
        }
        else
        {
            Assert.Equal(OrderRejection.None, TestPartners.SendCredits(match, Own, _partner, 4000));
        }

        TestLand.RunSeconds(match, 1);

        Assert.True(match.SharePricesOf(Own, _rival)!.Value.Open < own.Open);
        Assert.Equal((own.Open, own.Held), (match.SharePricesOf(Own, _partner)!.Value.Open, match.SharePricesOf(Own, Own)!.Value.Held));
        Assert.True(match.SharePricesOf(_partner, _rival)!.Value.Sale > partners.Sale);
        Assert.Equal(partners.Sale, match.SharePricesOf(_partner, Own)!.Value.Sale);

        // A trade is at that price, and it is the one the Seat is shown.
        SharePrices seen = TestDeals.Seen(match, _partner).SideOf(Own)!.Shares!.Prices;
        Credits before = TestLand.CreditsOf(match, _partner);
        Assert.Equal(OrderRejection.PriceChanged, TestMatches.Order(match, _partner, MatchOrder.BuyShare(_partner, Own, null, match.SharePricesOf(Own)!.Value.Open)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, _partner, MatchOrder.BuyShare(_partner, Own, null, seen.Open)).Rejection);
        Assert.Equal(own.Open, before - TestLand.CreditsOf(match, _partner));
    }

    /// <summary>Whoever is being bought can be helped, but can't empty itself first.</summary>
    [Fact]
    public void ASideInAFinalCallSendsNothing()
    {
        Match match = TestPartners.OnFlatGround();
        TestMatches.SetGoods(match, Own, ShippedGoods.Of(wood: 10));
        TestBuyouts.Hold(match, _rival, Own, 6);

        Assert.Equal(OrderRejection.CannotSendInFinalCall, TestPartners.SendGoods(match, Own, _partner, ShippedGoods.Wood, 1));
        Assert.Equal(OrderRejection.CannotSendInFinalCall, TestPartners.SendCredits(match, Own, _partner, 1));
        Assert.Equal(OrderRejection.None, TestPartners.SendCredits(match, _partner, Own, 1));
    }

    /// <summary>Six Shares held by the two together buy a rival; the bought player then plays its partner's Side with it, until that one is bought too.</summary>
    [Fact]
    public void WhoIsBoughtPlaysOnWithThePartnersSide()
    {
        Match match = TestPartners.OnFlatGround();
        EntityId unit = match.SpawnUnit(_partner, TestMatches.Worker, new Vector3(5f, 0f, 0f));
        Assert.Equal(OrderRejection.NotOwned, Move(match, Own, unit, 8f));
        BuyTogether(match, Own);

        Assert.Equal([_partner], match.Control.SidesOf(Own));
        Assert.Equal([_partner], match.Control.SidesOf(_partner));
        Assert.Equal(OrderRejection.None, Move(match, Own, unit, 8f));
        Assert.Equal(OrderRejection.None, Move(match, _partner, unit, 2f));
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, Own, MatchOrder.Surrender(_partner)).Rejection);
        Assert.Equal(OrderRejection.NoPartner, TestPartners.SendCredits(match, _partner, Own, 1));

        MatchView seen = TestDeals.Seen(match, Own);
        Assert.Equal([_partner], seen.Controlled);
        Assert.NotNull(seen.SideOf(_partner)!.Books);
        Assert.Null(seen.SideOf(Own)!.Books);

        BuyTogether(match, _partner);
        Assert.Empty(match.Control.SidesOf(Own));
        Assert.True(match.Outcome.IsOver);
    }

    /// <summary>
    /// Whoever moved in with its partner is sent just what the partner is: names, a rival's lines, waits and prices. Its own old Side belongs to a rival now, whose Broker's Office is no use to it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoMovedInIsSentWhatThePartnerIs(bool partnerHasTheOffice)
    {
        MatchDefinitions from = TestLand.Definitions(economy: TestPartners.Economy with { Brokerage = TestDeals.Brokerage });
        Match match = TestLand.OnFlatGround(
            definitions: from.With(buildings: [.. from.Buildings, from.GetBuilding(TestMatches.Shed) with { Id = TestDeals.Office, IsBrokersOffice = true }]), format: MatchFormat.TwoVsTwo);
        foreach (SideId side in MatchFormats.Sides(MatchFormat.TwoVsTwo))
        {
            TestDebt.Give(match, side, 5000, []);
        }

        TestLand.RunSeconds(match, 1);
        match.AddBuilding(partnerHasTheOffice ? _partner : _rival, TestDeals.Office, new Vector3(6f, 0f, 6f));
        TestMatches.Order(match, _rival, MatchOrder.SetSellLine(_rival, ShippedGoods.Ore, 7, Credits.Of(900)));
        TestMatches.Order(match, _partner, MatchOrder.WatchRival(_partner, _rival));
        TestBuyouts.BuyOut(match, _rival, Own);
        TestEconomy.Buy(match, ShippedGoods.Wood, 12, _rival);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, _partner, TestPartners.OtherRival));

        MatchView seen = TestDeals.Seen(match, Own);
        GoodTraded trade = seen.Market!.Ticker.OfType<GoodTraded>().Single();
        Assert.Equal(partnerHasTheOffice ? _rival : null, trade.Side);
        Assert.Equal(partnerHasTheOffice, seen.SideOf(_rival)!.MarketLines != null);
        Assert.True(seen.SideOf(TestPartners.OtherRival)!.Shares!.WaitTicks > 0);
        Assert.Equal(SentTo(_partner), SentTo(Own));

        byte[] SentTo(SideId seat) => MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(seat)) with { Viewer = Viewer.Spectator }, []);
    }

    /// <summary>A Branch the remaining Side has is run by both as well.</summary>
    [Fact]
    public void BothRunTheBranchesOfThePartnersSide()
    {
        Match match = TestPartners.OnFlatGround();
        TestBuyouts.Hold(match, _partner, _rival, 6);
        TestLand.RunSeconds(match, TestBuyouts.Buyouts.TwoTeamFinalCallSeconds);
        BuyTogether(match, Own, [TestPartners.OtherRival]);

        Assert.Equal([_partner, _rival], match.Control.SidesOf(Own).OrderBy(side => side != _partner));
    }

    /// <summary>A Replay has each Order from the Seat that gave it, so both play again.</summary>
    [Fact]
    public void AReplayPlaysTheOrdersOfBothSeats()
    {
        EconomyRecord rich = TestPartners.Economy with { OpeningCredits = 5000 };
        Match match = Fresh();
        ReplayRecorder recorder = new(match);
        while (!match.IsBranch(Own))
        {
            if (match.ShareWaitOf(_rival, Own) == 0 && match.SharesOf(Own)!.HeldBy(_rival) < 6)
            {
                match.Submit(_rival, MatchOrder.BuyShare(_rival, Own, null, Credits.Of(5000)));
            }

            recorder.Record(match.Step());
            Assert.True(match.Tick < 60 * TickRate.TicksPerSecond);
        }

        match.Submit(Own, MatchOrder.SetSellLine(_partner, ShippedGoods.Wood, 5, Credits.Of(1)));
        match.Submit(_partner, MatchOrder.SetSellLine(_partner, ShippedGoods.Ore, 5, Credits.Of(1)));
        recorder.Record(match.Step());
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(recorder.Finish(new ReplayHeader(1, 1, "test", 0, [], match.Tick, false, null, MatchEndReason.None))));

        Match again = Fresh();
        var orders = new RecordedOrderSource(replay);
        while (again.Tick < match.Tick)
        {
            again.Step([orders]);
        }

        Assert.NotNull(again.MarketLinesOf(_partner)!.Of(ShippedGoods.Wood).Sell);
        Assert.NotNull(again.MarketLinesOf(_partner)!.Of(ShippedGoods.Ore).Sell);
        Assert.Equal(match.ComputeStateHash(), again.ComputeStateHash());

        Match Fresh() => TestLand.OnFlatGround(definitions: TestLand.Definitions(economy: rich), format: MatchFormat.TwoVsTwo);
    }

    private static OrderRejection Move(Match match, SideId seat, EntityId unit, float x)
    {
        OrderRejection rejection = TestMatches.Order(match, seat, MatchOrder.GroupMove(MatchOrderKind.Move, _partner, [unit], new Vector3(x, 0f, 0f), 1f, 0.1f)).Rejection;
        TestLand.RunSeconds(match, 4);
        if (rejection == OrderRejection.None)
        {
            Assert.InRange(match.GetUnit(unit).Position.X, x - 0.5f, x + 0.5f);
        }

        return rejection;
    }

    /// <summary>The rivals, both unless told otherwise, buy <paramref name="of"/> with Shares that only together are enough.</summary>
    private static void BuyTogether(Match match, SideId of, SideId[]? buyers = null)
    {
        buyers ??= [_rival, TestPartners.OtherRival];
        foreach (SideId buyer in buyers)
        {
            TestBuyouts.Hold(match, buyer, of, TestBuyouts.Buyouts.SharesNeeded / buyers.Length);
        }

        TestLand.RunSeconds(match, TestBuyouts.Buyouts.TwoTeamFinalCallSeconds);
        Assert.Contains(match.OwnerOf(of), buyers);
    }
}
