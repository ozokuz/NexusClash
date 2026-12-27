using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Company;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Company from Elsewhere: how many sell it a plot decides whether it brings a town, shops or nothing, for Credits in Short Economy and for Goods in Long Combined.</summary>
public sealed class CompanyTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private const int Cells = 6;
    private static readonly DefinitionId _workshop = new("test_workshop");
    private static readonly DefinitionId _works = new("test_company_works");
    private static readonly DefinitionId _shop = new("test_shop");
    private static readonly DefinitionId _agent = new("test_agent");
    private static readonly DefinitionId _planks = TestLongEvents.Planks;

    private static MapEventsRecord Events(MapEventsRecord rules, MapEventRecord ordinary, Payment one, DefinitionId agent, GoodAmount crate)
    {
        MapEventRecord Card(string id, ContestRules contest, int seconds = 40) => ordinary with { Id = new(id), Kind = MapEventKind.Chain, StaySeconds = seconds, Contest = contest, Rewards = [], Unanswered = [] };
        return rules with
        {
            DeckSize = 6,
            LatestStoryStart = 1,
            Catalogue =
            [
                .. Enumerable.Range(0, 6).Select(i => ordinary with { Id = new($"ordinary_{i}"), StaySeconds = 10, Rewards = [], Unanswered = [] }),
                Card("asks", new OfferPlots(one, Cells)),
                Card("town", new OpenBranches(IsTown: true), 10),
                Card("shops", new OpenBranches(IsTown: false), 10),
                Card("last_plot", new OfferPlots(one.WithAmount(one.Amount + 10), Cells, IsLastPlot: true)),
                Card("bankrupt", new SellWorkshops(one, 5, 10)),
                Card("plots_sold", new SellPlots(one.WithAmount(one.Amount * 2), one, 15)),
                Card("gone", new LeaveTable(crate)),
            ],
            Stories =
            [
                new CompanyStoryRules(new("company"), new("asks"), 1, 1, agent, new CompanyCards(new("town"), new("shops"), new("last_plot")), new CompanyCards(new("bankrupt"), new("plots_sold"), new("gone")),
                    Cells, _workshop, _works, _shop, 5, 2, one.WithAmount(1), 10, PlotReach: 16, LongestWay: 40, WorkersKept: 2),
            ],
        };
    }

    private static MatchDefinitions WithCompany(MatchDefinitions known, FactoryRecipeRecord recipe)
    {
        BuildingRecord plain = new() { Id = _workshop, MaxHp = 200, WidthCells = 4, DepthCells = 3 };
        return known.With(
            buildings: [.. known.Buildings, plain, plain with { Id = _works, IsAutomaticFactory = true }, plain with { Id = _shop, WidthCells = 2, DepthCells = 2 }],
            recipes: [.. known.Recipes, recipe]);
    }

    /// <summary>Short Economy: a plot costs 20 Credits, and the workshops make Wood of Ore.</summary>
    private static Match Begin(MatchFormat format = MatchFormat.OneVsOne)
    {
        Match match = TestMapEvents.OnFlatGround(
            Events(TestMapEvents.Events, TestMapEvents.Barge, new Payment(20), _agent, new GoodAmount(ShippedGoods.Metal, 10)),
            format,
            with: all => WithCompany(all.With(units: [.. all.Units, all.GetUnit(TestMatches.Worker) with { Id = _agent, Gathering = null }]),
                new FactoryRecipeRecord { Id = new("test_company_wood"), Factory = _works, Inputs = ShippedGoods.Of(ore: 2), Outputs = [new GoodAmount(ShippedGoods.Wood, 1)], CycleSeconds = 4f }));
        foreach (SideId side in MatchFormats.Sides(format))
        {
            match.AddBuilding(side, TestMatches.Hq, HomeOf(side));
            TestLongEvents.Units(match, side, 4, HomeOf(side) + new Vector3(0f, 0f, 5f), TestMatches.Worker);
        }

        return match;
    }

    private static Vector3 HomeOf(SideId side) => new(side == Cyan ? -20f : 20f, 0f, 0f);

    private static void Reach(Match match, string step)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent is { Contest: not null } run && run.Event == new DefinitionId(step), 400f), $"\"{step}\" never came: {string.Join(", ", match.PlayedEvents)}.");
    }

    private static void Close(Match match) => Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 200f));

    private static StoryView Told(Match match, SideId? viewer = null) => TestMapEvents.Seen(match, viewer).Story!;

    private static bool Was(Match match, StoryDeed deed, SideId? by = null) => Told(match).Notes.Any(note => note.Deed == deed && note.By == by);

    private static OrderRejection Say(Match match, SideId side, int choice) => TestLongEvents.Choose(match, side, choice);

    private static FieldPart Part(Match match, int part) => TestLongEvents.Seen<FieldView>(match, null).Parts[part];

    private static int WorkersOf(Match match, SideId side) => match.Units.Count(unit => unit.Side == side && unit.Gathering != null);

    private static Credits CreditsOf(Match match, SideId side) => TestLand.CreditsOf(match, side);

    private static BuildingState? StandingOn(Match match, Vector3 plot) => match.Buildings.SingleOrDefault(building => Vector3.Distance(building.Position, plot) < 1.5f);

    private static int? StockpileShown(Match match, SideId? viewer, SideId of) => TestDeals.Seen(match, viewer).SideOf(of)!.Goods?[ShippedGoods.Ore];

    [Fact]
    public void WhereAllSignACompanyTownHiresWorkersAndIsSoldToWhoeverBidsMost()
    {
        Match match = Begin();
        Reach(match, "asks");
        Vector3 land = Part(match, 1).Place;
        Credits before = CreditsOf(match, Cyan);
        Assert.Equal(OrderRejection.None, Say(match, Cyan, OfferPlotsContest.Sign));
        Assert.Equal(before + Credits.Of(20), CreditsOf(match, Cyan));
        Assert.Equal(OrderRejection.TooLateThere, Say(match, Cyan, OfferPlotsContest.Sign));
        Assert.Equal((OfferPlotsContest.Signed, OfferPlotsContest.Free), (Part(match, 1).State, Part(match, 2).State));
        Assert.Equal(PlacementRejection.BlockedByBuilding, match.CheckPlacement(Cyan, TestMatches.Shed, land).Rejection);
        Say(match, Orange, OfferPlotsContest.Sign);
        Close(match);

        Reach(match, "town");
        Assert.All(new[] { Cyan, Orange }, side => Assert.Equal(2, Told(match).Sides[(int)side].Hired));
        int wood = match.Market!.PlainShelfOf(ShippedGoods.Wood);
        EntityId[] workers = [.. match.Units.Where(unit => unit.Side == Cyan && unit.Gathering != null).Select(unit => unit.Id)];
        Assert.Equal(2, workers.Count(worker => TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, [worker], new Vector3(-20f, 0f, 10f), 1f, 0.5f)).Rejection == OrderRejection.WalkedOut));
        TestKeyframes.AssertPlaysOn(match, () => Begin(), each => TestMatches.RunUntil(each, () => WorkersOf(each, Cyan) == 2, 30f));
        Assert.Equal((2, 4), (WorkersOf(match, Cyan), match.UnitCountOf(Cyan)));

        Reach(match, "bankrupt");
        Assert.True(match.Market!.PlainShelfOf(ShippedGoods.Wood) > wood);
        Assert.Equal(4, WorkersOf(match, Cyan));
        (Credits cyan, Credits orange) = (CreditsOf(match, Cyan), CreditsOf(match, Orange));
        Assert.Equal(OrderRejection.None, Say(match, Cyan, 0));
        Assert.Equal(OrderRejection.NoBidsNow, Say(match, Cyan, 0));
        Assert.Equal(OrderRejection.None, Say(match, Orange, 0));
        Close(match);
        Assert.Equal((cyan, orange - Credits.Of(25)), (CreditsOf(match, Cyan), CreditsOf(match, Orange)));
        Assert.Equal((Orange, _works), (StandingOn(match, land)!.Side, StandingOn(match, land)!.Definition));
        Assert.DoesNotContain(match.Buildings, building => building.Side == SideId.Neutral);
        Assert.Empty(Told(match).Plots);
        Assert.True(Told(match).Unit.IsNone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShopPaysRentAndShowsTheStockpileUntilTheLandIsBoughtBack(bool isBoughtBack)
    {
        Match match = Begin();
        Reach(match, "asks");
        Say(match, Cyan, OfferPlotsContest.Sign);
        Assert.Null(StockpileShown(match, Orange, Cyan));
        Reach(match, "shops");
        Close(match);
        Assert.NotNull(StockpileShown(match, Orange, Cyan));
        Assert.Null(StockpileShown(match, Cyan, Orange));
        Credits before = CreditsOf(match, Cyan);
        TestLand.RunSeconds(match, 10.5f);
        Assert.Equal(before + Credits.Of(1), CreditsOf(match, Cyan));

        Reach(match, "plots_sold");
        Assert.Equal(OrderRejection.NotYoursToSay, Say(match, Orange, 0));
        if (isBoughtBack)
        {
            before = CreditsOf(match, Cyan);
            Assert.Equal(OrderRejection.None, Say(match, Cyan, 0));
            Assert.Equal(before - Credits.Of(40), CreditsOf(match, Cyan));
            Close(match);
            Assert.Null(StockpileShown(match, Orange, Cyan));
            Assert.Empty(Told(match).Plots);
            return;
        }

        TestLand.RunSeconds(match, 16f);
        Assert.Equal(OrderRejection.NotYoursToSay, Say(match, Cyan, 0));
        before = CreditsOf(match, Orange);
        Assert.Equal(OrderRejection.None, Say(match, Orange, 0));
        Assert.Equal(before - Credits.Of(20), CreditsOf(match, Orange));
        TestLand.RunSeconds(match, 10.5f);
        Assert.Equal(before - Credits.Of(19), CreditsOf(match, Orange));
        Assert.NotNull(StockpileShown(match, Orange, Cyan));
        Assert.Equal(Orange, Told(match).Plots.Single().Holder);
    }

    [Fact]
    public void WhereNobodySignsOnePlotIsWorthMoreAndTheOthersGetACrate()
    {
        Match match = Begin();
        Reach(match, "last_plot");
        Assert.True(Was(match, StoryDeed.NobodySoldPlot));
        Credits before = CreditsOf(match, Cyan);
        Assert.Equal(OrderRejection.None, Say(match, Cyan, OfferPlotsContest.Sign));
        Assert.Equal(before + Credits.Of(30), CreditsOf(match, Cyan));
        Assert.NotEqual(OrderRejection.None, Say(match, Orange, OfferPlotsContest.Sign));

        Reach(match, "gone");
        Assert.Empty(Told(match).Plots);
        int metal = match.Goods.Available(Orange, GoodsContext.SideWide, ShippedGoods.Metal);
        Assert.Equal(OrderRejection.NotYoursToSay, Fetch(match, Cyan));
        Assert.Equal(OrderRejection.None, Fetch(match, Orange));
        Assert.True(TestMatches.RunUntil(match, () => match.Goods.Available(Orange, GoodsContext.SideWide, ShippedGoods.Metal) == metal + 10, 60f), "The crate never came home.");
    }

    private static OrderRejection Fetch(Match match, SideId side) =>
        TestMatches.Order(match, side, MatchOrder.FetchFromEvent(side, [match.Units.First(unit => unit.Side == side && unit.Gathering != null).Id], TestLongEvents.IdOf(match), 0)).Rejection;

    /// <summary>Long Combined: a plot costs 5 Planks, and the workshops make 2 Stone of 1 Wood.</summary>
    private static Match BeginLong(MatchFormat format = MatchFormat.OneVsOne) => TestLongEvents.Begin(
        Events(TestLongEvents.With(), TestLongEvents.Barge, new Payment(0, new GoodAmount(_planks, 5)), TestLongEvents.Rover, new GoodAmount(TestColonies.Stone, 10)),
        format: format,
        with: all => WithCompany(all, new FactoryRecipeRecord { Id = new("test_company_stone"), Factory = _works, Inputs = [new GoodAmount(TestCarts.Wood, 1)], Outputs = [new GoodAmount(TestColonies.Stone, 2)], CycleSeconds = 4f }),
        grounds: [TestLongEvents.Middle]);

    private static void ReachLong(Match match, string step)
    {
        for (int i = 0; i < 6; i++)
        {
            TestLongEvents.Call(match);
            if (match.CurrentEvent!.Event == new DefinitionId(step))
            {
                return;
            }

            Close(match);
        }

        Assert.Fail($"\"{step}\" never came.");
    }

    private static int HeldBy(Match match, SideId side, DefinitionId good) => match.Goods.Available(side, GoodsContext.SideWide, good);

    [Fact]
    public void WithoutCreditsEverythingIsPaidInGoodsAndABidThatIsToppedComesBack()
    {
        Match match = BeginLong();
        foreach (SideId side in new[] { Cyan, Orange })
        {
            TestLongEvents.Depot(match, side, TestLongEvents.HomeOf(side) + new Vector3(0f, 0f, 14f), new GoodAmount(_planks, 30), new GoodAmount(TestCarts.Wood, 20));
            TestLongEvents.Units(match, side, 8, TestLongEvents.HomeOf(side) + new Vector3(0f, 0f, 8f));
        }

        ReachLong(match, "asks");
        int planks = HeldBy(match, Cyan, _planks);
        Say(match, Cyan, OfferPlotsContest.Sign);
        Assert.Equal(planks + 5, HeldBy(match, Cyan, _planks));
        Say(match, Orange, OfferPlotsContest.Sign);
        ReachLong(match, "town");
        int stone = HeldBy(match, Cyan, TestColonies.Stone);
        TestLongEvents.Run(match, 45f);
        Assert.True(HeldBy(match, Cyan, TestColonies.Stone) > stone, "The workshop made nothing.");
        Assert.Equal(2, Told(match).Sides[(int)Cyan].Hired);
        int people = match.UnitCountOf(Cyan);

        ReachLong(match, "bankrupt");
        Assert.Equal((0, people), (Told(match).Sides[(int)Cyan].Hired, match.UnitCountOf(Cyan)));
        planks = HeldBy(match, Cyan, _planks);
        Assert.Equal(OrderRejection.None, Say(match, Cyan, 0));
        Assert.Equal(planks - 5, HeldBy(match, Cyan, _planks));
        Assert.Equal(OrderRejection.None, Say(match, Orange, 0));
        Assert.Equal(planks, HeldBy(match, Cyan, _planks));
        TestLongEvents.Run(match, 11f);
        Assert.Equal(Orange, match.Buildings.Single(building => building.Definition == _works).Side);
    }

    [Fact]
    public void WhenTheOnlyOneThatSignedIsOutTheCompanyAsksAgain()
    {
        Match match = BeginLong(MatchFormat.FreeForAllThree);
        ReachLong(match, "asks");
        Say(match, Orange, OfferPlotsContest.Sign);
        ReachLong(match, "shops");
        TestLongEvents.Run(match, 1f);
        Assert.Contains(match.Buildings, building => building.Definition == _shop);
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        TestLongEvents.Run(match, 1f);
        Assert.DoesNotContain(match.Buildings, building => building.Definition == _shop);
        Assert.True(Was(match, StoryDeed.SignersGone));
        Close(match);
        ReachLong(match, "gone");
        Close(match);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>The only one that signed goes while its plot is for sale.</summary>
    [Fact]
    public void ItsLastVisitIsItsLastWhenWhoeverSignedLeavesMeanwhile()
    {
        Match match = BeginLong(MatchFormat.FreeForAllThree);
        match.StageStory(new("plots_sold"), Orange, TestLongEvents.Middle);
        ReachLong(match, "plots_sold");
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        Close(match);
        Assert.Equal(3, Told(match).Step);
    }

    [Fact]
    public void AWorkshopThatIsDestroyedIsPutUpAgainAndItsWorkersFindTheirWay()
    {
        Match match = BeginLong();
        TestLongEvents.Units(match, Cyan, 4, new Vector3(-20f, 0f, 20f));
        match.StageStory(new("town"), Cyan, TestLongEvents.Middle);
        ReachLong(match, "town");
        Vector3 land = Told(match).Plots.First(plot => plot.Land == Cyan).Center;
        TestDamage.Destroy(match, StandingOn(match, land)!.Id, by: Orange);
        Assert.True(TestMatches.RunUntil(match, () => WorkersOf(match, Cyan) == 2, 50f), "Those it hired never got there.");
        Assert.Equal(_workshop, StandingOn(match, land)!.Definition);
    }

    /// <summary>One that stands still on its way, as in front of others, looks as if it had nothing to do: no HQ takes it as a hauler, no levy and no Glade calls it.</summary>
    [Fact]
    public void WhoIsOnTheWayToTheCompanyHasSomethingToDo()
    {
        Match match = BeginLong();
        TestLongEvents.Units(match, Cyan, 4, new Vector3(-20f, 0f, 20f));
        match.StageStory(new("town"), Cyan, TestLongEvents.Middle);
        ReachLong(match, "town");
        EntityId[] hired = [.. match.Units.Select(unit => unit.Id).Where(match.IsHiredAway)];
        foreach (EntityId worker in hired)
        {
            match.GetUnit(worker).Mover.Stop(match);
        }

        Assert.Equal(2, hired.Length);
        Assert.DoesNotContain(hired, match.IsUnitIdle);
    }

    /// <summary>The bell calls those on their way too. When it is over they go on.</summary>
    [Fact]
    public void WhoeverHidesOnTheWayToTheCompanyGoesOnAfterwards()
    {
        Match match = BeginLong();
        TestWeather.AddShelter(match, new Vector3(-24f, 0f, 24f));
        TestLongEvents.Units(match, Cyan, 4, new Vector3(-20f, 0f, 20f));
        match.StageStory(new("town"), Cyan, TestLongEvents.Middle);
        ReachLong(match, "town");
        match.StageWeather(WeatherPhase.Omen, 60f, match.Weather!.Number);
        TestWeather.RingAndWait(match);
        Assert.NotEmpty(Told(match).Plots);
        Assert.Equal(2, Told(match).Sides[(int)Cyan].Hired);
        match.StageWeather(WeatherPhase.Calm, 200f, match.Weather!.Number);
        TestWeather.AllClear(match);
        Assert.True(TestMatches.RunUntil(match, () => WorkersOf(match, Cyan) == 2, 60f), "Those it hired never got there.");
    }

    /// <summary>An Order names a workshop by its number, so the others keep theirs.</summary>
    [Fact]
    public void AWorkshopGoesWithWhoeverLeavesAndTheOthersKeepTheirNumbers()
    {
        Match match = BeginLong(MatchFormat.FreeForAllThree);
        match.StageStory(new("bankrupt"), Cyan, TestLongEvents.Middle);
        ReachLong(match, "bankrupt");
        Vector3 second = Part(match, 1).Place;
        TestMatches.Order(match, Cyan, MatchOrder.Surrender(Cyan));
        TestLongEvents.Run(match, 1f);
        Assert.Equal(((int)WorkshopState.Gone, second), (Part(match, 0).State, Part(match, 1).Place));
        Assert.Equal(OrderRejection.TooLateThere, Say(match, Orange, 0));
        Close(match);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>The edge is that of the Map being played, however large it is.</summary>
    [Fact]
    public void ThereIsRoomForAPlotBesideEveryHqOfALargeMap()
    {
        IEventHost host = ScenarioBuilder.OnGeneratedMap(1, MatchFormat.FreeForAllFour).Build().Match;

        Assert.All(host.Sides, side => Assert.NotNull(host.FindPlot(side, 6, 16)));
    }
}
