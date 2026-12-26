using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Tiers;

/// <summary>
/// An HQ that grows through its Tiers: the Bill is hauled to it, it closes, and it is lost and taken over. After every tick all Goods must be accounted for, and
/// a match restored from a Keyframe goes on alike (<see cref="ScenarioKeyframes"/>).
/// </summary>
public sealed class TierUpgradeTests
{
    [Fact]
    public void TheHqClosesWhenTheLastGoodsArriveAndOpensAsTheNextTier()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        EntityId hq = TestColonies.HqOf(match);

        Assert.Equal(OrderRejection.None, TestTiers.Start(match));
        Assert.NotNull(HqSeenBy(SideId.Cyan).StoreFor(StoreRole.Bill));
        Assert.Null(HqSeenBy(SideId.Orange).StoreFor(StoreRole.Bill)); // Nothing lies there that would give the upgrade away.
        TestTiers.RunUntilClosed(match);

        Assert.NotEmpty(match.Stores!.HaulersOf(hq)); // Else Carts take them, and nobody near the HQ is left to haul for it.
        Assert.Equal([TestTiers.FirstLine.Metal], TestColonies.In(match, hq, StoreRole.Depot)); // The choice it didn't pay with.
        Assert.False(match.GetBuilding(hq).IsOperational);
        Assert.Equal(0, TestTiers.GoodsBesideMeals(match).Total); // What lies in it is out of reach.
        Assert.Equal(OrderRejection.HqIsClosed, TestTiers.Give(match, MatchOrder.CancelUpgrade(SideId.Cyan, hq)));
        Assert.Equal(OrderRejection.HqIsClosed, TestTiers.Give(match, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, hq)));
        Assert.Equal(OrderRejection.HqIsClosed, RemovalCheck.Of(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, SideId.Cyan, MatchOrderKind.Deconstruct, hq));
        Assert.Equal(LongTiers.Outpost, TestTiers.TierOf(match));

        TestMatches.RunUntil(match, () => !TestTiers.IsClosed(match), 100f);

        Assert.Equal(LongTiers.Settlement, TestTiers.TierOf(match));
        Assert.True(match.GetBuilding(hq).IsOperational);
        Assert.Equal(TestTiers.FirstLine.Metal.Amount, TestTiers.GoodsBesideMeals(match).Total);

        BuildingView HqSeenBy(SideId side) => Observer.Observe(match, Viewer.Of(side)).Buildings.Single(building => building.Id == hq);
    }

    /// <summary>From its yes on a host keeps the places in its HQ, so that stays open for them through the Storm, with its Bill paid, and says what it waits for.</summary>
    [Fact]
    public void TheHqStaysOpenForItsGuestsUntilTheStormIsOver()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        EntityId hq = TestColonies.HqOf(match);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(22f, 0f, 0f));
        match.StageWeather(WeatherPhase.Omen);
        EntityId offer = TestMatches.Order(match, SideId.Orange, MatchOrder.MakeOffer(SideId.Orange, new OfferTerms(SideId.Cyan, [], [OfferItem.Places(2)], 1, OfferRisk.Sender))).Created;
        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.AnswerOffer(SideId.Cyan, offer, true)));
        TestTiers.Start(match);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.IsBillPaid(hq), 80f), $"Only {TestTiers.Paid(match)} was brought.");

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 5f);
        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);

        Assert.False(TestTiers.IsClosed(match));
        Assert.Equal([TierNeedKind.NoGuests], TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Upgrade!.Needs.Where(need => !need.IsMet).Select(need => need.Kind));
        Assert.True(TestMatches.RunUntil(match, () => TestTiers.IsClosed(match), 5f), "It waits on after the Storm.");
    }

    [Fact]
    public void AChangedChoiceSendsBackWhatWasBroughtForTheOther()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        TestTiers.Start(match);
        Assert.True(TestMatches.RunUntil(match, () => TestTiers.Paid(match)[TestColonies.Planks] >= 8, 60f));

        Assert.Equal(OrderRejection.NotOnTheBill, TestTiers.Choose(match, 0, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.None, TestTiers.Choose(match, 0, ShippedGoods.Metal));

        Assert.Equal(0, TestTiers.Paid(match)[TestColonies.Planks]);
        TestTiers.RunUntilClosed(match);
        TestMatches.RunUntil(match, () => !TestTiers.IsClosed(match), 100f);
        Assert.Equal([TestTiers.FirstLine.Planks], TestTiers.GoodsBesideMeals(match));
    }

    [Fact]
    public void AnUpgradeCalledOffGivesEverythingBack()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        TestTiers.Start(match);
        TestMatches.RunUntil(match, () => TestTiers.Paid(match).Total >= 12, 60f);

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.CancelUpgrade(SideId.Cyan, TestColonies.HqOf(match))));

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(TestTiers.SettlementGoods.Total, TestTiers.GoodsBesideMeals(match).Total);
        Assert.False(TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Upgrade!.IsRunning);
    }

    /// <summary>Half of what was on the Bill lies there as crates like that of any other store, and the rest is lost with the building. The second HQ takes over with an empty Bill of its own.</summary>
    [Fact]
    public void AnHqLostWhileItsBillIsPaidLeavesHalfOfItAsCratesAndTakesTheUpgradeWithIt()
    {
        DefinitionId bricks = new("bricks");
        Match match = TestTiers.Begin([new(bricks, 60)], LongTiers.Settlement);
        EntityId second = TestTiers.SecondHq(match);
        TestTiers.Start(match);
        Assert.True(TestMatches.RunUntil(match, () => TestTiers.Paid(match).Total >= 12 && !match.Stores!.Hauls.Any(haul => haul.IsPickedUp), 60f));
        EntityId hq = TestColonies.HqOf(match);
        int held = TestTiers.Paid(match)[bricks] + TestColonies.In(match, hq, StoreRole.Depot)[bricks];
        Assert.Equal(60, held);

        TestTiers.Destroy(match, hq);

        Assert.Equal(held / 2, match.Piles.Sum(pile => pile.Amount));
        Assert.Equal(held / 2, match.Stores!.Ledger[GoodsFlow.LostWithBuilding, match.Stores.IndexOf(bricks)]);
        TierUpgradeView upgrade = TestTiers.SideAsSeenBy(match, SideId.Cyan).Tier!.Upgrade!;
        Assert.Equal((second, false), (upgrade.Hq, upgrade.IsRunning));
        Assert.Equal(LongTiers.Outpost, TestTiers.TierOf(match));
        Assert.Equal(OrderRejection.None, TestTiers.Start(match, second));
        Assert.Equal(0, TestTiers.Paid(match, second).Total);
    }

    /// <summary>No Order sells an HQ yet. A rule that gives one away finds it open and without a Bill, whose Goods go along, and the old Side falls back as if it had lost it.</summary>
    [Fact]
    public void AnHqThatChangesHandsTakesTheGoodsOnItsBillAlongButNotTheTier()
    {
        Match match = TestTiers.Begin([new(new DefinitionId("bricks"), 60)], LongTiers.Settlement);
        EntityId hq = TestColonies.HqOf(match);
        EntityId second = TestTiers.SecondHq(match);
        TestTiers.Start(match);
        Assert.True(TestMatches.RunUntil(match, () => TestTiers.Paid(match).Total >= 12 && !match.Stores!.Hauls.Any(haul => haul.IsPickedUp), 60f));

        SideProgress before = match.ProgressOf(SideId.Orange);

        match.ChangeOwner(match.GetBuilding(hq), SideId.Orange);
        TestMatches.RunTicks(match, 1);

        Assert.Null(match.Stores!.At(hq)!.Bill);
        Assert.Equal(60, TestColonies.In(match, hq, StoreRole.Depot).Total);
        Assert.Equal((LongTiers.Outpost, second), (TestTiers.TierOf(match), match.TierStateOf(SideId.Cyan)!.Hq));
        Assert.Equal(before, match.ProgressOf(SideId.Orange));
    }

    /// <summary>Raiders take from what lies in a closed HQ, which its own Side can't get at.</summary>
    [Fact]
    public void AClosedHqCanBeRobbedAndNeverReachesTheTierWhenItIsLost()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods);
        EntityId second = TestTiers.SecondHq(match);
        TestTiers.Start(match);
        TestTiers.RunUntilClosed(match);
        EntityId hq = TestColonies.HqOf(match);
        EntityId raider = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Stealing is { GoesBack: false }).Id, match.GetBuilding(hq).Position + new Vector3(4f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestOrders.Submit(match, MatchOrderKind.Steal, SideId.Orange, [raider], hq).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 20f));

        TestTiers.Destroy(match, hq);
        TestMatches.RunTicks(match, 95 * TickRate.TicksPerSecond);

        Assert.Equal(LongTiers.Outpost, TestTiers.TierOf(match));
        Assert.True(match.GetBuilding(second).IsOperational);
        Assert.False(match.IsDefeated(SideId.Cyan));
    }

    /// <summary>The second HQ has no Tier of its own while the first one stands: it is a Depot, and takes no Bill.</summary>
    [Fact]
    public void TheSecondHqTakesOverOneTierLowerAndWhatStandsKeepsWorking()
    {
        DefinitionId brickworks = new("brickworks");
        Match match = TestTiers.Begin([], LongTiers.Settlement);
        EntityId second = TestTiers.SecondHq(match);
        EntityId works = match.AddBuilding(SideId.Cyan, brickworks, new Vector3(-8f, 0f, 20f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, TestColonies.WorkersOf(match), works));
        FactoryRecipeRecord recipe = match.Definitions.RecipesOf(brickworks)[0];
        match.StageGoods(works, StoreRole.InTray, [.. recipe.Inputs, .. recipe.Inputs]);
        Assert.Equal(OrderRejection.NotTheMainHq, TestTiers.Start(match, second));
        Assert.NotNull(match.Stores!.At(second)!.Depot);

        TestTiers.Destroy(match, TestColonies.HqOf(match));

        Assert.Equal(LongTiers.Outpost, TestTiers.TierOf(match));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, works, StoreRole.OutTray).Total > 0, 60f));
        Assert.Equal(OrderRejection.NeedsTier, TestMatches.Place(match, SideId.Cyan, brickworks, new Vector3(-8f, 0f, 8f)).Rejection);
    }

    [Fact]
    public void AMatchStartsAtTheFirstTierWithTheModesWorkersAndOneCart()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.ForestWorld, ShippedElarans.Id, LongTiers.Outpost);

        Assert.Equal(match.Mode.OpeningWorkers, TestColonies.WorkersOf(match).Length);
        Assert.Single(match.Fleet!.Carts, cart => cart.Side == SideId.Cyan);
        Assert.Equal(LongTiers.Outpost, TestTiers.TierOf(match));
    }

    [Fact]
    public void AllHearTheUpgradeAndOnlyTheOwnSideKnowsWhatItPays()
    {
        Match match = TestTiers.Begin(TestTiers.SettlementGoods, fogOfWar: true);
        TestTiers.Start(match);
        TestMatches.RunTicks(match, 1);
        SideView before = TestTiers.SideAsSeenBy(match, SideId.Orange);
        Assert.Null(before.Tier!.Upgrade);
        Assert.Null(before.Tier.ClosedAt);

        TickResult last = ScenarioKeyframes.Step(match);
        while (!last.Events.OfType<TierUpgradeBegan>().Any() && match.Tick < 90 * TickRate.TicksPerSecond)
        {
            last = ScenarioKeyframes.Step(match);
        }

        Vector3 at = match.GetBuilding(TestColonies.HqOf(match)).Position;
        MatchView rival = Observer.Observe(match, Viewer.Of(SideId.Orange));
        Assert.Equal(at, rival.SideOf(SideId.Cyan)!.Tier!.ClosedAt);
        Assert.Single(Observer.FilterEvents(last.Events, null, match, Viewer.Of(SideId.Orange)).OfType<TierUpgradeBegan>());
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.Equal(own with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View);
        Assert.Equal(rival with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(rival, [])).View);
    }

    /// <summary>A Bot grows once it holds all that a Bill asks for, and pays a line with what it has: here Metal.</summary>
    [Fact]
    public void ABotThatHasTheGoodsReachesTheNextTier()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, [.. TestTiers.SettlementGoods.Less(TestColonies.Planks, TestTiers.FirstLine.Planks.Amount), new(new DefinitionId("rations"), 60)]).WithBot(SideId.Cyan).Build();
        stage.Match.StageSafeStorms(SideId.Cyan, 1);

        stage.RunFor(200f, _ => Assert.Null(stage.Match.FindGoodsError()));

        Assert.Equal(LongTiers.Settlement, TestTiers.TierOf(stage.Match));
    }

    [Theory]
    [InlineData(LongTiers.Settlement, false)]
    [InlineData(LongTiers.Town, true)]
    public void ATownIsSeenThroughTheFogAndItsLossToo(int tier, bool isSeen)
    {
        Match match = TestTiers.Begin([], tier, fogOfWar: true);
        EntityId hq = TestColonies.HqOf(match);
        TestTiers.SecondHq(match);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Equal(isSeen, Seen(out BuildingView town));
        Assert.True(!isSeen || (town.IsRemembered && town.Tier == tier));

        TestTiers.Destroy(match, hq);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.False(Seen(out _));

        bool Seen(out BuildingView building) => Observer.Observe(match, Viewer.Of(SideId.Orange)).TryGetBuilding(hq, out building!);
    }
}
