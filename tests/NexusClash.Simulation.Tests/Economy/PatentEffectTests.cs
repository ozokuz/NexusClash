using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the effects of single Patents do, each in a match in which one Side has been given it.</summary>
public sealed class PatentEffectTests
{
    /// <summary>A rival's Station saves the owner's Kitchen Ore as one of its own would, and a rival's chimney doesn't slow it. The preview of the building says so too.</summary>
    [Fact]
    public void RivalsBuildingsAreGoodNeighboursAndTheirChimneysBotherNobody()
    {
        CardRecord card = TestPatents.Card(TestPatents.First, new WelcomeRivalNeighbours());
        Match match = TestNeighbourhood.OnFlatGround(definitions: TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with { Patents = TestPatents.Patents(card) }));
        EntityId rival = match.AddBuilding(SideId.Orange, TestMatches.OreStation, TestNeighbourhood.East);
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, TestNeighbourhood.West);
        match.GivePatent(TestPatents.First, SideId.Cyan);
        ValueList<NeighbourEffect> forecast = NeighbourhoodForecast.Of(
            TestDeals.Seen(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle, BuildRotation.Deg0);

        BuildingState kitchen = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle));

        Assert.Equal([new GoodNeighbour(rival, ShippedGoods.Ore)], match.GoodNeighboursOf(kitchen));
        Assert.False(match.IsSmoked(kitchen));
        Assert.Contains(new NeighbourEffect(rival, NeighbourEffectKind.HelpsNew, ShippedGoods.Ore), forecast);
        Assert.DoesNotContain(forecast, effect => effect.IsBad);

        // The rival gets nothing out of it, and a chimney of the owner's own still smokes.
        BuildingState theirs = match.GetBuilding(match.AddBuilding(SideId.Orange, TestNeighbourhood.Kitchen, TestNeighbourhood.South));
        Assert.Empty(match.GoodNeighboursOf(theirs));
        match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, TestNeighbourhood.North);
        Assert.True(match.IsSmoked(kitchen));
    }

    /// <summary>A Share its holder has by the clause costs half as much again as another held one; an open one and what anybody else holds cost what they did.</summary>
    [Fact]
    public void AShareItsOwnerHoldsCostsMoreToTake()
    {
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, new RaiseHeldSharePrice(1500))));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 1);
        TestLand.RunSeconds(match, 1);
        SharePrices prices = match.SharePricesOf(SideId.Lime)!.Value;
        Credits raised = new(prices.Open.Hundredths * 3);
        Assert.Equal((prices.Open, prices.Held, raised), (match.SharePriceOf(SideId.Lime, null), match.SharePriceOf(SideId.Lime, SideId.Lime), match.SharePriceOf(SideId.Lime, SideId.Cyan)));

        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.PriceChanged, Buy(prices.Held));
        Assert.Equal(OrderRejection.None, Buy(raised));
        Assert.Equal(raised, before - TestLand.CreditsOf(match, SideId.Orange));

        OrderRejection Buy(Credits most) => TestMatches.Order(match, SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Lime, SideId.Cyan, most)).Rejection;
    }

    /// <summary>Twenty of its own bring what the first does, and the price falls for everybody when they land. What it bought goes first and brings what it always does.</summary>
    [Fact]
    public void WhatTheOwnerMadeSellsAtTheTopPriceAndMovesItLater()
    {
        Match match = OnMarket(new DelaySales(DelaySeconds));
        Market market = match.Market!;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(crystal: 40));
        Credits first = market.EarnedBy(ShippedGoods.Crystal, 1);
        Assert.Equal(OrderRejection.PriceChanged, Sell(20, new Credits((first.Hundredths * 20) + 1)));
        Assert.Equal(new Credits(first.Hundredths * 20), EarnedFrom(match, SideId.Cyan, () => Assert.Equal(OrderRejection.None, Sell(20, new Credits(first.Hundredths * 20)))));
        Assert.Equal((20, first), (market.ShelfOf(ShippedGoods.Crystal), market.EarnedBy(ShippedGoods.Crystal, 1)));

        // Bought ones on top of twenty of its own.
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Crystal, 10));
        Assert.Equal(10, TestDeals.Seen(match, SideId.Cyan).SideOf(SideId.Cyan)!.Books!.Bought.Single(sale => sale.Good == ShippedGoods.Crystal).Amount);
        Credits bought = market.EarnedBy(ShippedGoods.Crystal, 10);
        Assert.Equal(bought + first, EarnedFrom(match, SideId.Cyan, () => TestEconomy.Sell(match, ShippedGoods.Crystal, 11)));
        Assert.Equal(20, market.ShelfOf(ShippedGoods.Crystal));

        TestLand.RunSeconds(match, DelaySeconds + 1);
        Assert.Equal(41, market.ShelfOf(ShippedGoods.Crystal));

        OrderRejection Sell(int amount, Credits least) => TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Cyan, ShippedGoods.Crystal, amount, least)).Rejection;
    }

    /// <summary>Whoever starts with nothing, trades as it likes and has nothing again never has more Credits than before, late sales or not.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TradingInCirclesEarnsNothingWithLateSalesEither(int seed)
    {
        Random random = new(seed);
        Match match = OnMarket(new DelaySales(DelaySeconds));
        DefinitionId[] traded = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        for (int round = 0; round < 20; round++)
        {
            for (int i = 0; i < 8; i++)
            {
                DefinitionId good = traded[random.Next(traded.Length)];
                _ = random.Next(2) == 0 ? TestEconomy.Buy(match, good, random.Next(1, 25)) : TestEconomy.Sell(match, good, random.Next(1, 25));
                TestMatches.RunTicks(match, random.Next(3) == 0 ? random.Next(200) : 0);
            }

            foreach (DefinitionId good in traded)
            {
                TestEconomy.Sell(match, good, TestMatches.GoodsOf(match, SideId.Cyan)[good]);
            }

            Assert.True(TestLand.CreditsOf(match, SideId.Cyan) <= before);
        }
    }

    /// <summary>A rival's sale pays the owner of the brand a tenth, a partner's or its own doesn't, and the Good can't be changed.</summary>
    [Fact]
    public void ARivalPaysATenthOfWhatABrandedGoodBringsIt()
    {
        Match match = OnMarket(MatchFormat.TwoVsTwo, new BrandGood(100));
        SideId partner = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);
        SideId rival = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != partner && side != SideId.Cyan);
        Assert.Equal(OrderRejection.NotOnMarket, Name(match, ShippedGoods.Metal));
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Ore));
        Assert.Equal(OrderRejection.AlreadyNamed, Name(match, ShippedGoods.Wood));
        Assert.Equal(ShippedGoods.Ore, Assert.Single(TestDeals.Seen(match, rival).Cards).Named);

        foreach (SideId seller in (SideId[])[SideId.Cyan, partner, rival])
        {
            TestMatches.SetGoods(match, seller, ShippedGoods.Of(ore: 10));
            Credits all = match.Market!.EarnedBy(ShippedGoods.Ore, 10);
            Credits owner = TestLand.CreditsOf(match, SideId.Cyan);
            Credits share = seller == rival ? new Credits(all.Hundredths / 10) : default;
            Assert.Equal(all - share, match.EarnedBy(seller, ShippedGoods.Ore, 10));
            Assert.Equal(all - share, EarnedFrom(match, seller, () => TestEconomy.Sell(match, ShippedGoods.Ore, 10, seller)));
            Assert.Equal(seller == SideId.Cyan ? all : share, TestLand.CreditsOf(match, SideId.Cyan) - owner);
        }
    }

    /// <summary>A Kitchen without Ore makes its Soup of Wood alone while Wood stands in, and only a Raw resource can. Another one only after a while.</summary>
    [Fact]
    public void TheNamedRawResourceStandsInForOneThatIsMissing()
    {
        CardRecord card = TestPatents.Card(TestPatents.First, new ReplaceRawGoods(20));
        Match match = TestNeighbourhood.OnFlatGround(definitions: TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with { Patents = TestPatents.Patents(card) }));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 9, ore: 1));
        TestMatches.RunTicks(match, 3 * TestNeighbourhood.CycleTicks);
        Assert.Equal((8, 0), (Stock(ShippedGoods.Wood), Stock(ShippedGoods.Ore)));

        Assert.Equal(OrderRejection.NotARawResource, Name(match, ShippedGoods.Metal));
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.NamingWait, Name(match, ShippedGoods.Ore));

        // Two Wood each.
        TestMatches.RunTicks(match, 6 * TestNeighbourhood.CycleTicks);
        Assert.Equal((0, 5), (Stock(ShippedGoods.Wood), Stock(ShippedGoods.Crystal)));
        TestLand.RunSeconds(match, 20);
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Ore));

        int Stock(DefinitionId good) => TestMatches.GoodsOf(match, SideId.Cyan)[good];
    }

    /// <summary>A chosen Factory lets its crew go and works on; a Strike on it ends and none can hit it again. Only so many can be chosen, and the choice goes to whoever buys the owner.</summary>
    [Fact]
    public void AChosenFactoryRunsWithoutPeopleAndTheyCantStopIt()
    {
        CrewRecord crew = new() { Members = [new CrewMemberRecord(TestMatches.Worker, 1f)] };
        MatchDefinitions from = TestLand.Definitions(economy: TestSchemes.Economy with { Patents = TestPatents.Patents(TestPatents.Card(TestPatents.First, new RunWithoutCrew(1))) });
        Match match = TestLand.OnFlatGround(
            definitions: from.With(buildings: [.. from.Buildings.Select(building => building.Id == TestMatches.MetalFactory ? building with { Places = 2, Crew = crew } : building)]), format: MatchFormat.FreeForAllThree);
        match.GivePatent(TestPatents.First, SideId.Cyan);
        EntityId factory = TestSchemes.Factory(match, SideId.Cyan, Vector3.Zero);
        EntityId other = TestSchemes.Factory(match, SideId.Cyan, new Vector3(8f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(3f, 0f, 0f));
        TestOrders.For(match, MatchOrderKind.Crew, [worker], factory);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 5f));
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Orange, TestSchemes.Stop, factory));
        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds + 1);
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(factory)));

        Assert.Equal(OrderRejection.NoSuchPatent, Choose(SideId.Orange, factory, true));
        Assert.Equal(OrderRejection.None, Choose(SideId.Cyan, factory, true));

        Assert.Equal((1f, 0), (match.WorkSpeedOf(match.GetBuilding(factory)), match.UnitsInside.Count));
        TestSchemes.Give(match, SideId.Lime, TestSchemes.Halt);
        Assert.Equal(OrderRejection.RunsByItself, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, factory));
        Assert.Equal(OrderRejection.NoMoreBuildings, Choose(SideId.Cyan, other, true));

        TestBuyouts.BuyOut(match, SideId.Orange, SideId.Cyan);
        Assert.Equal(1f, match.WorkSpeedOf(match.GetBuilding(factory)));
        Assert.Equal(OrderRejection.None, Choose(SideId.Orange, factory, false));
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(factory)));

        OrderRejection Choose(SideId side, EntityId building, bool isChosen) => TestMatches.Order(match, side, MatchOrder.ChooseBuilding(side, TestPatents.First, building, isChosen)).Rejection;
    }

    /// <summary>Its owner is sent the next Trader and contracts early and can run at once. A rival is sent nothing of it, not even how many ran, and hears of the same Trader and contracts when everybody does.</summary>
    [Fact]
    public void TheOwnerHearsOfTradersAndContractsBeforeTheOthers()
    {
        const int HeadStart = 3;
        CardRecord card = TestPatents.Card(TestPatents.First, new HearNewsEarly(HeadStart));
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.Definitions(economy => economy with { Traders = TestDeals.Traders, Patents = TestPatents.Patents(card), StockpileRoom = 1000 }));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        EntityId cyan = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(8f, 0f, 8f));
        EntityId orange = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-8f, 0f, 8f));

        // The board opens and the first Trader is announced at 2 s; both are known from the start.
        TestMatches.RunTicks(match, 2);
        MarketView early = Market(SideId.Cyan);
        TraderVisit visit = early.Trader!;
        ComingContract[] coming = [.. early.ComingContracts];
        Assert.Equal((TestDeals.Contracts.Offers, 0), (coming.Length, early.Contracts.Count));
        Assert.Equal((null, 0, 0), (Market(SideId.Orange).Trader, Market(SideId.Orange).ComingContracts.Count, Market(SideId.Orange).Ticker.Count));
        Assert.Equal(OrderRejection.InvalidTarget, Join(SideId.Orange, orange));
        Assert.Equal(OrderRejection.None, Join(SideId.Cyan, cyan));
        Assert.Equal((1, 0), (Market(SideId.Cyan).SentToTrader.Count, Market(SideId.Orange).SentToTrader.Count));

        TestLand.RunSeconds(match, TestDeals.Contracts.OpensAtSeconds);
        MarketView told = Market(SideId.Orange);
        Assert.Equal((visit, SideId.Cyan), (told.Trader, Assert.Single(told.SentToTrader).Side));
        Assert.Single(told.Ticker.OfType<TraderAnnounced>());
        Assert.Equal(coming.Select(contract => (contract.Good, contract.Amount, contract.Each)), told.Contracts.Select(contract => (contract.Good, contract.Amount, contract.Each)));

        // The board fills again a while after a signature.
        TestDeals.Sign(match, SideId.Orange);
        TestLand.RunSeconds(match, TestDeals.Contracts.RefillSeconds - HeadStart - 1);
        Assert.Empty(Market(SideId.Cyan).ComingContracts);
        TestLand.RunSeconds(match, 2);
        ComingContract next = Assert.Single(Market(SideId.Cyan).ComingContracts);
        Assert.Empty(Market(SideId.Orange).ComingContracts);
        TestLand.RunSeconds(match, HeadStart);
        Assert.Equal((next.Good, next.Amount), (match.Contracts[^1].Good, match.Contracts[^1].Amount));

        MarketView Market(SideId side) => TestDeals.Seen(match, side).Market!;
        OrderRejection Join(SideId side, EntityId worker) => TestMatches.Order(match, side, MatchOrder.JoinRace(side, [worker], visit.Id)).Rejection;
    }

    /// <summary>A folded building keeps its Claim, its crew and what it is, works again on the new place, and its Side's people there step off. Only its Side is told where it goes.</summary>
    [Fact]
    public void AFoldedBuildingOpensAgainWhereItsSideWantsIt()
    {
        Match match = WithFolding();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, Vector3.Zero);
        EntityId idle = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _foldTo);
        TestMatches.RunTicks(match, 1);
        (int claims, Credits credits) = (match.ClaimsInUseOf(SideId.Cyan), TestLand.CreditsOf(match, SideId.Cyan));

        Assert.Equal(OrderRejection.None, Fold(match, SideId.Cyan, factory, _foldTo));
        TestMatches.RunTicks(match, 1);
        BuildingView mine = Seen(match, SideId.Cyan, factory);
        BuildingView theirs = Seen(match, SideId.Orange, factory);
        Assert.Equal((PlaceAt(match, _foldTo), true, null), (mine.Folding!.To, theirs.Folding!.SecondsLeft > 0f, theirs.Folding.To));
        Assert.Equal(OrderRejection.NotOperational, Fold(match, SideId.Cyan, factory, _foldTo));
        TestLand.RunSeconds(match, FoldSeconds + 1);

        BuildingState moved = match.GetBuilding(factory);
        Assert.Equal((PlaceAt(match, _foldTo), false, claims, credits), (moved.Placement, moved.Works.IsClosed, match.ClaimsInUseOf(SideId.Cyan), TestLand.CreditsOf(match, SideId.Cyan)));
        Assert.Null(Seen(match, SideId.Cyan, factory).Folding);
        TestLand.RunSeconds(match, 2);
        Assert.False(match.Pathfinder.TryFindNearestPoint(moved.Position, out Vector3 beside) && Vector3.Distance(beside, moved.Position) < 1f);
        Assert.True(Vector3.Distance(match.GetUnit(idle).Position, moved.Position) > 1.5f);
        Assert.Equal(OrderRejection.None, Fold(match, SideId.Cyan, factory, Vector3.Zero));
    }

    /// <summary>The new place isn't kept for it: one that a rival stakes and builds on meanwhile sends it back to where it was.</summary>
    [Fact]
    public void AFoldedBuildingWhosePlaceIsTakenOpensWhereItWas()
    {
        Match match = WithFolding();
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, Vector3.Zero);
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, _foldTo);
        BuildPlacement before = match.GetBuilding(factory).Placement;
        Assert.Equal(OrderRejection.None, Fold(match, SideId.Cyan, factory, _foldTo));

        Assert.Equal(OrderRejection.None, TestLand.Stake(match, worker, TestMatches.Shed, _foldTo).Rejection);
        TestLand.RunSeconds(match, (FoldSeconds * 2) + 1);

        Assert.Equal((before, false), (match.GetBuilding(factory).Placement, match.GetBuilding(factory).Works.IsClosed));
        Assert.Equal(OrderRejection.BlockedByBuilding, Fold(match, SideId.Cyan, factory, _foldTo));
        EntityId rival = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, -_foldTo);
        Assert.Equal(OrderRejection.NoSuchPatent, Fold(match, SideId.Orange, rival, new Vector3(0f, 0f, 9f)));
    }

    /// <summary>A Keyframe taken with a Good named, a factory chosen, a sale on its way, news only one Side has heard and a folded building plays on just the same.</summary>
    [Fact]
    public void AKeyframeKeepsWhatPatentsAreInTheMiddleOf()
    {
        CardRecord card = TestPatents.Card(
            TestPatents.First, new ReplaceRawGoods(20), new RunWithoutCrew(1), new DelaySales(DelaySeconds), new HearNewsEarly(3), new FoldBuildings(FoldSeconds));
        Match match = Start();
        match.GivePatent(TestPatents.First, SideId.Cyan);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, Vector3.Zero);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.ChooseBuilding(SideId.Cyan, TestPatents.First, factory, true)).Rejection);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 10));
        Assert.Equal(OrderRejection.None, Fold(match, SideId.Cyan, factory, _foldTo));
        Assert.NotEmpty(TestDeals.Seen(match, SideId.Cyan).Market!.ComingContracts);

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestLand.RunSeconds(match, 12);
        Match restored = Start();
        restored.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, restored.ComputeStateHash());
        TestLand.RunSeconds(restored, 12);

        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
        Assert.Equal(PlaceAt(match, _foldTo), restored.GetBuilding(factory).Placement);

        Match Start() => TestDeals.OnFlatGround(definitions: TestDeals.Definitions(economy => economy with { Patents = TestPatents.Patents(card) }));
    }

    private const int FoldSeconds = 4;

    private static readonly Vector3 _foldTo = new(9f, 0f, 0f);

    private static Match WithFolding()
    {
        Match match = TestLand.OnFlatGround(definitions: TestLand.Definitions(economy: TestEconomy.Economy with { Patents = TestPatents.Patents(TestPatents.Card(TestPatents.First, new FoldBuildings(FoldSeconds))) }));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        return match;
    }

    private static BuildPlacement PlaceAt(Match match, Vector3 at) => match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.MetalFactory), at);

    private static OrderRejection Fold(Match match, SideId side, EntityId building, Vector3 to) => TestMatches.Order(match, side, MatchOrder.MoveBuilding(side, building, PlaceAt(match, to))).Rejection;

    private static BuildingView Seen(Match match, SideId side, EntityId building) => TestDeals.Seen(match, side).Buildings.Single(each => each.Id == building);

    private const int DelaySeconds = 6;

    private static Match OnMarket(params CardEffect[] effects) => OnMarket(MatchFormat.OneVsOne, effects);

    /// <summary>A match in which Cyan has the Patent, everybody has 5000 Credits, and only trades move a price.</summary>
    private static Match OnMarket(MatchFormat format, params CardEffect[] effects)
    {
        Match match = TestPatents.OnFlatGround(format, TestPatents.Patents(TestPatents.Card(TestPatents.First, effects)), economy => economy with { ShelfDriftPerMille = 0 });
        match.GivePatent(TestPatents.First, SideId.Cyan);
        return match;
    }

    private static OrderRejection Name(Match match, DefinitionId good) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.NameGood(SideId.Cyan, match.CardsInPlay.Single(card => card.Target.Side == SideId.Cyan).Id, good)).Rejection;

    private static Credits EarnedFrom(Match match, SideId side, Action sale)
    {
        Credits before = TestLand.CreditsOf(match, side);
        sale();
        return TestLand.CreditsOf(match, side) - before;
    }
}
