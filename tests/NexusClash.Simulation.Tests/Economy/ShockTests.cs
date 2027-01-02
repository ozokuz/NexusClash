using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Shocks of a world: when they come, what they do, who knows how strong they are, and how a building works through one.</summary>
public sealed class ShockTests
{
    private const int AnnouncedAt = TestShocks.FirstAt - TestShocks.Notice;
    private const int OverAt = TestShocks.FirstAt + TestShocks.Stay;
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    [Fact]
    public void AShockIsAnnouncedToEverybodyThenHitsAndThenIsOver()
    {
        Match match = TestShocks.OnFlatGround();
        EntityId factory = TestShocks.Factory(match, SideId.Orange, _spot);
        TestShocks.RunTo(match, AnnouncedAt - 1);
        Assert.Null(TestDeals.Seen(match, SideId.Orange).Shocks!.Forecast);

        TestShocks.RunTo(match, AnnouncedAt + 1);
        ForecastView forecast = TestDeals.Seen(match, SideId.Orange).Shocks!.Forecast!;
        Assert.Equal((TestShocks.Rain, null), (forecast.Shock, forecast.IsHard));
        Assert.Equal(TestShocks.Notice - 1, forecast.HitsInSeconds, 0.1f);
        Assert.IsType<ShockAnnounced>(TestDeals.Seen(match, SideId.Orange).Market!.Ticker[^1]);
        Credits before = match.Market!.PriceOf(ShippedGoods.Wood);

        TestShocks.RunTo(match, TestShocks.FirstAt + 1);
        ShocksView during = TestDeals.Seen(match, SideId.Orange).Shocks!;
        Assert.Null(during.Forecast);
        Assert.Equal((TestShocks.Rain, true), (during.Current!.Shock, during.Current.IsHard));
        Assert.Equal(ProductionBlock.Stopped, BlockOf(match, factory));
        Assert.Equal(2d, (double)match.Market.PriceOf(ShippedGoods.Wood).Hundredths / before.Hundredths, 0.1d);

        TestShocks.RunTo(match, OverAt + 1);
        Assert.Null(TestDeals.Seen(match, SideId.Orange).Shocks!.Current);
        Assert.Equal(ProductionBlock.None, BlockOf(match, factory));
        Assert.Equal(before, match.Market.PriceOf(ShippedGoods.Wood));
        Assert.Empty(match.CardsInPlay);
    }

    /// <summary>A Worker brings less from the Deposits a shock touches and as much as ever from the others.</summary>
    [Fact]
    public void AShockSlowsTheStationsOfItsGoodsAndNoOthers()
    {
        Assert.InRange(GatheredDuringAShock(isHard: false, TestMatches.Station, new Vector3(18f, 0f, 18f)), 0.4f, 0.75f);
        Assert.InRange(GatheredDuringAShock(isHard: true, TestMatches.Station, new Vector3(18f, 0f, 18f)), 0f, 0.1f);
        Assert.InRange(GatheredDuringAShock(isHard: true, TestMatches.OreStation, new Vector3(-18f, 0f, 18f)), 0.85f, 1.15f);
    }

    /// <summary>In a shock that has every building burn something a factory needs that for each batch on top of the rest, and one without enough stands still. A covered one goes on as ever.</summary>
    [Fact]
    public void AShockHasWhateverMakesSomethingBurnMore()
    {
        Match match = TestShocks.OnFlatGround(hard: [new ShockCardRecord(new CardRecord { Id = new("test_cold"), Target = CardTargetKind.World, Seconds = TestShocks.Stay, Effects = [new BurnMore(ShippedGoods.Ore, 60)] }, [])]);
        EntityId factory = TestShocks.Factory(match, SideId.Orange, _spot);
        EntityId covered = TestShocks.Factory(match, SideId.Cyan, -_spot);
        TestShocks.RunTo(match, TestShocks.FirstAt - 1);
        Assert.Equal(OrderRejection.None, TestShocks.Cover(match, SideId.Cyan, covered));

        TestShocks.RunTo(match, OverAt - 1);
        Assert.Equal(ProductionBlock.MissingGoods, BlockOf(match, factory));
        Assert.Equal(ProductionBlock.None, BlockOf(match, covered));

        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 50, ore: 100));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(ProductionBlock.None, BlockOf(match, factory));
        Assert.InRange(match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ore), 0, 40);
    }

    /// <summary>The same match with a mild and with a hard shock: until it hits, nobody who didn't pay is sent a single byte that differs, whatever they and others try.</summary>
    [Fact]
    public void HowStrongAShockIsReachesOnlyWhoPaidToReadIt()
    {
        Match mild = Staged(isHard: false);
        Match hard = Staged(isHard: true);
        for (int second = 1; second < TestShocks.FirstAt; second++)
        {
            TestShocks.RunTo(mild, second);
            TestShocks.RunTo(hard, second);
            Assert.Equal(Sent(mild, SideId.Cyan), Sent(hard, SideId.Cyan));
            Assert.Equal(Sent(mild, SideId.Orange), Sent(hard, SideId.Orange));
        }

        Assert.Equal([false, true], new[] { mild, hard }.Select(match => ForecastOf(match, SideId.Lime)!.IsHard));
        Assert.Equal([false, true], new[] { mild, hard }.Select(match => ForecastOf(match, null)!.IsHard));

        // Everybody sees that it paid.
        Assert.Equal([SideId.Lime], ForecastOf(hard, SideId.Cyan)!.Readers);
        Assert.Contains(TestDeals.Seen(hard, SideId.Cyan).Market!.Ticker, news => news is ForecastRead { Side: SideId.Lime });

        static Match Staged(bool isHard)
        {
            Match match = TestShocks.OnFlatGround(isHard);
            EntityId factory = TestShocks.Factory(match, SideId.Orange, _spot);
            Assert.Equal(OrderRejection.NoForecast, TestShocks.Read(match, SideId.Lime));
            TestShocks.RunTo(match, AnnouncedAt + 1);
            Credits before = TestLand.CreditsOf(match, SideId.Lime);
            Assert.Equal(OrderRejection.None, TestShocks.Read(match, SideId.Lime));
            Assert.Equal(before - Credits.Of(TestShocks.ReadCredits), TestLand.CreditsOf(match, SideId.Lime));
            Assert.Equal(OrderRejection.AlreadyRead, TestShocks.Read(match, SideId.Lime));
            Assert.Equal(OrderRejection.None, TestShocks.Cover(match, SideId.Orange, factory));
            return match;
        }

        static byte[] Sent(Match match, SideId side) => MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(side)), []);
    }

    /// <summary>Whoever owns the reader now knows what it read. The partner of a reader has to pay for itself.</summary>
    [Fact]
    public void WhatASideReadGoesToWhoeverBuysItAndNotToItsPartner()
    {
        Match match = TestShocks.OnFlatGround(format: MatchFormat.TwoVsTwo);
        SideId reader = TestPartners.Rival;
        SideId partner = TestPartners.OtherRival;
        TestBuyouts.Hold(match, SideId.Cyan, reader, 5);
        int announcedAt = AnnouncedAt + TestShocks.Every;
        TestShocks.RunTo(match, announcedAt - 3);
        TestBuyouts.Hold(match, SideId.Cyan, reader, 6);
        TestShocks.RunTo(match, announcedAt + 1);
        Assert.Equal(OrderRejection.None, TestShocks.Read(match, reader));
        Assert.Equal((true, null), (ForecastOf(match, reader)!.IsHard, ForecastOf(match, partner)!.IsHard));
        Assert.Null(ForecastOf(match, SideId.Cyan)!.IsHard);

        Assert.True(TestMatches.RunUntil(match, () => match.IsBranch(reader), 10f));

        Assert.True(ForecastOf(match, SideId.Cyan)!.IsHard);
        Assert.Null(ForecastOf(match, reader)!.IsHard);
    }

    [Fact]
    public void ACoveredBuildingWorksThroughTheShock()
    {
        Match match = TestShocks.OnFlatGround();
        EntityId covered = TestShocks.Factory(match, SideId.Orange, _spot);
        EntityId open = TestShocks.Factory(match, SideId.Orange, -_spot);
        EntityId shed = match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(-14f, 0f, 8f));
        Assert.Equal(OrderRejection.NoForecast, TestShocks.Cover(match, SideId.Orange, covered));
        TestShocks.RunTo(match, AnnouncedAt + 1);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(ore: 40));

        Assert.Equal(OrderRejection.NotOwned, TestShocks.Cover(match, SideId.Cyan, covered));
        Assert.Equal(OrderRejection.NothingToAffect, TestShocks.Cover(match, SideId.Orange, shed));
        Assert.Equal(OrderRejection.InvalidOrder, TestShocks.Cover(match, SideId.Orange, covered, ShippedGoods.Metal));
        Assert.Equal(OrderRejection.NotEnoughGoods, TestShocks.Cover(match, SideId.Orange, covered, ShippedGoods.Wood));
        int ore = TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Ore];
        Assert.Equal(OrderRejection.None, TestShocks.Cover(match, SideId.Orange, covered));
        Assert.InRange(ore - TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Ore], 6, 10);
        Assert.Equal(OrderRejection.AlreadySet, TestShocks.Cover(match, SideId.Orange, covered));
        Assert.Contains(TestDeals.Seen(match, SideId.Cyan).Cards, card => card.Target.Building == covered);

        TestShocks.RunTo(match, TestShocks.FirstAt + 2);
        Assert.Equal((ProductionBlock.None, ProductionBlock.Stopped), (BlockOf(match, covered), BlockOf(match, open)));

        // One Cover is for one shock.
        TestShocks.RunTo(match, TestShocks.FirstAt + TestShocks.Every + 2);
        Assert.Equal(ProductionBlock.Stopped, BlockOf(match, covered));
    }

    /// <summary>Whoever has no Weather Vane isn't told that others know more, not even when one of them pays to read the forecast.</summary>
    [Fact]
    public void AWeatherVaneShowsTheForecastEarlierToItsSideAlone()
    {
        Match match = TestShocks.OnFlatGround();
        EntityId vane = match.AddBuilding(SideId.Orange, TestShocks.Vane, _spot);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _spot + new Vector3(3f, 0f, 0f));
        match.AddBuilding(SideId.Lime, TestShocks.Vane, new Vector3(-_spot.X, 0f, _spot.Z));
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Crew, [worker], vane).Rejection);
        EntityId factory = TestShocks.Factory(match, SideId.Cyan, -_spot);
        TestShocks.RunTo(match, AnnouncedAt - TestShocks.VaneSeconds + 1);

        Assert.Equal(TestShocks.Notice + TestShocks.VaneSeconds - 1, ForecastOf(match, SideId.Orange)!.HitsInSeconds, 0.1f);
        Assert.Null(ForecastOf(match, SideId.Cyan));

        // Its Vane stands empty.
        Assert.Null(ForecastOf(match, SideId.Lime));
        Assert.Equal(OrderRejection.NoForecast, TestShocks.Read(match, SideId.Cyan));
        Assert.Equal(OrderRejection.NoForecast, TestShocks.Cover(match, SideId.Cyan, factory));
        Assert.Equal(OrderRejection.None, TestShocks.Read(match, SideId.Orange));
        Assert.True(ForecastOf(match, SideId.Orange)!.IsHard);
        Assert.Empty(TestDeals.Seen(match, SideId.Cyan).Market!.Ticker);

        TestShocks.RunTo(match, AnnouncedAt + 1);
        Assert.Equal([SideId.Orange], ForecastOf(match, SideId.Cyan)!.Readers);
        Assert.Equal([typeof(ShockAnnounced), typeof(ForecastRead)], TestDeals.Seen(match, SideId.Cyan).Market!.Ticker.Select(news => news.GetType()));
    }

    /// <summary>A card that lets a Side hear the news early does so for the forecast too, and tells nobody else.</summary>
    [Fact]
    public void AHeadStartOnTheNewsIsOneOnTheForecastToo()
    {
        const int HeadStart = 6;
        Match match = TestShocks.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, new HearNewsEarly(HeadStart))) with { Lots = [new LotRecord(1000, LotKind.Patent)] });
        match.GivePatent(TestPatents.First, SideId.Cyan);
        TestShocks.RunTo(match, AnnouncedAt - HeadStart - 1);
        Assert.Null(ForecastOf(match, SideId.Cyan));

        TestShocks.RunTo(match, AnnouncedAt - HeadStart + 1);
        Assert.Equal(TestShocks.Notice + HeadStart - 1, ForecastOf(match, SideId.Cyan)!.HitsInSeconds, 0.1f);
        Assert.Null(ForecastOf(match, SideId.Orange));

        TestShocks.RunTo(match, AnnouncedAt + 1);
        Assert.NotNull(ForecastOf(match, SideId.Orange));
    }

    /// <summary>The Bell rings after 300 s. The last shock before it would be at 280 s; those at 220 s and before leave the prices a minute to come back.</summary>
    [Fact]
    public void NoShockComesSoLateThatItIsStillFeltAtTheClosingBell()
    {
        Match match = TestShocks.OnFlatGround();
        TestShocks.RunTo(match, 220 + 1);
        Assert.NotNull(TestDeals.Seen(match, SideId.Cyan).Shocks!.Current);

        for (int second = 220 + TestShocks.Stay + 1; second < TestBuyouts.ClosingBellSeconds; second++)
        {
            TestShocks.RunTo(match, second);
            Assert.Equal((null, null), (TestDeals.Seen(match, null).Shocks!.Forecast, TestDeals.Seen(match, null).Shocks!.Current));
        }
    }

    [Fact]
    public void AShockThatTouchesAGoodNobodyCanMakeOnThisMapNeverComes()
    {
        Match match = TestShocks.OnFlatGround(hasDeposits: false);

        TestShocks.RunTo(match, TestShocks.FirstAt + 1);

        Assert.Equal((null, null), (TestDeals.Seen(match, null).Shocks!.Forecast, TestDeals.Seen(match, null).Shocks!.Current));
    }

    /// <summary>In every world a shock can hit, whoever plays there can make what it touches, so it hits nobody's Faction or place alone and never fails to come.</summary>
    [Fact]
    public void EveryFactionCanMakeTheGoodsOfEachShippedShockInItsWorld()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.Modes.Single(each => each.Economy?.Shocks != null);
        Assert.All(shipped.Environments, world => Assert.NotEmpty(world.Shocks));
        foreach (EnvironmentRecord world in shipped.Environments.Select(each => each.PlayedIn(mode.Id)))
        {
            DefinitionId[] raw = [.. world.RawResources.Select(each => each.Good), .. world.Fills.SelectMany(fill => fill.Goods)];
            Assert.All(shipped.Factions, faction =>
            {
                MatchDefinitions here = shipped.ReachableBy([faction.Id], raw, mode.Id, world);
                Assert.Subset(MakeableGoods.Of(here, here.Factions[0], raw.ToHashSet()), world.Shocks.SelectMany(shock => shock.GoodsNamed()).ToHashSet());
            });
        }
    }

    [Theory]
    [InlineData(AnnouncedAt + 2)]
    [InlineData(TestShocks.FirstAt + 2)]
    public void AKeyframeKeepsTheForecastAndTheShock(int second)
    {
        Match match = TestShocks.OnFlatGround();
        EntityId factory = TestShocks.Factory(match, SideId.Orange, _spot);
        TestShocks.RunTo(match, AnnouncedAt + 1);
        TestShocks.Read(match, SideId.Lime);
        TestShocks.Cover(match, SideId.Orange, factory);
        TestShocks.RunTo(match, second);

        TestKeyframes.AssertPlaysOn(match, () => TestShocks.OnFlatGround(), each => TestShocks.RunTo(each, OverAt + TestShocks.Every));
    }

    /// <summary>What a Worker gathers in the middle of a shock as a share of what it gathers just before it.</summary>
    private static float GatheredDuringAShock(bool isHard, DefinitionId station, Vector3 deposit)
    {
        const int Stay = 36;
        Match match = TestShocks.OnFlatGround(isHard, stay: Stay);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, deposit + new Vector3(-2f, 0f, 0f));
        EntityId home = match.AddBuilding(SideId.Orange, station, deposit + new Vector3(-6f, 0f, 0f));
        DepositState lode = match.Deposits.OrderBy(each => Vector3.Distance(each.Position, deposit)).First();
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], home).Succeeded);

        // Whole trips long after the first, so that where the Worker is in one hardly matters.
        TestShocks.RunTo(match, TestShocks.FirstAt - Stay);
        int first = lode.RemainingYield;
        TestShocks.RunTo(match, TestShocks.FirstAt);
        int second = lode.RemainingYield;
        TestShocks.RunTo(match, TestShocks.FirstAt + Stay);
        return (second - lode.RemainingYield) / (float)(first - second);
    }

    private static ForecastView? ForecastOf(Match match, SideId? side) => TestDeals.Seen(match, side).Shocks!.Forecast;

    private static ProductionBlock BlockOf(Match match, EntityId factory) => match.GetBuilding(factory).AutomaticFactory!.Block;
}
