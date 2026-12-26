using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Patents in play: what they change and for whom, how two of them combine, licences, and what becomes of both when their owner is bought.</summary>
public sealed class PatentTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    private static readonly CardEffect _freeOre = new WaiveInputs(ShippedGoods.Metal, [ShippedGoods.Ore]);

    /// <summary>The owner's Factories, and those of its Branches, go on without the Good; a rival's stop.</summary>
    [Fact]
    public void AWaivedGoodIsNotNeededByTheOwnerAndItsBranches()
    {
        Match match = With(_freeOre);
        TestPatents.Win(match, SideId.Cyan);
        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Lime);
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Lime, SideId.Orange])
        {
            TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 40));
            match.AddBuilding(side, TestMatches.MetalFactory, new Vector3(-14f + (14f * (int)side), 0f, 8f));
        }

        TestLand.RunSeconds(match, 9);

        Assert.Equal((2, 2, 0), (MetalOf(match, SideId.Cyan), MetalOf(match, SideId.Lime), MetalOf(match, SideId.Orange)));
    }

    /// <summary>Debt of 50 costs a tenth each settlement and counts twice; half of each with the Patent. It never counts for less than what is owed, or a Side would get richer by borrowing.</summary>
    [Fact]
    public void HalfTheInterestAndHalfTheDebtInTheWorthButNeverLessThanIsOwed()
    {
        Match match = With(new LowerSideCost(LoweredCost.Interest, 500), new LowerSideCost(LoweredCost.DebtInWorth, 250));
        TestPatents.Win(match, SideId.Cyan);
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Orange])
        {
            TestDebt.Give(match, side, -50, ShippedGoods.Of(crystal: 20));
        }

        TestLand.RunSeconds(match, 1);
        Assert.Equal((Credits.Of(50), Credits.Of(100)), (match.WorthOf(SideId.Cyan)!.Value.DebtTaken, match.WorthOf(SideId.Orange)!.Value.DebtTaken));
        TestEconomy.RunToSettlement(match);
        Assert.Equal((new Credits(-5250), new Credits(-5500)), (TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Orange)));
    }

    /// <summary>A Worker that ran out of Deposits goes back to work when its Side gets the Patent, and stops when somebody builds on the spot.</summary>
    [Fact]
    public void WorkersGoOnAtAnEmptyDepositButSlowerAndOnlyTheOwners()
    {
        Match match = With(new DigEmptyDeposits(500));
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Orange])
        {
            Vector3 at = new(0f, 0f, side == SideId.Cyan ? -14f : 14f);
            EntityId station = match.AddBuilding(side, TestMatches.OreStation, at);
            match.AddDeposit(ShippedGoods.Ore, at + new Vector3(6f, 0f, 0f), 10);
            EntityId worker = match.SpawnUnit(side, TestMatches.Worker, at + new Vector3(4f, 0f, 0f));
            TestMatches.SetGoods(match, side, []);
            Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        }

        TestLand.RunSeconds(match, 20);
        Assert.Equal((10, 10), (OreOf(match, SideId.Cyan), OreOf(match, SideId.Orange)));

        TestPatents.Win(match, SideId.Cyan);
        int before = OreOf(match, SideId.Cyan);
        long from = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => OreOf(match, SideId.Cyan) == before + 10, 40f));
        Assert.True(match.Tick - from > 2 * 8 * TickRate.TicksPerSecond);
        Assert.Equal(10, OreOf(match, SideId.Orange));

        match.AddBuilding(SideId.Orange, TestMatches.Shed, new Vector3(6f, 0f, -14f));
        TestLand.RunSeconds(match, 10);
        before = OreOf(match, SideId.Cyan);
        TestLand.RunSeconds(match, 25);
        Assert.Equal(before, OreOf(match, SideId.Cyan));
    }

    /// <summary>The same number is multiplied, whether a Hero or a Patent changes it; Goods that aren't needed add up; of two that let a Side dig on, the better one counts.</summary>
    [Fact]
    public void TwoEffectsOnTheSameThingCombine()
    {
        CardRecord[] cards =
        [
            TestPatents.Card(TestPatents.First, new LowerSideCost(LoweredCost.Interest, 500), new WaiveInputs(ShippedGoods.Ammo, [ShippedGoods.Metal])),
            TestPatents.Card(TestPatents.Second, new LowerSideCost(LoweredCost.Interest, 400), new WaiveInputs(ShippedGoods.Ammo, [ShippedGoods.Crystal])),
        ];
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions(
            new LowerCost(LoweredCost.Interest, 500, 0f), edit: economy => economy with { Patents = TestPatents.Patents(cards) }));
        TestPatents.Win(match, SideId.Cyan);
        TestPatents.Win(match, SideId.Cyan);
        Assert.Equal(2, match.AuctionHouse!.Patents.Count);
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, _spot);
        TestTradingHero.Spawn(match, new Vector3(12f, 0f, -12f));
        TestDebt.Give(match, SideId.Cyan, -1000, ShippedGoods.Of(crystal: 90, wood: 90));

        TestEconomy.RunToSettlement(match);

        // A tenth of 1000 is 100; half of that, 400 of a thousand of that, and half again is 10.
        Assert.Equal(Credits.Of(-1010), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Empty(match.InputsOf(match.GetBuilding(factory), match.Definitions.Recipes.Single(recipe => recipe.Id == TestMatches.MunitionsFactory)));
    }

    [Fact]
    public void ALicenceWorksForARivalThatPaysWhenItTakesItAndAgainEachTime()
    {
        Match match = With(_freeOre);
        DefinitionId patent = TestPatents.Win(match, SideId.Cyan);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 40));
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, _spot);
        Assert.Equal(OrderRejection.NotYourPatent, TestPatents.OfferLicence(match, SideId.Orange, patent, SideId.Lime, 30));
        Assert.Equal(OrderRejection.LicenceForRivalsOnly, TestPatents.OfferLicence(match, SideId.Cyan, patent, SideId.Cyan, 30));
        Assert.Equal(OrderRejection.LicenceTooDear, TestPatents.OfferLicence(match, SideId.Cyan, patent, SideId.Orange, TestPatents.MostLicenceCredits + 1));
        Assert.Equal(OrderRejection.None, TestPatents.OfferLicence(match, SideId.Cyan, patent, SideId.Orange, 30));
        Assert.Equal(OrderRejection.LicenceGone, TestPatents.TakeLicence(match, SideId.Lime, patent, 30));
        Assert.Equal(OrderRejection.PriceChanged, TestPatents.TakeLicence(match, SideId.Orange, patent, 20));
        (Credits owner, Credits licensee) = (TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Orange));

        Assert.Equal(OrderRejection.None, TestPatents.TakeLicence(match, SideId.Orange, patent, 30));
        Assert.Equal(Credits.Of(30), licensee - TestLand.CreditsOf(match, SideId.Orange));
        TestLand.RunSeconds(match, TestPatents.LicenceSeconds + 1);
        Assert.Equal((Credits.Of(60), Credits.Of(60)), (TestLand.CreditsOf(match, SideId.Cyan) - owner, licensee - TestLand.CreditsOf(match, SideId.Orange)));
        Assert.True(MetalOf(match, SideId.Orange) > 0);

        // Whoever can't pay loses it, and with it what it makes.
        TestMatches.SetGoods(match, SideId.Orange, []);
        TestDebt.Give(match, SideId.Orange, -(int)match.DebtLimitOf(SideId.Orange).Whole, []);
        TestLand.RunSeconds(match, TestPatents.LicenceSeconds + 1);
        Assert.Null(Assert.Single(match.AuctionHouse!.Patents).Licence);
        int made = MetalOf(match, SideId.Orange);
        TestLand.RunSeconds(match, 9);
        Assert.InRange(MetalOf(match, SideId.Orange), made, made + 1);
    }

    /// <summary>What was paid for is delivered: a licence that is ended works until it would be paid for again, and nobody pays twice for that time.</summary>
    [Theory]
    [InlineData(SideId.Cyan)]
    [InlineData(SideId.Orange)]
    public void EitherOfTheTwoEndsALicenceWhichThenWorksForAsLongAsItWasPaid(SideId ending)
    {
        Match match = With(_freeOre);
        DefinitionId patent = Licensed(match, SideId.Cyan, SideId.Orange);
        Credits paid = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.LicenceGone, End(SideId.Lime));

        Assert.Equal(OrderRejection.None, End(ending));

        Assert.Equal((OrderRejection.AlreadySet, OrderRejection.PatentLicensed), (End(ending), TestPatents.OfferLicence(match, SideId.Cyan, patent, SideId.Orange, 10)));
        TestLand.RunSeconds(match, TestPatents.LicenceSeconds - 1);
        Assert.Equal(2, match.CardsInPlay.Count);
        Assert.True(Sent(match, SideId.Lime).Patents[0].IsLicenceEnding);

        TestLand.RunSeconds(match, 2);

        Assert.Equal(paid, TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal((SideId.Cyan, null), (match.AuctionHouse!.Patents[0].Owner, match.AuctionHouse.Patents[0].Licence));
        Assert.Equal(SideId.Cyan, Assert.Single(match.CardsInPlay).Target.Side);

        OrderRejection End(SideId side) => TestMatches.Order(match, side, MatchOrder.EndLicence(side, patent)).Rejection;
    }

    /// <summary>The Patent of a bought Side works for the buyer, and nobody has a licence for it any more. A licence of the bought Side ends too.</summary>
    [Theory]
    [InlineData(SideId.Orange, SideId.Cyan)]
    [InlineData(SideId.Lime, SideId.Orange)]
    public void ALicenceEndsWhenItsOwnerOrWhoeverHasItIsBought(SideId bought, SideId ownerAfter)
    {
        Match match = TestPatents.OnFlatGround(MatchFormat.FreeForAllFour, TestPatents.Patents(TestPatents.Card(TestPatents.First, _freeOre)));
        Licensed(match, SideId.Orange, SideId.Lime);

        TestBuyouts.BuyOut(match, SideId.Cyan, bought);

        PatentHolding held = Assert.Single(match.AuctionHouse!.Patents);
        Assert.Equal((ownerAfter, null), (held.Owner, held.Licence));
        CardInPlay card = Assert.Single(match.CardsInPlay);
        Assert.Equal((held.Card, ownerAfter), (card.Id, card.Target.Side));
    }

    /// <summary>What a rival is asked for a licence goes only to it and the owner; who has which Patent and which licence goes to everybody.</summary>
    [Fact]
    public void AnOfferIsSentOnlyToTheTwoItIsBetween()
    {
        Match match = With(_freeOre);
        DefinitionId patent = TestPatents.Win(match, SideId.Cyan);
        TestPatents.OfferLicence(match, SideId.Cyan, patent, SideId.Orange, 30);

        LicenceOffer offer = new(SideId.Orange, Credits.Of(30));
        Assert.Equal([offer, offer, null, offer], new SideId?[] { SideId.Cyan, SideId.Orange, SideId.Lime, null }.Select(seat => Sent(match, seat).Patents[0].Offer));

        TestPatents.TakeLicence(match, SideId.Orange, patent, 30);
        PatentView seen = Sent(match, SideId.Lime).Patents[0];
        Assert.Equal(new PatentView(patent, SideId.Cyan, SideId.Orange, Credits.Of(30), IsLicenceEnding: false, null), seen);
        Assert.Equal(2, TestDeals.Seen(match, SideId.Lime).Cards.Count);
    }

    /// <summary>Metal needs no Crystal here and there are no Deposits, so two of the three would do nothing for anybody.</summary>
    [Fact]
    public void APatentNobodyCouldUseIsNeverSold()
    {
        CardRecord[] cards =
        [
            TestPatents.Card(new DefinitionId("test_patent_useless"), new WaiveInputs(ShippedGoods.Metal, [ShippedGoods.Crystal])),
            TestPatents.Card(new DefinitionId("test_patent_no_deposit"), new DigEmptyDeposits(500)),
            TestPatents.Card(TestPatents.First, _freeOre),
        ];
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Patents(cards));

        Assert.Equal(TestPatents.First, TestPatents.Win(match, SideId.Cyan));

        Assert.Null(match.AuctionHouse!.Upcoming[0].Patent);
        Assert.Equal(LotKind.Claim, TestPatents.RunToAuction(match).Kind);

        // One that never was a Patent's is of use unless it says otherwise.
        Assert.True(match.IsOfUse(TestPatents.Card(new("test_patent_new"), new ChangeSpeed(1200))));
    }

    /// <summary>A card is found by its id alone, whatever kind it is.</summary>
    [Fact]
    public void TwoCardsOfDifferentKindsCantHaveOneId()
    {
        CardRecord patent = TestPatents.Card(TestSchemes.Stop, _freeOre);

        Assert.Throws<System.ArgumentException>(() => TestLand.Definitions(economy: TestSchemes.Economy with { Patents = TestPatents.Patents(patent) }));
    }

    /// <summary>Goods are named by id, so a misspelt one would make a Patent that does nothing, and nothing else would tell.</summary>
    [Fact]
    public void EachShippedPatentIsOfUseInSomeMatch()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.Modes.Single(each => each.Economy?.Patents != null);
        Match[] matches =
        [
            .. shipped.Factions.Select(faction => new Match(
                new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = mode.Id, MapSize = new(48f, 48f), Factions = [faction.Id, faction.Id] }, shipped, TestMaps.FlatPathfinder(48, 48))),
        ];
        matches[0].AddDeposit(ShippedGoods.Wood, _spot, 10);

        Assert.All(mode.Economy!.Patents!.Catalogue, patent => Assert.Contains(matches, match => match.IsOfUse(patent)));
    }

    [Fact]
    public void AKeyframeKeepsTheAuctionTheBidsThePatentsAndTheLicences()
    {
        Match match = TestPatents.OnFlatGround();
        Licensed(match, SideId.Cyan, SideId.Orange);
        TestPatents.RunToAuction(match);
        TestPatents.Bid(match, SideId.Lime);

        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestPatents.OnFlatGround(), each => TestLand.RunSeconds(each, 20));

        Assert.Equal([SideId.Cyan, SideId.Lime], restored.AuctionHouse!.Patents.Select(held => held.Owner));
    }

    /// <summary>A Replay that is wound back restores a Keyframe into a match whose auction has gone on.</summary>
    [Fact]
    public void AKeyframeBringsBackTheBidFromBeforeInAMatchWhoseAuctionWentOn()
    {
        Match match = TestPatents.OnFlatGround();
        TestPatents.RunToAuction(match);
        TestPatents.Bid(match, SideId.Lime);
        Auction before = match.AuctionHouse!.Current!;
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestPatents.Bid(match, SideId.Orange);

        match.RestoreKeyframe(keyframe);

        Assert.Equal(before, match.AuctionHouse.Current);
        Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
    }

    private static Match With(params CardEffect[] effects) => TestPatents.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, effects)));

    private static DefinitionId Licensed(Match match, SideId owner, SideId rival)
    {
        DefinitionId patent = TestPatents.Win(match, owner);
        Assert.Equal(OrderRejection.None, TestPatents.OfferLicence(match, owner, patent, rival, 10));
        Assert.Equal(OrderRejection.None, TestPatents.TakeLicence(match, rival, patent, 10));
        return patent;
    }

    private static AuctionHouseView Sent(Match match, SideId? seat) => TestDeals.Seen(match, seat).AuctionHouse!;

    private static int MetalOf(Match match, SideId side) => TestMatches.GoodsOf(match, side)[ShippedGoods.Metal];

    private static int OreOf(Match match, SideId side) => TestMatches.GoodsOf(match, side)[ShippedGoods.Ore];
}
