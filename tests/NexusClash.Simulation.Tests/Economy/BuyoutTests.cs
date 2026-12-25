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
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Final Calls, what a buyout moves and what it leaves, and how a match won by buyouts ends.</summary>
public sealed class BuyoutTests
{
    private static readonly SideId[] _sides = [SideId.Cyan, SideId.Orange, SideId.Lime];

    /// <summary>Final Calls of 10 s, then 5, then 4.</summary>
    private static BuyoutRecord ShorterCalls { get; } = TestBuyouts.Buyouts with { NextCallPerMille = 500, LeastFinalCallSeconds = 4 };

    /// <summary>Two Sides hold five Shares of each other and take the sixth in one tick. The one whose Order came first buys the other, whose own Final Call is gone with its Shares.</summary>
    [Theory]
    [InlineData(SideId.Cyan, SideId.Orange)]
    [InlineData(SideId.Orange, SideId.Cyan)]
    public void OfTwoSidesThatBuyEachOtherInTheSameTickTheFirstToRingTheBellDoes(SideId first, SideId second)
    {
        Match match = TestBuyouts.OnFlatGround();
        TestBuyouts.Hold(match, first, second, 5);
        TestBuyouts.Hold(match, second, first, 5);
        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        match.Submit(first, MatchOrder.BuyShare(first, second, null, Credits.Of(5000)));
        match.Submit(second, MatchOrder.BuyShare(second, first, null, Credits.Of(5000)));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(2, match.FinalCalls.Count);
        Assert.Equal(match.FinalCalls[0].EndsAt, match.FinalCalls[1].EndsAt);

        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);

        Assert.Equal((second, first), Assert.Single(match.Buyouts.Select(buyout => (buyout.Side, buyout.Buyer))));
        Assert.Empty(match.FinalCalls);
        Assert.Equal((10, 10), (match.SharesOf(first)!.HeldBy(first), match.SharesOf(second)!.HeldBy(first)));
        Assert.False(match.IsDefeated(first));
    }

    /// <summary>To stop a Final Call on a Side worth nothing costs next to nothing, so each one that others stop leaves less time to stop the next, down to a least time. Other Sides keep the full one.</summary>
    [Fact]
    public void EachFinalCallThatIsStoppedMakesTheNextOnThatSideShorter()
    {
        Match match = TestBuyouts.OnFlatGround(economy: TestBuyouts.Economy with { Buyouts = ShorterCalls });
        double[] lengths = new double[3];
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        for (int i = 0; i < lengths.Length; i++)
        {
            lengths[i] = LengthOfCallOn(match, SideId.Orange);
            Take(match, SideId.Orange, SideId.Orange, SideId.Cyan);
            Take(match, SideId.Cyan, SideId.Orange, SideId.Orange);
        }

        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 6);

        Assert.Equal([10d, 5d, 4d], lengths);
        Assert.Equal(10d, LengthOfCallOn(match, SideId.Lime));
    }

    /// <summary>The shortest clock doesn't start again: whoever is a little faster each time than the shortest call and the wait together would otherwise hold a buyer off until the bell.</summary>
    [Fact]
    public void ABuyerThatKeepsComingBackGetsTheSideInTheEnd()
    {
        Match match = TestBuyouts.OnFlatGround(economy: TestBuyouts.Economy with { Buyouts = ShorterCalls });
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        for (int i = 0; i < 10 && !match.IsBranch(SideId.Orange); i++)
        {
            TestLand.RunSeconds(match, 1);
            if (!match.IsBranch(SideId.Orange))
            {
                Take(match, SideId.Orange, SideId.Orange, SideId.Cyan);
                Take(match, SideId.Cyan, SideId.Orange, SideId.Orange);
            }
        }

        Assert.Equal(SideId.Cyan, match.OwnerOf(SideId.Orange));
    }

    /// <summary>A buyer that sells a Share and has it bought back, by itself or by its partner, gets no shorter Final Call for it.</summary>
    [Fact]
    public void ABuyerCantShortenItsOwnFinalCall()
    {
        Match match = TestBuyouts.OnFlatGround(MatchFormat.TwoVsTwo, economy: TestBuyouts.Economy with { Buyouts = ShorterCalls with { LeastFinalCallSeconds = 1 } });
        TestBuyouts.Hold(match, SideId.Cyan, TestPartners.Rival, 6);
        double length = LengthOfCallOn(match, TestPartners.Rival);
        foreach (SideId buyer in (SideId[])[TestPartners.Partner, SideId.Cyan])
        {
            Assert.Equal(OrderRejection.None, TestShares.Sell(match, SideId.Cyan, TestPartners.Rival));
            Assert.Empty(match.FinalCalls);
            Take(match, buyer, TestPartners.Rival, null);
            Assert.Equal(length, LengthOfCallOn(match, TestPartners.Rival));
        }
    }

    [Fact]
    public void ABuyoutPaysTheOtherHoldersAndMakesNoCreditsAndNoShares()
    {
        Match match = TestBuyouts.OnFlatGround();
        TestBuyouts.Hold(match, SideId.Lime, SideId.Orange, 2);
        TestBuyouts.Hold(match, SideId.Orange, SideId.Lime, 1);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 4);
        for (int i = 0; i < 2; i++)
        {
            TestLand.RunSeconds(match, TestShares.WaitSeconds);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Cyan, SideId.Orange, SideId.Orange));
        }

        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 1);
        Credits lime = TestLand.CreditsOf(match, SideId.Lime);
        long all = _sides.Sum(side => TestLand.CreditsOf(match, side).Hundredths);
        Credits plain = TestShares.PriceOf(match, SideId.Orange, null);

        TestLand.RunSeconds(match, 1);

        Assert.True(match.IsBranch(SideId.Orange));
        Assert.Equal(lime + (plain * 2), TestLand.CreditsOf(match, SideId.Lime));
        Assert.Equal(all, new[] { SideId.Cyan, SideId.Lime }.Sum(side => TestLand.CreditsOf(match, side).Hundredths));
        Assert.Equal(10, match.SharesOf(SideId.Orange)!.HeldBy(SideId.Cyan));
        Assert.Equal((1, 0), (match.SharesOf(SideId.Lime)!.HeldBy(SideId.Cyan), match.SharesOf(SideId.Lime)!.HeldBy(SideId.Orange)));
        Assert.All(_sides, side => Assert.Equal(SideShares.Total, match.SharesOf(side)!.Holders.Count));
        Assert.Equal(OrderRejection.InvalidOrder, TestShares.Buy(match, SideId.Lime, SideId.Orange, SideId.Cyan));

        // Nor can its owner sell the ten Shares for new Credits.
        Credits owner = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, SideId.Cyan, MatchOrder.SellShare(SideId.Cyan, SideId.Orange, default)).Rejection);
        Assert.Equal(owner, TestLand.CreditsOf(match, SideId.Cyan));
    }

    /// <summary>The Branch keeps its Goods, its room and its Upkeep. Its Credits and Claims are its owner's, and count there once.</summary>
    [Fact]
    public void ABranchWorksForItsOwnerFromAStockpileOfItsOwn()
    {
        Match match = TestBuyouts.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(12f, 0f, 12f));
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-12f, 0f, -12f));
        for (int i = 0; i < 4; i++)
        {
            match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(i * 2f, 0f, 16f));
        }

        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);
        Assert.Equal((2 * TestLand.OpeningClaims, 2), (match.ClaimsOf(SideId.Cyan), match.ClaimsInUseOf(SideId.Cyan)));

        TestEconomy.RunToSettlement(match);
        TestDebt.Give(match, SideId.Cyan, 1000, ShippedGoods.Of(wood: 30));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 30));
        TestLand.RunSeconds(match, 1);
        WorthBreakdown worth = match.WorthOf(SideId.Cyan)!.Value;
        Assert.Equal(Credits.Of(1000), worth.Credits);
        Assert.Equal(Credits.Of(200), worth.Claims);
        // Two Warehouses of 40 Wood at half of 10 each, and 60 Wood sold in one go: the second 30 bring less than the first.
        Assert.Equal(Credits.Of(400), worth.Buildings);
        Assert.Equal(match.Market!.EarnedBy(ShippedGoods.Wood, 60), worth.Stockpile);
        Assert.Null(match.WorthOf(SideId.Orange));

        Credits earned = match.Market.EarnedBy(ShippedGoods.Wood, 10);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Orange, ShippedGoods.Wood, 10)).Rejection);
        Assert.Equal(Credits.Of(1000) + earned, TestLand.CreditsOf(match, SideId.Cyan));

        TestEconomy.RunToSettlement(match);
        Assert.Equal((30, 18), (TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood], TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]));
    }

    /// <summary>At its owner's Debt limit a part of what a Branch brings in is sold, out of the Branch's own Stockpile.</summary>
    [Fact]
    public void WhatABranchDeliversIsSoldForItsOwnersDebt()
    {
        Match match = TestBuyouts.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(9.5f, 0f, 0.5f));
        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, match.GetBuilding(station).Position + new Vector3(0f, 0f, 2.2f));
        match.SetWorkerCargo(worker, ShippedGoods.Wood, 9);
        TestDebt.Give(match, SideId.Cyan, -5000, ShippedGoods.Of(wood: 10));
        TestMatches.SetGoods(match, SideId.Orange, []);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.DeliverCargo, SideId.Orange, [worker], station)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(worker), 5f));

        Assert.Equal((10, 6), (TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood], TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]));
        Assert.True(TestLand.CreditsOf(match, SideId.Cyan) > Credits.Of(-5000));
    }

    [Fact]
    public void ABranchTakesOrdersFromItsOwnerOnlyAndGetsNothingNew()
    {
        Match match = TestBuyouts.OnFlatGround();
        EntityId warehouse = match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(12f, 0f, 12f));
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, Vector3.Zero);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 60));
        var sale = MatchOrder.SellGood(SideId.Orange, ShippedGoods.Wood, 1);
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Cyan, sale).Rejection);

        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);

        Assert.Equal(OrderRejection.SideDefeated, TestMatches.Order(match, SideId.Orange, sale).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Lime, sale).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, sale).Rejection);
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, TestLand.StakeOrder(match, worker, TestLand.Warehouse, Vector3.Zero)).Rejection);
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, MatchOrder.Surrender(SideId.Orange)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Orange, warehouse)).Rejection);

        // The Branch goes along when its owner is bought.
        TestBuyouts.BuyOut(match, SideId.Lime, SideId.Cyan);
        Assert.Equal([SideId.Cyan, SideId.Orange, SideId.Lime], match.Control.SidesOf(SideId.Lime));
        Assert.Empty(match.Control.SidesOf(SideId.Cyan));
    }

    /// <summary>A loan is brought back, a contract is off for nothing, and trades over the fence and places in a race are gone. The Branch signs, borrows and watches no more.</summary>
    [Fact]
    public void ABuyoutEndsTheDealsOfTheSide()
    {
        Match match = TestDeals.OnFlatGround(format: MatchFormat.FreeForAllThree, definitions: TestBuyouts.WithDeals());
        foreach (SideId side in MatchFormats.Sides(MatchFormat.FreeForAllThree))
        {
            TestDebt.Give(match, side, 5000, ShippedGoods.Of(wood: 50, ore: 50));
        }

        var kitchenAt = new Vector3(10.5f, 0f, 10.5f);
        EntityId kitchen = match.AddBuilding(SideId.Orange, TestNeighbourhood.Kitchen, kitchenAt);
        EntityId station = match.AddBuilding(SideId.Lime, TestMatches.Station, kitchenAt - new Vector3(3f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestDeals.Office, new Vector3(-8f, 0f, -8f));
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, new Vector3(4f, 0f, -4f));
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 5);
        Assert.True(TestMatches.RunUntil(match, () => match.Trader != null, 60f));
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);

        Contract contract = TestDeals.Sign(match, SideId.Orange);
        var borrow = MatchOrder.BorrowGood(SideId.Orange, ShippedGoods.Ore);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, borrow).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.WatchRival(SideId.Orange, SideId.Lime)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.JoinRace(SideId.Orange, [worker], match.Trader!.Id)).Rejection);
        Assert.True(TestMatches.Order(match, SideId.Lime, MatchOrder.AgreeFence(SideId.Lime, station, kitchen, ShippedGoods.Wood)).Succeeded);
        Assert.NotEmpty(match.Fences);

        int ore = 0;
        while (!match.IsBranch(SideId.Orange))
        {
            ore = TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Ore];
            TestMatches.RunTicks(match, 1);
            Assert.True(match.Tick < 120 * TickRate.TicksPerSecond);
        }

        Assert.Null(match.ContractOf(SideId.Orange));
        Assert.DoesNotContain(match.Contracts, offer => offer.Id == contract.Id && offer.Side != null);
        Assert.Null(match.DeskOf(SideId.Orange)!.Loan);
        Assert.Null(match.DeskOf(SideId.Orange)!.Watched);

        // The Kitchen may have used one more in that tick.
        Assert.InRange(ore - TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Ore], TestDeals.Brokerage.LoanAmount, TestDeals.Brokerage.LoanAmount + 1);
        Assert.Empty(match.Fences);
        Assert.Null(match.RaceOf(worker));
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, SideId.Cyan, borrow).Rejection);
    }

    /// <summary>A Hero is one of the Side's people like any other: one that is away at a Deposit comes back to the Branch, with what it fetched, and obeys the owner.</summary>
    [Fact]
    public void AHeroThatIsAwayComesBackToTheBranch()
    {
        MatchStartSettings settings = new(MatchFormat.FreeForAllThree, 7)
        {
            Mode = TestEconomy.Mode.Id,
            MapSize = new(48f, 48f),
            Factions = [TestFactions.Clankers, ShippedCinderhoard.Id, TestFactions.Clankers],
            FogOfWar = false,
        };
        EconomyRecord economy = TestBuyouts.Economy with { SettlementSeconds = 1000 };
        Match match = new(settings, ShippedDefinitions.Create().With(modes: TestEconomy.Definitions(economy).Modes), TestMaps.FlatPathfinder(48, 48));
        foreach (SideId side in MatchFormats.Sides(MatchFormat.FreeForAllThree))
        {
            TestDebt.Give(match, side, 5000, []);
        }

        TestLand.RunSeconds(match, 1);
        EntityId hero = match.SpawnUnit(SideId.Orange, ShippedHeroes.Vexarra, Vector3.Zero);
        EntityId wood = match.AddDeposit(ShippedGoods.Wood, new Vector3(12f, 0f, 0f), 100);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 1);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: wood);
        Assert.True(TestMatches.RunUntil(match, () => match.IsBranch(SideId.Orange), 2f));
        Assert.False(match.TryGetUnit(hero, out _));

        Assert.True(TestMatches.RunUntil(match, () => match.TryGetUnit(hero, out _), 10f));
        Assert.Equal(100 - match.GetDeposit(wood).RemainingYield, TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Move, SideId.Orange, [hero]) with { Point = new Vector3(3f, 0f, 0f) }).Succeeded);
    }

    /// <summary>During a Final Call giving up hands everything to the buyer; at any other time the base goes, and so does the Side from everybody's Shares. An HQ decides nothing.</summary>
    [Fact]
    public void WhoSurrendersInAFinalCallIsBoughtAtOnce()
    {
        Match match = TestBuyouts.OnFlatGround(MatchFormat.FreeForAllFour);
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(12f, 0f, 12f));
        match.AddBuilding(SideId.Lime, TestLand.Warehouse, new Vector3(-12f, 0f, 12f));
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, hq)).Succeeded);
        Assert.Equal(0, match.CountFinishedHqs(SideId.Orange));
        Assert.False(match.IsDefeated(SideId.Orange));

        TestBuyouts.Hold(match, SideId.Lime, SideId.Cyan, 2);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 1);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange));
        Assert.Equal(SideId.Cyan, match.OwnerOf(SideId.Orange));

        TestMatches.Order(match, SideId.Lime, MatchOrder.Surrender(SideId.Lime));
        Assert.True(match.IsOutOfPlay(SideId.Lime));
        Assert.DoesNotContain(match.Buildings, building => building.Side == SideId.Lime && building.IsAlive);
        Assert.Equal((6, 0), (match.SharesOf(SideId.Cyan)!.Open, match.SharesOf(SideId.Lime)!.HeldBy(SideId.Cyan)));
        Assert.False(match.Outcome.IsOver);

        TestMatches.Order(match, SideId.Magenta, MatchOrder.Surrender(SideId.Magenta));
        Assert.Equal((new TeamId(0), MatchEndReason.Surrendered), (match.Outcome.WinningTeam, match.Outcome.EndReason));
    }

    [Fact]
    public void TheClosingBellPlacesTheSidesByWorthAndATakenShareGetsCheaperTowardsIt()
    {
        Match match = TestBuyouts.OnFlatGround(economy: TestBuyouts.Economy with
        {
            Shares = TestShares.Shares with { LatePrices = [new LateSharePriceRecord(20, 1500), new LateSharePriceRecord(30, 1000)] },
            Buyouts = TestBuyouts.Buyouts with { ClosingBellSeconds = 40 },
        });
        TestDebt.Give(match, SideId.Cyan, 1000, []);
        TestDebt.Give(match, SideId.Lime, 9000, []);
        int[] held = new int[3];
        for (int i = 0; i < 3; i++)
        {
            TestLand.RunSeconds(match, 10);
            SharePrices prices = match.SharePricesOf(SideId.Lime)!.Value;
            held[i] = (int)(prices.Held.Hundredths * 100 / prices.Open.Hundredths);
        }

        Assert.Equal([200, 150, 100], held);
        TestLand.RunSeconds(match, 9);

        Assert.Equal((true, new TeamId(2), MatchEndReason.ClosingBell), (match.Outcome.IsOver, match.Outcome.WinningTeam, match.Outcome.EndReason));
        Assert.Equal([SideId.Cyan, SideId.Orange], match.Outcome.DefeatGroups.Select(group => Assert.Single(group)));
        Assert.Equal(40 * TickRate.TicksPerSecond, match.Tick);
    }

    /// <summary>The owner sees with its Branch and knows its Goods, over the wire too. Whoever was bought watches as a Spectator.</summary>
    [Fact]
    public void AnOwnerIsSentWhatItsBranchSeesAndHas()
    {
        Match match = TestBuyouts.OnFlatGround(fogOfWar: true);
        var place = new Vector3(18f, 0f, 18f);
        EntityId warehouse = match.AddBuilding(SideId.Orange, TestLand.Warehouse, place);
        EntityId visitor = match.SpawnUnit(SideId.Lime, TestMatches.Worker, place - new Vector3(4f, 0f, 0f));
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, -place);
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, place - new Vector3(0f, 0f, 4f));
        TestMatches.RunTicks(match, 1);
        MatchView before = Decoded(match, SideId.Cyan);
        Assert.False(before.TryGetBuilding(warehouse, out _));
        Assert.Null(before.SideOf(SideId.Orange)!.Goods);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        FinalCall call = Assert.Single(Decoded(match, SideId.Lime).Buyouts!.FinalCalls);
        Assert.Equal((SideId.Orange, SideId.Cyan), (call.Side, call.Buyer));

        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);

        MatchView owner = Decoded(match, SideId.Cyan);
        SideView branch = owner.SideOf(SideId.Orange)!;
        Assert.Equal((SideId.Cyan, new TeamId(0), true), (branch.Owner, branch.Team, branch.IsDefeated));
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Orange), branch.Goods);
        Assert.Equal([SideId.Cyan, SideId.Orange], owner.Controlled);
        Assert.True(owner.TryGetBuilding(warehouse, out BuildingView building) && !building.IsRemembered);
        Assert.True(owner.TryGetUnit(visitor, out _));
        Assert.Equal((SideId.Orange, SideId.Cyan), Assert.Single(owner.Buyouts!.Done.Select(buyout => (buyout.Side, buyout.Buyer))));
        Assert.Null(Decoded(match, SideId.Lime).SideOf(SideId.Orange)!.Goods);
        Assert.True(Decoded(match, SideId.Orange).Viewer.IsSpectator);
    }

    /// <summary>A Replay gives each Order from the Seat that gave it, so an owner's Orders for its Branch play again.</summary>
    [Fact]
    public void AReplayPlaysTheOrdersAnOwnerGaveForItsBranch()
    {
        EconomyRecord rich = TestBuyouts.Economy with { OpeningCredits = 5000 };
        Match match = Fresh();
        ReplayRecorder recorder = new(match);
        while (!match.IsBranch(SideId.Orange))
        {
            if (match.ShareWaitOf(SideId.Cyan, SideId.Orange) == 0 && match.SharesOf(SideId.Orange)!.HeldBy(SideId.Cyan) < 6)
            {
                match.Submit(SideId.Cyan, MatchOrder.BuyShare(SideId.Cyan, SideId.Orange, null, Credits.Of(5000)));
            }

            recorder.Record(match.Step());
            Assert.True(match.Tick < 60 * TickRate.TicksPerSecond);
        }

        match.Submit(SideId.Cyan, MatchOrder.SetSellLine(SideId.Orange, ShippedGoods.Wood, 5, Credits.Of(1)));
        recorder.Record(match.Step());
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(recorder.Finish(new ReplayHeader(1, 1, "test", 0, [], match.Tick, false, null, MatchEndReason.None))));

        Match again = Fresh();
        var orders = new RecordedOrderSource(replay);
        while (again.Tick < match.Tick)
        {
            again.Step([orders]);
        }

        Assert.NotNull(again.MarketLinesOf(SideId.Orange)!.Of(ShippedGoods.Wood).Sell);
        Assert.Equal(match.ComputeStateHash(), again.ComputeStateHash());

        Match Fresh() => TestLand.OnFlatGround(definitions: TestLand.Definitions(economy: rich), format: MatchFormat.FreeForAllThree);
    }

    private static MatchView Decoded(Match match, SideId viewer) => MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(viewer)), [])).View;

    /// <summary>Has <paramref name="buyer"/> buy a Share of <paramref name="of"/> from <paramref name="holder"/> as soon as it may, with 5000 Credits.</summary>
    private static void Take(Match match, SideId buyer, SideId of, SideId? holder)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.ShareWaitOf(buyer, of) == 0, TestShares.WaitSeconds + 1));
        TestDebt.Give(match, buyer, 5000, []);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, buyer, of, holder));
    }

    private static double LengthOfCallOn(Match match, SideId side) =>
        System.Math.Round((match.FinalCalls.Single(call => call.Side == side).EndsAt - match.Tick) / (double)TickRate.TicksPerSecond, 1);
}
