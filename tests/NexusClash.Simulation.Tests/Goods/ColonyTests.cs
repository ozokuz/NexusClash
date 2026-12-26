using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>
/// A colony without a Stockpile (ADR 0024). Every tick these tests run also checks that no Goods appear or vanish and that every
/// reservation belongs to somebody on the way (<see cref="ScenarioKeyframes"/>).
/// </summary>
public sealed class ColonyTests
{
    private static readonly DefinitionId _toolmaker = new("toolmaker");
    private static readonly DefinitionId _stoneStation = new("stone_station");

    public static TheoryData<string> Worlds => new() { "forest_world", "mineral_planet" };

    /// <summary>Its opening Goods pay for all but the Toolmaker, which needs Planks that have to be sawed and Stone that has to be gathered first.</summary>
    [Fact]
    public void ASmallColonyBuildsItselfUpFromWhatIsBrought()
    {
        Match match = TestColonies.Begin();
        EntityId[] workers = TestColonies.WorkersOf(match);
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        match.AddDeposit(TestColonies.Stone, hq + new Vector3(18f, 0f, -10f), 500);
        TestColonies.Construct(match, TestColonies.Depot, hq + new Vector3(10f, 0f, 0f), workers);
        EntityId sawmill = TestColonies.Construct(match, TestColonies.Sawmill, hq + new Vector3(10f, 0f, 9f), workers);
        EntityId station = TestColonies.Construct(match, _stoneStation, hq + new Vector3(13f, 0f, -10f), workers);
        GoodAmounts bill = match.Definitions.GetBuilding(_toolmaker).Cost;
        Assert.False(match.Goods.CanAfford(SideId.Cyan, GoodsContext.SideWide, bill));

        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [workers[0]], sawmill).Succeeded);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [workers[1]], station).Succeeded);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetTraySize(SideId.Cyan, sawmill, TraySize.Hoard)); // Else it stops before there are enough Planks.
        Assert.True(TestColonies.Carry(match, workers[2..], sawmill).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Goods.CanAfford(SideId.Cyan, GoodsContext.SideWide, bill), 150f));
        EntityId toolmaker = TestColonies.Construct(match, _toolmaker, hq + new Vector3(0f, 0f, 10f), workers[2..]);

        Assert.False(match.GetBuilding(toolmaker).IsUnderConstruction);
    }

    /// <summary>Wood is the scarce one: the Mineral Planet has no trees, and a Sawmill takes as much as most Factions start with.</summary>
    [Theory]
    [MemberData(nameof(Worlds))]
    public void EveryFactionCanOpenWithADepotAndASawmillOnEveryWorld(string world)
    {
        Assert.All(ShippedDefinitions.Create().Factions, faction =>
        {
            Match match = TestColonies.BeginOnMap(new DefinitionId(world), faction.Id);
            GoodAmounts cost = [.. match.Definitions.GetBuilding(TestColonies.Depot).Cost, .. match.Definitions.GetBuilding(TestColonies.Sawmill).Cost];
            FactionRecord played = match.FactionOf(SideId.Cyan);
            // Who carries on roads only needs one to each of the two.
            if (played.Roads is { CarriesOnRoadsOnly: true })
            {
                RoadPriceRecord price = RoadPrices.Of(match.Mode.Roads!, played, RoadKind.Dirt)[0];
                cost = [.. cost, .. Enumerable.Repeat(price.Goods, 2 * ((8 + price.Cells - 1) / price.Cells)).SelectMany(goods => goods)];
            }

            Assert.True(played.CanPlace(TestColonies.Depot) && played.CanPlace(TestColonies.Sawmill));
            Assert.True(match.Goods.CanAfford(SideId.Cyan, GoodsContext.SideWide, cost), $"{faction.Id} has {TestMatches.GoodsOf(match, SideId.Cyan)} for {cost}.");
            // All of it lies in the HQ, but for what a first Air Post holds.
            GoodAmounts elsewhere = [.. match.Buildings.Where(building => building.Side == SideId.Cyan && match.Definitions.GetBuilding(building.Definition).AirSupply != null)
                .SelectMany(post => TestColonies.In(match, post.Id, StoreRole.InTray))];
            Assert.All(TestMatches.GoodsOf(match, SideId.Cyan), good =>
                Assert.Equal(good.Amount, TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[good.Good] + elsewhere[good.Good]));
        });
    }

    /// <summary>The Gorrakai gather no Crystal in any mode: they go without what is made of it.</summary>
    [Theory]
    [MemberData(nameof(Worlds))]
    public void WorkersCanGatherEveryDepositOfTheWorld(string world)
    {
        Assert.All(ShippedDefinitions.Create().Factions, faction =>
        {
            Match match = TestColonies.BeginOnMap(new DefinitionId(world), faction.Id);
            DefinitionId[] raw = [.. ShippedDefinitions.Create().EnvironmentOrDefault(new DefinitionId(world)).PlayedIn(TestColonies.Mode).RawResources.Select(resource => resource.Good)];
            GatheringRecord hands = match.Definitions.GetUnit(match.GetUnit(TestColonies.WorkersOf(match)[0]).Definition).Gathering!;

            Assert.Equal(faction.Id == ShippedGorrakai.Id ? [ShippedGoods.Crystal] : [], raw.Where(good => !hands.Gathers(good)));
        });
    }

    /// <summary>Wood grows only in a hothouse on the Mineral Planet: whoever has used up its opening Goods has to be able to build all the same.</summary>
    [Theory]
    [MemberData(nameof(Worlds))]
    public void NoBuildingCostsARawGoodTheWorldDoesntHave(string world)
    {
        Match match = TestColonies.BeginOnMap(new DefinitionId(world), ShippedElarans.Id);
        HashSet<DefinitionId> elsewhere = [.. match.Definitions.Buildings.Select(building => building.StationGood).OfType<DefinitionId>()];
        elsewhere.ExceptWith(match.Environment.RawResources.Select(raw => raw.Good));

        Assert.All(match.Definitions.Buildings, building => Assert.DoesNotContain([.. building.Cost, .. building.HeroHome?.ReviveCost ?? []], cost => elsewhere.Contains(cost.Good)));
        Assert.All(match.Definitions.Units, unit => Assert.DoesNotContain(unit.BuildCost, cost => elsewhere.Contains(cost.Good)));
    }

    [Fact]
    public void ManyCarriersBringASiteExactlyItsBill()
    {
        Match match = TestColonies.Begin();
        GoodAmounts opening = TestMatches.GoodsOf(match, SideId.Cyan);
        EntityId site = Place(match, TestColonies.Depot);

        Assert.True(TestColonies.Carry(match, TestColonies.WorkersOf(match), site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.WorkersOf(match).All(match.IsUnitIdle), 60f));

        GoodAmounts bill = match.Definitions.GetBuilding(TestColonies.Depot).Cost;
        Assert.Equal(bill, TestColonies.In(match, site, StoreRole.Site));
        Assert.All(bill, due => Assert.Equal(opening[due.Good] - due.Amount, TestMatches.GoodsOf(match, SideId.Cyan)[due.Good]));
        Assert.Equal(OrderRejection.NoRoomForGoods, TestColonies.Carry(match, TestColonies.WorkersOf(match), site).Rejection);
    }

    /// <summary>What was brought to a site lies there when it is called off, unless a Depot serves the place: nothing jumps home across the Map.</summary>
    [Theory]
    [InlineData(8f, true)]
    [InlineData(35f, false)]
    public void ASiteThatIsCalledOffLeavesItsGoodsThere(float away, bool isServed)
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, match.GetBuilding(hq).Position + new Vector3(away, 0f, 0f)).Created;
        match.StageGoods(site, StoreRole.Site, [new GoodAmount(TestColonies.Planks, 5)]);
        int planks = TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks];

        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, site);

        Assert.Equal((isServed ? 5 : 0, isServed ? 0 : 5), (TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks] - planks, match.Piles.Sum(crate => crate.Amount)));
    }

    [Fact]
    public void ASiteWaitsForGoodsAndGivesBackOnlyWhatWasBrought()
    {
        Match match = TestColonies.Begin();
        EntityId[] workers = TestColonies.WorkersOf(match);
        GoodAmounts opening = TestMatches.GoodsOf(match, SideId.Cyan);
        EntityId site = Place(match, TestColonies.Depot);

        TestOrders.For(match, MatchOrderKind.Build, workers, site);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(0f, match.GetBuilding(site).ConstructionElapsed);

        TestColonies.Carry(match, workers, site);
        TestMatches.RunUntil(match, () => TestColonies.In(match, site, StoreRole.Site).Total >= 8, 30f);
        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, site);
        TestMatches.RunUntil(match, () => TestColonies.WorkersOf(match).All(match.IsUnitIdle), 30f);

        // No work was done, so all comes back, and so does what was still on its way.
        Assert.False(match.TryGetBuilding(site, out _));
        TestColonies.Carry(match, workers, TestColonies.HqOf(match));
        TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan) == opening, 20f);
        Assert.Equal(opening, TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void ABuildingThatGoesLeavesItsGoodsToWhoeverPicksThemUp()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId[] mills = [.. new[] { 10f, -10f }.Select(z => match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, match.GetBuilding(hq).Position + new Vector3(4f, 0f, z)))];
        foreach (EntityId mill in mills)
        {
            match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 12)]);
            match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 7)]);
        }

        // Somebody is on the way to each of them all the while.
        TestColonies.Carry(match, TestColonies.WorkersOf(match), hq, mills[0]);
        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, mills[0]);
        Assert.Equal(OrderRejection.NothingToCarry, TestColonies.Carry(match, TestColonies.WorkersOf(match)[..1], hq, mills[0]).Rejection);
        int planks = TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks];
        TestMatches.RunUntil(match, () => !match.TryGetBuilding(mills[0], out _), 60f);
        TestMatches.RunUntil(match, () => TestColonies.WorkersOf(match).All(match.IsUnitIdle), 20f);
        Assert.Equal([7, 12], new[] { TestColonies.Planks, ShippedGoods.Wood }.Select(good => match.Piles.Where(crate => crate.Good == good).Sum(crate => crate.Amount)));

        // The HQ has haulers again: they bring all of it in.
        match.Stores!.At(hq)!.Haulers = 4;
        Assert.True(TestMatches.RunUntil(match, () => match.Piles.Count == 0, 60f));
        match.Stores.At(hq)!.Haulers = 0;
        TestMatches.RunUntil(match, () => TestColonies.WorkersOf(match).All(match.IsUnitIdle), 20f);
        int inHq = TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks];
        Assert.Equal(planks + 14, inHq + TestColonies.In(match, mills[1], StoreRole.OutTray)[TestColonies.Planks]); // They served the other Mill meanwhile.

        TestColonies.Carry(match, TestColonies.WorkersOf(match)[..1], mills[1], hq, ShippedGoods.Wood);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, mills[1]));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(inHq, TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Planks]);
        Assert.Empty(match.Stores.Hauls);
    }

    [Fact]
    public void WhoeverDiesOnTheWayLosesOnlyWhatItHolds()
    {
        Match match = TestColonies.Begin();
        EntityId worker = TestColonies.WorkersOf(match)[0];
        EntityId site = Place(match, TestColonies.Depot);
        int opening = TestMatches.GoodsOf(match, SideId.Cyan).Total;
        TestColonies.Carry(match, [worker], site);
        TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.HasCargo, 30f);
        int held = match.GetUnit(worker).Gathering!.CargoAmount;

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, worker));

        Assert.True(held > 0);
        Assert.Equal(opening - held, TestMatches.GoodsOf(match, SideId.Cyan).Total);
        Assert.Empty(match.Stores!.Hauls);
    }

    [Fact]
    public void AFactoryStopsWhenItsOutTrayIsFullAndTheTraySizeSaysWhen()
    {
        Match match = TestColonies.Begin();
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(12f, 0f, 0f));
        TestOrders.For(match, MatchOrderKind.Crew, TestColonies.WorkersOf(match)[..2], mill);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 200)]);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetTraySize(SideId.Cyan, mill, TraySize.Lean));

        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);
        GoodAmounts lean = TestColonies.In(match, mill, StoreRole.OutTray);
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetBuilding(mill, out BuildingView view));
        Assert.Equal(ProductionBlock.OutTrayFull, view.Detail!.AutomaticFactory!.Block);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetTraySize(SideId.Cyan, mill, TraySize.Normal));
        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);

        LocalStoresRecord rules = match.Mode.Stores!;
        int batch = match.ActiveRecipeOf(match.GetBuilding(mill))!.Outputs[TestColonies.Planks];
        Assert.Equal(batch * rules.LeanBatches, lean[TestColonies.Planks]);
        Assert.Equal(batch * rules.NormalBatches, TestColonies.In(match, mill, StoreRole.OutTray)[TestColonies.Planks]);
    }

    [Fact]
    public void AWorkerUnloadsAtTheNearestPlaceThatTakesTheGood()
    {
        Match match = TestColonies.Begin();
        Vector3 deposit = match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(20f, 0f, 0f);
        match.AddDeposit(TestColonies.Stone, deposit, 500);
        EntityId station = match.AddBuilding(SideId.Cyan, _stoneStation, deposit + new Vector3(-7f, 0f, 0f));
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, deposit + new Vector3(0f, 0f, 5f));
        EntityId worker = TestColonies.WorkerBeside(match, depot, new Vector3(3.5f, 0f, 0f));

        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        TestMatches.RunUntil(match, () => TestColonies.In(match, depot, StoreRole.Depot).Total > 0, 60f);

        Assert.True(TestColonies.In(match, depot, StoreRole.Depot)[TestColonies.Stone] > 0);
        Assert.Equal(0, TestColonies.In(match, station, StoreRole.OutTray).Total);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, depot));
        TestMatches.RunUntil(match, () => TestColonies.In(match, station, StoreRole.OutTray).Total > 0, 60f);
        Assert.True(TestColonies.In(match, station, StoreRole.OutTray)[TestColonies.Stone] > 0);
    }

    [Fact]
    public void RetrainingTakesFromTheDepotTheBuildingBelongsTo()
    {
        Match match = TestColonies.Begin(faction: ShippedCombhold.Id);
        Vector3 far = -match.GetBuilding(TestColonies.HqOf(match)).Position;
        EntityId yard = match.AddBuilding(SideId.Cyan, ShippedCombhold.RoyalYard, far);
        GoodAmounts cost = ShippedDefinitions.Retrain(ShippedCombhold.RoyalYard, ShippedCombhold.Worker, ShippedCombhold.Stinger).Cost;
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, cost); // At the HQ, out of the yard's reach.
        EntityId worker = TestColonies.WorkerBeside(match, yard, new Vector3(4f, 0f, 0f));
        GoodAmounts atHq = TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [worker], yard, ShippedCombhold.Stinger)).Succeeded);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Contains(match.Units, unit => unit.Id == worker); // Waiting outside: nothing it could be paid from is in reach.
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, far + new Vector3(0f, 0f, 7f));
        match.StageGoods(depot, StoreRole.Depot, cost);
        TestMatches.RunUntil(match, () => match.Units.All(unit => unit.Id != worker), 20f);

        Assert.Equal(0, TestColonies.In(match, depot, StoreRole.Depot).Total);
        GoodAmounts after = TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot);
        Assert.All(cost.Where(due => due.Good != ShippedGoods.Honey), due => Assert.Equal(atHq[due.Good], after[due.Good])); // Bees eat Honey all the while.
    }

    [Fact]
    public void AGuestSeesWhatLiesInTraysItsTeamSeesAndNoTotalsOfARival()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId hq = TestColonies.HqOf(match);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, match.GetBuilding(hq).Position + new Vector3(12f, 0f, 0f));
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 7)]);
        match.Fog.Refresh();
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Orange)).TryGetBuilding(mill, out _));
        match.SpawnUnit(SideId.Orange, match.GetUnit(TestColonies.WorkersOf(match)[0]).Definition, match.GetBuilding(mill).Position + new Vector3(5f, 0f, 0f));
        EntityId carrier = TestColonies.WorkerBeside(match, mill, new Vector3(0f, 0f, 4f));
        (match.GetUnit(carrier).Gathering!.CargoType, match.GetUnit(carrier).Gathering!.CargoAmount) = (TestColonies.Planks, 3);
        match.Stores!.At(hq)!.Haulers = 2;
        match.Stores.SetFirstCall(SideId.Cyan, mill);
        match.Fog.Refresh();

        MatchView rival = Observer.Observe(match, Viewer.Of(SideId.Orange));
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.True(rival.TryGetBuilding(mill, out BuildingView seen));
        Assert.True(own.TryGetBuilding(mill, out BuildingView mine));

        Assert.Equal(new GoodAmount(TestColonies.Planks, 3), Assert.Single(rival.Units, unit => unit.Load != null).Load); // What is in hands everyone sees.
        Assert.Equal(2, own.Buildings.Single(building => building.Id == hq).Detail!.Haulers!.Wanted);
        Assert.Equal(new HaulingView(hq, HaulingState.NoIdleWorkers), mine.Detail!.Hauling);
        Assert.True(mine.Detail.HasFirstCall);
        Assert.Equal(7, seen.StoreFor(StoreRole.OutTray)!.Held[TestColonies.Planks]);
        Assert.Equal(0, seen.StoreFor(StoreRole.OutTray)!.Limits.Total);
        Assert.Null(seen.Detail);
        Assert.Null(rival.SideOf(SideId.Cyan)!.Goods);
        Assert.True(mine.StoreFor(StoreRole.OutTray)!.Limits[TestColonies.Planks] > 0);
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Cyan), own.SideOf(SideId.Cyan)!.Goods);
        Assert.Equal(own with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View);
    }

    /// <summary>The Bots don't know this mode yet (#133). They may play it badly, with whatever Faction, but nothing may break.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(Worlds))]
    public void AMatchWithBotsOfEveryFactionPlaysOn(string world)
    {
        DefinitionId[] factions = [.. ShippedDefinitions.Create().Factions.Select(faction => faction.Id)];
        Assert.All(factions.Chunk(2), pair => PlayWithBots(world, pair, seconds: 120f));
    }

    /// <summary>The beginning of such a match.</summary>
    [Fact]
    public void BotsBeginAMatchWithoutBreakingIt() => PlayWithBots("forest_world", [TestFactions.Clankers, ShippedCombhold.Id], seconds: 15f);

    private static void PlayWithBots(string world, DefinitionId[] factions, float seconds)
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed)
            .InMode(TestColonies.Mode).InWorld(new DefinitionId(world)).WithFactions([.. factions.Append(TestFactions.Clankers).Take(2)]).WithBots().Build();

        stage.RunFor(seconds, _ => Assert.Null(stage.Match.FindGoodsError()));

        Assert.False(stage.Match.Outcome.IsOver);
    }

    private static EntityId Place(Match match, DefinitionId building)
    {
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, building, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(10f, 0f, 0f));
        Assert.True(placed.Succeeded, $"{building} was refused: {placed.Rejection}.");
        return placed.Created;
    }
}
