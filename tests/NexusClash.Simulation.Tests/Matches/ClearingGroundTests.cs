using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>What happens when players clear pieces of a fill (<see cref="FillRecord"/>) by an Order, for a building or for a road.</summary>
public sealed class ClearingGroundTests
{
    private const ulong Guest = 2;
    private const int Load = 10;
    private const int Amount = 25;
    private const float SecondsEach = 5f;

    // It grows back at once and refills far faster than one Worker clears it, wherever Deposits grow.
    private static readonly FillRecord _grove = new()
    {
        Id = new DefinitionId("grove"),
        Good = ShippedGoods.Ore,
        FootprintCells = 3,
        Light = new(30, Amount),
        Medium = new(45, Amount),
        Dense = new(60, Amount),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = SecondsEach,
        Returns = FillReturn.GrowsBack,
        BlocksSight = true,
        SightDepth = 4f,
    };

    private static readonly DepositGrowthRecord _growth = new()
    {
        HealthyShare = 0.25f,
        RefillSeconds = 1f,
        SlowRefillSeconds = 1f,
        ReturnSeconds = 1f,
        ReturnShare = 0.1f,
        SteadySeconds = 20f,
    };

    private static readonly MatchModeRecord _carried = TestMatches.ShortCombat with { ClearedGoodsSeconds = 60f, CarriesClearedGoods = true };

    /// <summary>Four Workers before a wood 6 deep: nobody stands about, nobody joins another while there is a piece for each, and what lies outside the area stays. In the Fog they go on as they see further in.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkersShareAnAreaAndClearItInwards(bool fogOfWar)
    {
        Match match = NewMatch(fogOfWar: fogOfWar);
        EntityId[] wood = Wood(match, columns: 6, rows: 6, new Vector3(-7.5f, 0f, -3.5f));
        EntityId[] workers = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-6f + (3f * i), 0f, -8f)))];
        ClearArea area = new(new Vector3(0f, 0f, 1f), 6f, 6.1f, 0);
        EntityId[] meant = [.. wood.Where(id => area.Contains(match.GetDeposit(id).Position))];
        Assert.InRange(meant.Length, 12, wood.Length - 12);
        TestMatches.RunTicks(match, 1);

        Assert.True(Clear(match, area, workers).Succeeded);
        int crowded = 0;
        int ticks = 0;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            ticks++;
            EntityId[] at = [.. workers.Select(id => match.PieceClearedBy(id)?.Id ?? EntityId.None).Where(id => !id.IsNone)];
            crowded += at.Length - at.Distinct().Count();
            return meant.All(id => match.GetDeposit(id).IsDepleted);
        }, meant.Length * SecondsEach));

        Assert.All(wood.Except(meant), id => Assert.Equal(Amount, match.GetDeposit(id).RemainingYield));
        Assert.InRange(crowded, 0, ticks / 4);
        Assert.InRange(ticks * TickRate.TickSeconds, 0f, (meant.Length * SecondsEach / workers.Length) + 25f);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.All(workers, id => Assert.True(match.IsUnitIdle(id)));
        Assert.All(workers, id => Assert.Equal(Load, match.GetUnit(id).Gathering!.CargoAmount));
        Assert.Empty(match.Piles);
    }

    /// <summary>A stroke round two sides of a wood takes what the brush went over and leaves the rest, also what the rectangle round it holds. One that no brush can paint is refused.</summary>
    [Fact]
    public void WorkersClearWhatWasPainted()
    {
        Match match = NewMatch(fogOfWar: true);
        EntityId[] wood = Wood(match, columns: 6, rows: 6, new Vector3(-7.5f, 0f, -3.5f));
        EntityId[] workers = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-9f + (2f * i), 0f, -8f)))];
        ClearStroke stroke = new(8, [.. new Vector3[] { new(-7.5f, 0f, -3.5f), new(-7.5f, 0f, 11.5f), new(4.5f, 0f, 11.5f) }.Select(ClearStroke.Corner.At)]);
        EntityId[] meant = [.. wood.Where((_, i) => i % 6 == 0 || (i >= 30 && i % 6 < 5))];
        TestMatches.RunTicks(match, 1);

        Assert.All(new[] { stroke with { Radius = 1 }, stroke with { Radius = 100_000 }, stroke with { Corners = [] }, stroke with { Corners = [new(int.MaxValue, 0)] } },
            bad => Assert.Equal(OrderRejection.InvalidOrder, Clear(match, ClearArea.Of(bad), workers).Rejection));
        Assert.True(Clear(match, ClearArea.Of(stroke), workers).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => workers.All(match.IsUnitIdle), meant.Length * SecondsEach));

        Assert.Equal(meant, wood.Where(id => match.GetDeposit(id).IsDepleted));
    }

    /// <summary>What is ordered shows to the whole Team and nobody else, whichever Workers do it, until the last of them is done with it or told something else. The same goes for the ground of a site, until that is cancelled.</summary>
    [Fact]
    public void TheTeamSeesWhatIsToBeClearedUntilTheOrderEnds()
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: true, format: MatchFormat.TwoVsTwo, definitions: NewMatch().Definitions);
        EntityId first = match.AddFill(_grove.Id, new Vector3(-6.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId second = match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        SideId ally = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).First(side => side != SideId.Cyan);
        SideId enemy = MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[0];
        EntityId[] workers = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-6f + i, 0f, -3f)))];
        match.SpawnUnit(enemy, TestMatches.Worker, new Vector3(-3f, 0f, -4f));
        TestMatches.RunTicks(match, 1);
        var painted = ClearArea.Of(new ClearStroke(8, [ClearStroke.Corner.At(new Vector3(0.5f, 0f, 0.5f))]));

        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, workers, first).Succeeded);
        var next = MatchOrder.Clear(SideId.Cyan, workers, painted);
        Assert.True(TestMatches.Order(match, SideId.Cyan, next with { Value = next.Value | MatchOrder.QueuedFlag }).Succeeded);
        Assert.Equal([first, second], Marked(SideId.Cyan));
        Assert.Equal([first, second], Marked(ally));
        Assert.Empty(Marked(enemy));

        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(first).IsDepleted, SecondsEach + 5f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 2);
        Assert.Equal([second], Marked(SideId.Cyan));
        Assert.True(TestOrders.Move(match, workers, new Vector3(-6f, 0f, -10f)).Succeeded);
        Assert.Empty(Marked(SideId.Cyan));

        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, new Vector3(1f, 0f, 1f)).Succeeded);
        Assert.Equal([second], Marked(SideId.Cyan));
        Assert.Equal([second], Marked(ally));
        Assert.Empty(Marked(enemy));
        Assert.Null(GroundToClear.Of(Observer.Observe(match, Viewer.Spectator), match.Definitions, match.Settings));
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, match.Buildings[^1].Id).Succeeded);
        TestMatches.RunTicks(match, 2);
        Assert.Empty(Marked(SideId.Cyan));

        EntityId[] Marked(SideId side) => MarkedFor(match, side);
    }

    /// <summary>It keeps its first load, and one whose hands are full of something else keeps that.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(60f)]
    public void WhatNobodyHasAHandFreeForLiesThereWhereTheModeHasPiles(float secondsOnTheGround)
    {
        Match match = NewMatch(TestMatches.ShortCombat with { ClearedGoodsSeconds = secondsOnTheGround });
        EntityId first = match.AddFill(_grove.Id, new Vector3(-4.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId second = match.AddFill(_grove.Id, new Vector3(5.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId free = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4.5f, 0f, -3f));
        EntityId laden = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(5.5f, 0f, -3f));
        match.SetWorkerCargo(laden, ShippedGoods.Wood, 3);

        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, [free], first).Succeeded);
        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, [laden], second).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(first).IsDepleted && match.GetDeposit(second).IsDepleted, SecondsEach + 5f));

        Assert.Equal((ShippedGoods.Ore, Load), (match.GetUnit(free).Gathering!.CargoType!.Value, match.GetUnit(free).Gathering!.CargoAmount));
        Assert.Equal((ShippedGoods.Wood, 3), (match.GetUnit(laden).Gathering!.CargoType!.Value, match.GetUnit(laden).Gathering!.CargoAmount));
        int[] expected = secondsOnTheGround > 0f ? [Amount - Load, Amount] : [];
        Assert.Equal(expected, match.Piles.Select(pile => pile.Amount).Order());
    }

    /// <summary>One comes with something else in its hands and brings that home first. The piece stands as it was left meanwhile, and the Worker is done only once its last load is home too.</summary>
    [Fact]
    public void WhereGoodsAreCarriedHomeAWorkerBringsAllOfThemLoadByLoad()
    {
        Match match = NewMatch(_carried);
        EntityId piece = match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        Finished(match, TestMatches.OreStation, new Vector3(10f, 0f, 1f));
        Finished(match, TestMatches.Station, new Vector3(-10f, 0f, 1f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0.5f, 0f, -3f));
        match.SetWorkerCargo(worker, ShippedGoods.Wood, 3);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);

        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, [worker], piece).Succeeded);
        int trips = 0;
        bool wasAway = false;
        List<int> leftBehind = [];
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            bool isAway = match.GetUnit(worker).Gathering!.Phase != GatheringPhase.Idle;
            if (isAway && !wasAway)
            {
                trips++;
                leftBehind.Add(match.GetDeposit(piece).RemainingYield);
                Assert.Equal(UnitActivityKind.DeliveringCargo, Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(unit => unit.Id == worker).Detail!.Activity.Kind);
            }

            wasAway = isAway;
            return match.IsUnitIdle(worker);
        }, 90f));

        Assert.Equal([Amount, Amount - Load, Amount - (2 * Load), 0], leftBehind);
        Assert.Equal(4, trips);
        Assert.Equal(3, Gained(match, before, ShippedGoods.Wood));
        Assert.Equal(Amount, Gained(match, before, ShippedGoods.Ore));
        Assert.Empty(match.Piles);
    }

    /// <summary>Without a building that takes the Goods they lie there. Once one is finished the Workers use it, also those who stand in the middle of their work.</summary>
    [Fact]
    public void WhatCanBeBroughtNowhereLiesThereUntilAStationStands()
    {
        Match match = NewMatch(_carried);
        EntityId[] wood = Wood(match, columns: 2, rows: 1, new Vector3(-4.5f, 0f, 0.5f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-4.5f, 0f, -3f));
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.True(Clear(match, new ClearArea(new Vector3(-3f, 0f, 0.5f), 5f, 3f, 0), worker).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => wood.Any(id => match.GetDeposit(id).IsDepleted), SecondsEach + 5f));
        Assert.Equal(Amount - Load, Assert.Single(match.Piles).Amount);

        Finished(match, TestMatches.OreStation, new Vector3(8f, 0f, 1f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(worker), 90f));

        Assert.All(wood, id => Assert.True(match.GetDeposit(id).IsDepleted));
        Assert.Equal(2 * Amount, Gained(match, before, ShippedGoods.Ore) + match.Piles.Sum(pile => pile.Amount));
        Assert.True(Gained(match, before, ShippedGoods.Ore) >= Amount);
    }

    /// <summary>Three share the ground of a site: it gets finished before the last loads go home, and nothing is lost on the way.</summary>
    [Fact]
    public void ASiteIsBuiltBeforeTheLastLoadsGoHome()
    {
        Match match = NewMatch(_carried);
        EntityId[] wood = Wood(match, columns: 2, rows: 2, new Vector3(-0.5f, 0f, 0.5f));
        Finished(match, TestMatches.OreStation, new Vector3(12f, 0f, 1f));
        EntityId[] workers = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(2f * i, 0f, -4f)))];
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new Vector3(1f, 0f, 2f)).Succeeded);
        BuildingState site = match.Buildings[^1];
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, workers, site.Id).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !site.IsUnderConstruction, 120f));
        Assert.Contains(workers, id => match.GetUnit(id).Gathering!.HasCargo);
        Assert.True(TestMatches.RunUntil(match, () => workers.All(match.IsUnitIdle), 30f));

        Assert.Equal(wood.Count(id => match.GetDeposit(id).IsDepleted) * Amount, Gained(match, before, ShippedGoods.Ore));
        Assert.All(workers, id => Assert.False(match.GetUnit(id).Gathering!.HasCargo));
        Assert.Empty(match.Piles);
    }

    /// <summary>Otherwise a piece that refills faster than one Worker clears it would never go.</summary>
    [Fact]
    public void APieceDoesNotRefillWhileItIsCleared()
    {
        Match match = NewMatch(TestMatches.ShortCombat with { DepositGrowth = _growth });
        EntityId piece = match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0.5f, 0f, -3f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, [worker], piece).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(piece).RemainingYield <= Amount / 2, SecondsEach + 5f));
        TestMatches.RunTicks(match, 5);
        Assert.InRange(match.GetDeposit(piece).RemainingYield, 1, Amount / 2);

        Assert.True(TestOrders.Move(match, [worker], new Vector3(0.5f, 0f, -10f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(piece).RemainingYield == Amount, 5f));
    }

    /// <summary>A rock with three to give moves for its players long before the first of them comes out. Whoever looks away isn't told how it goes on.</summary>
    [Fact]
    public void WhoSeesAPieceIsToldHowMuchOfTheWorkIsDone()
    {
        FillRecord rock = _grove with { Dense = new(60, 3), SecondsToRemove = 30f, Returns = FillReturn.Never };
        Match match = NewMatch(fogOfWar: true, fill: rock);
        EntityId piece = match.AddFill(rock.Id, new Vector3(-12.5f, 0f, 12.5f), FillDensity.Dense);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-12.5f, 0f, 9.5f));
        match.Fog.Refresh();
        Assert.True(TestOrders.For(match, MatchOrderKind.Clear, [worker], piece).Succeeded);
        TestMatches.RunTicks(match, 6 * TickRate.TicksPerSecond);

        MatchView guest = AtGuest(match, SideId.Cyan);
        DepositView shown = Assert.Single(guest.Deposits);
        Assert.Equal(3, shown.Yield);
        Assert.InRange(shown.ClearedPercent, 14, 20);
        Assert.Equal(shown.ClearedPercent, Assert.Single(guest.Units).Detail!.Activity.ClearedPercent);

        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(piece).RemainingYield == 1, 20f));
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.InRange(Assert.Single(AtGuest(match, SideId.Cyan).Deposits).ClearedPercent, 80, 86);

        Assert.True(TestOrders.Move(match, [worker], new Vector3(14f, 0f, -14f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Fog.IsDepositVisible(SideId.Cyan, piece), 30f));
        shown = Assert.Single(AtGuest(match, SideId.Cyan).Deposits);
        Assert.Equal((1, 0), (shown.Yield, shown.ClearedPercent));
    }

    /// <summary>The site keeps its place and is in nobody's way until the last piece is gone. Whoever takes over goes on where the first Worker left off, and nothing grows back on its ground.</summary>
    [Fact]
    public void ABuildingInAWoodHasItsGroundClearedFirst()
    {
        Match match = NewMatch(TestMatches.ShortCombat with { DepositGrowth = _growth });
        Wood(match, columns: 3, rows: 3, new Vector3(-2.5f, 0f, 0.5f));
        EntityId[] workers = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(3f * i, 0f, -5f)))];
        BuildPlacement place = match.BuildGrid.Near(match.Definitions.GetBuilding(TestMatches.OreStation), new Vector3(1f, 0f, 1f));
        var offer = ClearingPreview.ForBuilding(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, TestMatches.OreStation, place);
        EntityId[] inTheWay = [.. offer.Pieces.Select(piece => piece.Id)];
        Assert.InRange(inTheWay.Length, 2, 6);
        Assert.Equal(inTheWay.Length * SecondsEach, offer.Seconds, 0.01f);

        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, place).Succeeded);
        BuildingState site = match.Buildings[^1];
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [workers[0]], site.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => inTheWay.Any(id => match.GetDeposit(id).IsDepleted), 20f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, workers[0]));
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.True(site.WaitsForGround);
        Assert.Equal(0f, site.ConstructionProgress);

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [workers[1]], site.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !site.IsUnderConstruction, (inTheWay.Length * (SecondsEach + 5f)) + 30f));
        Assert.All(inTheWay, id => Assert.True(match.GetDeposit(id).IsDepleted));
    }

    /// <summary>Workers could only stand before a closed wood. Those behind it count too, and a way that somebody cut. The players' Guest is told the same as the Host.</summary>
    [Fact]
    public void ASiteNobodyCanGetToIsRefused()
    {
        Match match = NewMatch();
        Wood(match, columns: 9, rows: 9, new Vector3(-12.5f, 0f, -12.5f));
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, -15f));
        Vector3 deep = new(1f, 0f, 1f);
        Vector3 edge = new(1f, 0f, -12f);
        TestMatches.RunTicks(match, 1);

        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, deep));
        Assert.Equal(PlacementRejection.None, AnswerAt(match, edge));
        Assert.Equal(OrderRejection.NoWayThere, TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, deep).Rejection);

        match.StageCleared(new Vector3(-9.5f, 0f, 8.5f), new Vector2(1f, 1f));
        EntityId behind = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-9.5f, 0f, 8.5f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(PlacementRejection.None, AnswerAt(match, new Vector3(-9f, 0f, 5f)));
        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, deep));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, behind));
        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, new Vector3(-9f, 0f, 5f)));

        match.StageCleared(new Vector3(-0.5f, 0f, -8f), new Vector2(1f, 6f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(PlacementRejection.None, AnswerAt(match, deep));
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, deep).Succeeded);
    }

    /// <summary>The answer goes by the pieces the Team knows to stand: one it never found closes no way, and one that fell out of its sight still does.</summary>
    [Fact]
    public void WhetherAWayLeadsToASiteTellsNothingOfWhatIsHidden()
    {
        Match match = NewMatch(fogOfWar: true);
        EntityId[] ring = Wood(match, columns: 9, rows: 9, new Vector3(-12.5f, 0f, -12.5f));
        match.StageCleared(Vector3.Zero, new Vector2(10f, 10f));
        match.AddFill(_grove.Id, new Vector3(0.5f, 0f, 0.5f), FillDensity.Dense);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, -15f));
        match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-7f, 0f, -6f));
        match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(7f, 0f, -6f));
        TestMatches.RunTicks(match, 1);
        Vector3 north = new(-0.5f, 0f, 11.5f);
        Assert.False(match.Fog.TeamOf(SideId.Cyan).HasDiscoveredDeposit(ring.Single(id => match.GetDeposit(id).Position == north)));
        Assert.Equal(PlacementRejection.None, AnswerAt(match, Vector3.One));

        EntityId[] scouts = Scouts();
        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, Vector3.One));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, scouts[0]));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, scouts[1]));
        TestMatches.RunTicks(match, 1);
        match.StageCleared(north, Vector2.One);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(PlacementRejection.NoWayThere, AnswerAt(match, Vector3.One));
        Scouts();
        Assert.Equal(PlacementRejection.None, AnswerAt(match, Vector3.One));

        EntityId[] Scouts()
        {
            EntityId[] sent = [.. new[] { -7f, 7f }.Select(x => match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(x, 0f, 7f)))];
            TestMatches.RunTicks(match, 1);
            return sent;
        }
    }

    /// <summary>A stake can stand among trees, and those under it stay marked for its Team. Once its ground is cleared nothing grows back there, while the place beside it is taken again.</summary>
    [Fact]
    public void StakedGroundStaysClear()
    {
        MatchDefinitions land = TestLand.Definitions();
        Match match = TestLand.OnFlatGround(definitions: land.With(
            modes: [.. land.Modes.Select(mode => mode with { DepositGrowth = _growth })],
            environments: [TestMatches.Forest with { Fills = [_grove] }]));
        EntityId[] wood = Wood(match, columns: 3, rows: 1, new Vector3(0.5f, 0f, 0.5f));
        TestMatches.SetGoods(match, SideId.Orange, []);
        TestMatches.RunTicks(match, 1);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(0.5f, 0f, -3f));
        Assert.True(TestLand.Stake(match, worker, TestMatches.Shed, match.GetDeposit(wood[0]).Position).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count == 1, 5f));
        Assert.Equal(wood[..2], MarkedFor(match, SideId.Orange));
        Assert.Empty(MarkedFor(match, SideId.Cyan));

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Clear(SideId.Orange, [worker], new ClearArea(new Vector3(3.5f, 0f, 0.5f), 6f, 2f, 0))).Succeeded);
        HashSet<EntityId> fallen = [];
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            fallen.UnionWith(wood.Where(id => match.GetDeposit(id).IsDepleted));
            return fallen.Count == wood.Length;
        }, 60f));
        Assert.True(TestOrders.Move(match, SideId.Orange, [worker], new Vector3(0.5f, 0f, -10f)).Succeeded);
        TestLand.RunSeconds(match, 5f);

        Assert.True(match.GetDeposit(wood[0]).IsDepleted);
        Assert.False(match.GetDeposit(wood[2]).IsDepleted);
    }

    [Fact]
    public void ASiteInAWoodIsTakenBackForAllItCost()
    {
        Match match = NewMatch();
        EntityId[] wood = Wood(match, columns: 2, rows: 2, new Vector3(-0.5f, 0f, 0.5f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(0f, 0f, -3f));
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.OreStation, new Vector3(1f, 0f, 2f)).Succeeded);
        EntityId site = match.Buildings[^1].Id;
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => wood.Any(id => match.GetDeposit(id).IsDepleted), 20f));

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, site).Succeeded);
        TestMatches.RunTicks(match, 2);

        Assert.Equal(before, TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.True(match.IsUnitIdle(worker));
    }

    /// <summary>What a player's Team hasn't found is in no count, and an Order for it is refused like one for open ground. Workers still go on to what they find in their area.</summary>
    [Fact]
    public void ClearingTellsNothingOfWhatIsHidden()
    {
        Match match = NewMatch(fogOfWar: true);
        EntityId near = match.AddFill(_grove.Id, new Vector3(-10.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId hidden = match.AddFill(_grove.Id, new Vector3(4.5f, 0f, 0.5f), FillDensity.Dense);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-14f, 0f, 0.5f));
        match.Fog.Refresh();
        Assert.False(match.Fog.TeamOf(SideId.Cyan).HasDiscoveredDeposit(hidden));
        ClearArea all = new(new Vector3(-2.5f, 0f, 0.5f), 10f, 3f, 0);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        MatchView guest = AtGuest(match, SideId.Cyan);
        Assert.All([view, guest], seen => Assert.Equal(near, Assert.Single(ClearingPreview.ForArea(seen, match.Definitions, match.Settings, all).Pieces).Id));

        Assert.Equal(OrderRejection.NothingToClear, TestOrders.For(match, MatchOrderKind.Clear, [worker], hidden).Rejection);
        Assert.Equal(OrderRejection.NothingToClear, Clear(match, all with { Center = new Vector3(4.5f, 0f, 0.5f), HalfWidth = 3f }, worker).Rejection);
        Assert.Equal(OrderRejection.NothingToClear, Clear(match, all with { Center = new Vector3(4.5f, 0f, 10f), HalfWidth = 3f }, worker).Rejection);

        Assert.True(Clear(match, all, worker).Succeeded);
        guest = AtGuest(match, SideId.Cyan);
        Assert.Equal(near, Assert.Single(guest.Deposits, piece => Assert.Single(guest.ClearOrders).IsFor(piece)).Id);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(near).IsDepleted, SecondsEach + 10f));
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(4.5f, 0f, -3f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(hidden).IsDepleted, SecondsEach + 15f));
    }

    /// <summary>A Faction whose roads are there at once waits for the ground too. Workers start at the rim, and nothing grows back on a planned road.</summary>
    [Theory]
    [InlineData("clankers")]
    [InlineData("gorrakai")]
    public void ARoadThroughAWoodIsClearedAndLaidFromItsRim(string faction)
    {
        Match match = TestColonies.BeginWith(
            definitions => definitions.With(
                modes: [.. definitions.Modes.Select(mode => mode with { DepositGrowth = _growth })],
                environments: [.. definitions.Environments.Select(world => world with { Fills = [_grove], Modes = [] })]),
            new DefinitionId(faction));
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new(TestColonies.Stone, 100), new(TestColonies.Planks, 100)]);
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        Vector3 at = match.BuildGrid.SnapFootprint(hq + new Vector3(12f, 0f, 0f), _grove.Footprint);
        EntityId[] wood = Wood(match, columns: 3, rows: 3, at - new Vector3(0f, 0f, 3f));
        EntityId[] workers = [.. TestColonies.WorkersOf(match).Take(2)];

        Vector3 start = at - new Vector3(3f, 0f, 0f);
        Vector3 end = at + new Vector3(9f, 0f, 0f);
        Assert.True(TestRoads.Place(match, RoadKind.Dirt, start, end, workers).Succeeded);
        Assert.NotEmpty(match.Roads!.PlansOf(SideId.Cyan));
        Assert.Equal(3, MarkedFor(match, SideId.Cyan).Length);
        Assert.True(TestMatches.RunUntil(match, () => match.Roads.PlansOf(SideId.Cyan).Count == 0, 120f));

        for (float x = start.X; x <= end.X; x++)
        {
            Assert.Equal(RoadKind.Dirt, TestRoads.At(match, start with { X = x }).Kind);
        }

        Assert.Equal(3, wood.Count(id => match.GetDeposit(id).IsDepleted));
        Assert.Empty(MarkedFor(match, SideId.Cyan));
    }

    /// <summary>What Cyan is told of an Ore Station near <paramref name="at"/>, on the Host and at a Guest alike.</summary>
    private static PlacementRejection AnswerAt(Match match, Vector3 at)
    {
        PlacementRejection answer = match.CheckPlacement(SideId.Cyan, TestMatches.OreStation, at).Rejection;
        Assert.Equal(answer, PlacementPreview.Check(AtGuest(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestMatches.OreStation, at).Rejection);
        return answer;
    }

    /// <summary>The standing pieces that show at a Guest on <paramref name="side"/> as about to be cleared.</summary>
    private static EntityId[] MarkedFor(Match match, SideId side)
    {
        MatchView view = AtGuest(match, side);
        GroundToClear ground = GroundToClear.Of(view, match.Definitions, match.Settings)!;
        return [.. view.Deposits.Where(piece => !piece.IsDepleted && ground.Holds(piece)).Select(piece => piece.Id)];
    }

    /// <summary>The view of <paramref name="side"/> as a LAN Guest gets it.</summary>
    private static MatchView AtGuest(Match match, SideId side)
    {
        SnapshotOutbox host = new();
        host.Begin([Guest]);
        return new SnapshotInbox().Read(host.Next(Guest, Observer.Observe(match, Viewer.Of(side)), [])).View;
    }

    private static void Finished(Match match, DefinitionId building, Vector3 at) =>
        match.AddBuilding(SideId.Cyan, building, at);

    private static int Gained(Match match, GoodAmounts before, DefinitionId good) => TestMatches.GoodsOf(match, SideId.Cyan)[good] - before[good];

    private static EntityId[] Wood(Match match, int columns, int rows, Vector3 corner) =>
        [.. from z in Enumerable.Range(0, rows) from x in Enumerable.Range(0, columns) select match.AddFill(_grove.Id, corner + new Vector3(3f * x, 0f, 3f * z), FillDensity.Dense)];

    private static OrderOutcome Clear(Match match, ClearArea area, params EntityId[] workers) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Clear(SideId.Cyan, workers, area));

    private static Match NewMatch(MatchModeRecord? mode = null, bool fogOfWar = false, FillRecord? fill = null) => TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: TestMatches.Definitions().With(
        modes: [mode ?? TestMatches.ShortCombat],
        environments: [TestMatches.Forest with { Fills = [fill ?? _grove] }]));
}
