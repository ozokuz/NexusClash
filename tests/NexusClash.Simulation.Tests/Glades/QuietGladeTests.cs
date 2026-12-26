using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What the Choices of the Quiet Glades do to a colony, where that is more than Goods.</summary>
public sealed class QuietGladeTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly DefinitionId _berries = new("berries");

    /// <summary>The baths are a comfort without anything on a shelf, as long as they are enough for the colony.</summary>
    [Fact]
    public void ABathhouseIsAComfortWhileItIsBigEnough()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("bathhouse"));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Contains(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);

        DefinitionId worker = TestColonies.WorkerOf(match);
        for (int i = 0; i < 40; i++)
        {
            match.SpawnUnit(Cyan, worker, new(-28f + (i % 8), 0f, -20f + (i / 8)));
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.DoesNotContain(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);
    }

    [Fact]
    public void ASteamPipeMakesPowerWithoutAFire()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("pipe"));
        BuildingState pipe = match.Buildings.Single(building => building.Definition == new DefinitionId("steam_pipe"));
        Assert.Equal((Cyan, true), (pipe.Side, match.MakesPower(pipe)));
    }

    /// <summary>Whoever digs the merchant out is brought Instruments again and again, straight into the HQ, for as long as the match goes on.</summary>
    [Fact]
    public void AMerchantComesBackAgainAndAgain()
    {
        Match match = TestGlades.BeginWith(new("stuck_merchant"));
        TestGlades.Answer(match, new("dig_out"));
        DeliverGoods brought = Assert.IsType<DeliverGoods>(match.ContentOf(match.Glades[0]).Find(new("dig_out"))!.Effects[0]);
        EntityId hq = TestColonies.HqOf(match);
        int before = TestColonies.In(match, hq, StoreRole.Depot)[brought.Good];
        TestMatches.RunTicks(match, (brought.EverySeconds * 2 * TickRate.TicksPerSecond) + 1);
        Assert.Equal(before + (2 * brought.Amount), TestColonies.In(match, hq, StoreRole.Depot)[brought.Good]);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>In Short Economy the one who dug it out buys cheaper, and the one who unloaded it dearer; what was bought cheaper isn't sold on with a gain.</summary>
    [Theory]
    [InlineData("dig_out", true)]
    [InlineData("unload", false)]
    public void AMerchantChangesWhatYouPay(string choice, bool isCheaper)
    {
        Match match = TestGlades.BeginShort(new("stuck_merchant"));
        TestGlades.AnswerShort(match, Cyan, new(choice));
        Credits plain = match.Market!.CostOf(ShippedGoods.Ore, 10);
        Credits before = match.BooksOf(Cyan)!.Credits;
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 10));
        Credits paid = before - match.BooksOf(Cyan)!.Credits;
        Assert.Equal((isCheaper, !isCheaper), (paid < plain, paid > plain));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 10));
        Assert.True(match.BooksOf(Cyan)!.Credits <= before);
    }

    /// <summary>Every Mosshorn that gets home takes the shafts of a Cart: one that is there, or else a new one.</summary>
    [Fact]
    public void AHerdThatGetsHomePullsCarts()
    {
        Match match = TestGlades.BeginWith(new("quiet_herd"));
        TestGlades.Answer(match, new("lead"));
        int herd = match.Herd.Count;
        Assert.True(herd > 1);
        Assert.True(TestMatches.RunUntil(match, () => match.Herd.Count == 0, 180f), "They never got home.");
        Assert.Equal(herd, match.Fleet!.Carts.Count(cart => cart.Side == Cyan && match.HasBeast(cart.Id)));
        Assert.DoesNotContain(match.Units, unit => unit.Side == SideId.Neutral);
    }

    [Fact]
    public void ABeastPullsMoreThanAWorkerAndNeedsNone()
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TestCarts.TwoDepots();
        ((IEventHost)match).HarnessBeasts(Cyan, new HarnessBeasts(1, 2000));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 90f), TestCarts.Describe(TestCarts.CartOf(match, id)));
        Assert.Equal(2 * match.Fleet!.Rules.Capacity, TestCarts.HeldAt(match, east, TestCarts.Wood));
        Assert.True(TestCarts.CartOf(match, id).Puller.IsNone);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>In Short Economy a second party with the same food takes the whole herd over while it walks.</summary>
    [Fact]
    public void AHerdFollowsWhoeverFedItLast()
    {
        Match match = TestGlades.BeginShort(new("quiet_herd"));
        DefinitionId lead = new("lead");
        TestGlades.AnswerShort(match, lead, Cyan, SideId.Orange);
        int before = match.Goods.Available(Cyan, GoodsContext.SideWide, new("fibre"));
        Assert.True(TestMatches.RunUntil(match, () => match.Herd.Count == 0, 180f), "They never got home.");
        Assert.Equal((before, true), (match.Goods.Available(Cyan, GoodsContext.SideWide, new("fibre")), match.Goods.Available(SideId.Orange, GoodsContext.SideWide, new("fibre")) > before));
    }

    /// <summary>The noise of a hunt starts the clock of a Perilous Glade that nobody has opened, and whoever opens it then has only what is left.</summary>
    [Fact]
    public void AHuntWakesAPerilousGlade()
    {
        Match match = TestGlades.BeginWith(new("quiet_herd"));
        match.AddGlade(new(6f, 0f, 22f), new("weaver"), TestGlades.Thicket, danger: GladeDanger.Perilous);
        Assert.Null(match.Glades[1].ClockEndsAt);
        TestGlades.Answer(match, new("hunt"));
        Assert.Equal((true, false), (match.Glades[1].ClockEndsAt > match.Tick, match.Glades[1].IsOpen));

        long? end = match.Glades[1].ClockEndsAt;
        EntityId[] workers = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), new(4.5f + i, 0f, 14f)))];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.OpenGlade(Cyan, workers, match.Glades[1].Id, new(6f, 0f, 14f), new("fell"))).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[1].IsOpen, 200f));
        Assert.Equal(end, match.Glades[1].ClockEndsAt);
    }

    /// <summary>Whoever reads the floor can still do the next thing there. Whoever mends the instrument knows two Storms ahead in the Calm, one of them on, and nobody else does.</summary>
    [Fact]
    public void AStarFloorTellsOfStormsAndLeavesTheRestToAReader()
    {
        Match match = TestGlades.BeginWith(new("star_floor"));
        EntityId camp = TestGlades.Answer(match, new("read"));
        Assert.False(match.Glades[0].IsOver);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, new("mend")));

        ((IEventHost)match).KnowStorms(Cyan, 2);
        match.StageWeather(WeatherPhase.Calm, number: 3);
        Assert.Equal([3, 4], Observed(Cyan));
        match.StageWeather(WeatherPhase.Storm, number: 3);
        Assert.Equal([4, 5], Observed(Cyan));
        Assert.Empty(Observed(SideId.Orange));

        int[] Observed(SideId side) => [.. TestDeals.Seen(match, side).Weather!.Coming.Select(storm => storm.Number)];
    }

    /// <summary>With cuttings from the old orchard every Farm of the Side grows Berries beside its crop, those that stand already as well, and nobody else's does or hears of it.</summary>
    [Fact]
    public void CuttingsMakeEveryFarmGrowBerriesAsWell()
    {
        Match match = TestGlades.BeginWith(new("orchard"));
        DefinitionId farm = new("farm");
        EntityId own = match.AddBuilding(Cyan, farm, new Vector3(-20f, 0f, 16f));
        EntityId theirs = match.AddBuilding(SideId.Orange, farm, new Vector3(24f, 0f, 16f));
        TestGlades.Answer(match, new("cuttings"));
        FactoryRecipeRecord grain = match.Definitions.RecipesOf(farm)[0];
        match.StageGoods(own, StoreRole.InTray, grain.Inputs);
        TestColonies.Crew(match, own);
        TestMatches.RunUntil(match, () => TestColonies.In(match, own, StoreRole.OutTray)[grain.MainGood] > 0, 180f);
        Assert.True(TestColonies.In(match, own, StoreRole.OutTray)[_berries] > 0);
        Assert.Equal(0, match.OutputsOf(match.GetBuilding(theirs), grain)[_berries]);
        Assert.Equal((1, 0), (Observer.Observe(match, Viewer.Of(Cyan)).Cards.Count, Observer.Observe(match, Viewer.Of(SideId.Orange)).Cards.Count));
    }

    /// <summary>The Orchard grows in the Forest World alone, so nobody on the Mineral Planet can count on its Berries.</summary>
    [Fact]
    public void NobodyMakesBerriesWithoutAnOrchard()
    {
        Match match = TestColonies.Begin(world: TestColonies.MineralPlanet);
        Assert.DoesNotContain(match.Definitions.Recipes, recipe => recipe.MainGood == _berries);
    }

    /// <summary>A finished bridge is a paved way straight through for everybody. With a gate that is manned it is one for its own Team alone.</summary>
    [Theory]
    [InlineData("finish", true)]
    [InlineData("gate", false)]
    public void AFinishedBridgeIsAWayStraightThrough(string choice, bool isForEverybody)
    {
        Match match = TestGlades.BeginWith(new("unfinished_bridge"));
        TestGlades.Answer(match, new(choice));
        foreach (BuildingState gate in match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).Gate != null).ToArray())
        {
            TestGlades.Crew(match, Cyan, gate.Id, TestColonies.WorkerBeside(match, gate.Id, new Vector3(3f, 0f, 0f)));
        }

        TestMatches.RunTicks(match, 2);
        Assert.Equal((true, isForEverybody), (GoesThrough(SideId.Cyan), GoesThrough(SideId.Orange)));
        Assert.Equal(RoadKind.Paved, match.Roads!.At(TestGlades.Middle + new Vector3(8f, 0f, 0.5f)).Kind);

        bool GoesThrough(SideId side)
        {
            UnitState unit = match.GetUnit(match.SpawnUnit(side, TestColonies.WorkerOf(match), TestGlades.Edge(SideId.Orange) + new Vector3(1f, 0f, 0.5f)));
            Vector3[] way = match.FindPath(unit, unit.Position, TestGlades.Edge(SideId.Cyan) + new Vector3(-1f, 0f, 0.5f));
            return way.Length > 0 && way.All(corner => System.Math.Abs(corner.Z - TestGlades.Middle.Z) < 3f);
        }
    }

    /// <summary>The way leads through where the gate of an Old wall is. Nobody shuts it there any more, though it was open when the bridge was finished.</summary>
    [Fact]
    public void NobodyShutsAnOldWallAcrossTheBridge()
    {
        Match match = TestGlades.BeginWith(new("unfinished_bridge"), cover: new DefinitionId("old_wall"));
        EntityId[] worker = TestGlades.Workers(match, Cyan, 1);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(new("tools"), 1)]);
        Assert.Equal(OrderRejection.None, TestGlades.Open(match, Cyan, worker, new("gate")));
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsGateOpen, 60f));
        ((IEventHost)match).OpenWay(new ContestResult([]) { Glade = match.Glades[0] }, Cyan, new OpenWay(RoadKind.Paved, 0, null));
        Assert.Equal(OrderRejection.NoGateThere, TestMatches.Order(match, Cyan, MatchOrder.ShutGladeGate(Cyan, worker, match.Glades[0].Id)).Rejection);
    }

    /// <summary>A gate on the bridge lets every Survey party go the short way, and a rival's pays for that.</summary>
    [Fact]
    public void ARivalsSurveyPartyPaysAtTheBridge()
    {
        Match match = TestGlades.BeginShort(new("unfinished_bridge"));
        TestGlades.AnswerShort(match, Cyan, new("gate"));
        ShortenSurveys way = Assert.IsType<ShortenSurveys>(match.ContentOf(match.Glades[0]).Find(new("gate"))!.Effects[0]);
        EntityId next = match.AddGlade(new Vector3(2f, 0f, 20f), new("orchard"), TestGlades.Thicket, cells: 10);
        Assert.True(TestMatches.RunUntil(match, () => match.IsCalled(match.FindGlade(next)!), 400f));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood, 1);
        EntityId unit = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(each => each.Gathering != null && each.Hero == null).Id, new Vector3(20f, 0f, 20f));
        float usual = match.PaceOf(match.GetUnit(unit));
        (Credits mine, Credits theirs) = (match.BooksOf(Cyan)!.Credits, match.BooksOf(SideId.Orange)!.Credits);

        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.SendSurvey(SideId.Orange, unit, next, ShippedGoods.Wood, 1)).Rejection);
        Assert.Equal((Credits.Of(way.Toll), Credits.Of(-way.Toll)), (match.BooksOf(Cyan)!.Credits - mine, match.BooksOf(SideId.Orange)!.Credits - theirs));
        Assert.Equal(usual * way.PerMille / 1000f, match.PaceOf(match.GetUnit(unit)), 0.001f);
    }
}
