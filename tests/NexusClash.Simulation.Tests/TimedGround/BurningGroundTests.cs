using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.TimedGround;

/// <summary>Channels that fill with lava (ADR 0058): in which order, what is lost and what comes back, how a gate sends it elsewhere, who needs no fuel, and what a Bot does.</summary>
public sealed class BurningGroundTests
{
    private const int Middle = 1 << (ChannelsRecord.Middle - 1);

    /// <summary>The first Storm takes the middle, and with it whoever and whatever is there. A minute after it the Deposits there are richer than new, and the next Storm takes the others.</summary>
    [Fact]
    public void LavaTakesWhatStandsInItsChannelAndRenewsIt()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.CinderReach, ShippedElarans.Id);
        DepositState taken = match.Deposits.First(deposit => match.Map!.Terrain.MarkAt(deposit.Position) == ChannelsRecord.Middle);
        int usual = taken.RemainingYield;
        match.ExtractFromDeposit(taken.Id, usual);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, FreePlaceIn(match, Middle));
        EntityId far = match.AddBuilding(SideId.Cyan, TestColonies.Depot, FreePlaceIn(match, ~Middle));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 2f);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(Middle, match.GroundAhead.NextClosed);

        // Workers leave in time by themselves, a Guard doesn't.
        EntityId caught = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, match.GetBuilding(depot).Position);
        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround == Middle, 5f));
        TestMatches.RunTicks(match, match.Environment.TimedGround!.Burn!.FlowSeconds * TickRate.TicksPerSecond);

        Assert.DoesNotContain(match.Buildings, building => building.Id == depot && building.IsAlive);
        Assert.True(match.GetBuilding(far).IsAlive);
        Assert.DoesNotContain(match.Units, unit => unit.Id == caught && unit.IsAlive);

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.Equal(Middle, match.ClosedGround);
        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround == 0, 40f));
        Assert.Equal(usual * 3 / 2, taken.RemainingYield);
        Assert.Equal(0, match.GroundAhead.NextClosed & Middle);
    }

    /// <summary>
    /// Lava runs in from one end. A Worker without work leaves the channel before it comes. A Soldier doesn't, so its Side is told in time, and one who walks off as late as when the lava is at the end of the channel lives; one who stays dies once it is there, and not before.
    /// </summary>
    [Fact]
    public void WhoWalksOutAheadOfTheLavaLives()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.CinderReach, ShippedElarans.Id);
        MapTerrain terrain = match.Map!.Terrain;
        ChannelFlow flow = new(terrain);
        Vector3[] far = [.. Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.MarkAt(cell) == ChannelsRecord.Middle && flow.ShareAt(cell) is > 0.6f and < 0.9f).Select(cell => terrain.CellCenter(cell))
            .Where(at => terrain.IsAreaClosed(at, 0.5f, 0.5f, Middle) && !Enumerable.Range(0, 8).Any(i => terrain.MarkAt(at + (SimMath.Direction(i * SimMath.Pi / 4) * 2f)) == 0) && !match.Deposits.Any(deposit => UnitMover.FlatDistance(deposit.Position, at) < 3f))];
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), far[0]);
        EntityId leaves = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, far[far.Length / 2]);
        EntityId stays = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, far[^1]);
        int alarm = match.Environment.TimedGround!.Burn!.AlarmSeconds;
        match.StageWeather(WeatherPhase.Omen, secondsLeft: alarm + 1f);

        List<TickEvent> told = [];
        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround == Middle, alarm + 2f, told));

        Assert.Equal([(2, alarm), (2, 0)], told.OfType<UnitsInTheWay>().Select(each => (each.Count, each.Seconds)));
        Assert.Equal(0, terrain.MarkAt(match.GetUnit(worker).Position));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [leaves], match.Map!.GetHqPosition(SideId.Cyan), -1f, 1f)).Succeeded);
        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.True(match.GetUnit(stays).IsAlive);
        TestMatches.RunTicks(match, match.Environment.TimedGround.Burn.FlowSeconds * TickRate.TicksPerSecond);

        Assert.DoesNotContain(match.Units, unit => unit.Id == stays && unit.IsAlive);
        Assert.Contains(match.Units, unit => unit.Id == leaves && unit.IsAlive);
        Assert.Contains(match.Units, unit => unit.Id == worker && unit.IsAlive);
    }

    /// <summary>A Cart can't leave its road, so it doesn't drive into a channel that would fill before it is through, and is still there afterwards.</summary>
    [Fact]
    public void ACartWaitsOnTheBankInsteadOfDrivingIntoTheLava()
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        foreach (int cell in Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.XOf(cell) is >= 32 and < 44))
        {
            terrain.SetMark(cell, ChannelsRecord.Middle);
        }

        Match match = TestColonies.BeginOn(
            new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-20f, 0f, -20f), new Vector3(20f, 0f, -20f), []), TestFactions.Clankers, TestColonies.CinderReach);
        EntityId west = TestCarts.AddDepot(match, new Vector3(-10f, 0f, 14f), TestCarts.Wood, 0);
        EntityId east = TestCarts.AddDepot(match, new Vector3(18f, 0f, 14f), TestCarts.Ore, 0);
        TestMatches.RunTicks(match, 1);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(-7.5f, 0f, 14.5f), new Vector3(15.5f, 0f, 14.5f));
        match.StageGoods(west, StoreRole.Depot, [new GoodAmount(TestCarts.Wood, 100)]);
        EntityId id = match.AddCart(SideId.Cyan, west);
        TestColonies.WorkerBeside(match, west, new Vector3(0f, 0f, 3f));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart.IsOnRoad && cart.Position.X > -6f, 60f), TestCarts.Describe(cart));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 4f);
        TestMatches.RunTicks(match, 25 * TickRate.TicksPerSecond);

        Assert.Equal(Middle, match.ClosedGround);
        Assert.InRange(TestCarts.CartOf(match, id).Position.X, -5f, 0f);
    }

    /// <summary>Somebody at the gate of the middle shuts it for Stone, so the first Storm takes the channels beside the HQs instead. From the Omen on it is too late, and the next Storm finds every gate open.</summary>
    [Fact]
    public void AShutGateSendsTheLavaElsewhereOnce()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.CinderReach, ShippedElarans.Id);
        Vector3 gate = match.GateOf(ChannelsRecord.Middle)!.Value;
        int others = Enumerable.Range(2, MapTerrain.MostMarks - 1).Where(mark => match.GateOf(mark) != null).Sum(mark => 1 << (mark - 1));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), gate);
        int stone = TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone];

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.MoveGate(SideId.Cyan, [worker], gate)).Succeeded);
        TestMatches.RunTicks(match, 21 * TickRate.TicksPerSecond);

        Assert.Equal(Middle, match.ShutGates);
        Assert.Equal(stone - 20, TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone]);
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 2f);
        Assert.Equal(OrderRejection.TooLateForGate, TestMatches.Order(match, SideId.Cyan, MatchOrder.MoveGate(SideId.Cyan, [worker], gate)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround != 0, 5f));
        Assert.Equal((others, 0), (match.ClosedGround, match.ShutGates));
    }

    /// <summary>A Generator beside a channel makes power without any Coal; one further away stays dark.</summary>
    [Fact]
    public void NothingNeedsFuelBesideAChannel()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.CinderReach, TestFactions.Clankers);
        EntityId near = match.AddBuilding(SideId.Cyan, TestPower.Generator, PlaceBeside(match, 3f, 5f));
        EntityId far = match.AddBuilding(SideId.Cyan, TestPower.Generator, PlaceBeside(match, 14f, 30f));

        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);

        Assert.Equal((true, false), (match.IsOnHotGround(match.GetBuilding(near)), match.IsOnHotGround(match.GetBuilding(far))));
        Assert.Equal((true, false), (match.GetBuilding(near).Power.IsLit, match.GetBuilding(far).Power.IsLit));
    }

    /// <summary>With the Omen a Bot takes down what it has where the lava will be, and leaves alone what stands elsewhere.</summary>
    [Fact]
    public void ABotTakesDownWhatTheLavaWouldTake()
    {
        MatchRunner runner = BotMatches.Create(4242, environment: TestColonies.CinderReach, mode: TestColonies.Mode, factions: [ShippedElarans.Id, ShippedElarans.Id]);
        Match match = runner.Match;
        EntityId doomed = match.AddBuilding(SideId.Cyan, TestColonies.Depot, FreePlaceIn(match, Middle));
        EntityId safe = match.AddBuilding(SideId.Cyan, TestColonies.Depot, FreePlaceIn(match, ~Middle));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 60f);

        for (int i = 0; i < 3 * TickRate.TicksPerSecond; i++)
        {
            runner.Step();
        }

        Assert.DoesNotContain(match.Buildings, building => building.Id == doomed && building is { IsAlive: true, IsDeconstructing: false });
        Assert.False(match.GetBuilding(safe).IsDeconstructing);
    }

    private static Vector3 FreePlaceIn(Match match, int marks) => Place(match, (terrain, cell) => terrain.IsAreaClosed(terrain.CellCenter(cell), 2f, 2f, marks) && !terrain.IsAreaClosed(terrain.CellCenter(cell), 2f, 2f, ~marks));

    private static Vector3 PlaceBeside(Match match, float from, float to)
    {
        MapTerrain terrain = match.Map!.Terrain;
        int[] away = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => terrain.MarkAt(cell) != 0, borderIsSource: false);
        return Place(match, (_, cell) => away[cell] * MapTerrain.CellSize / GroundDistanceField.StraightCost is float metres && metres >= from && metres <= to);
    }

    /// <summary>The first place for which <paramref name="fits"/> holds and where nothing stands.</summary>
    private static Vector3 Place(Match match, System.Func<MapTerrain, int, bool> fits)
    {
        MapTerrain terrain = match.Map!.Terrain;
        return terrain.CellCenter(Enumerable.Range(0, terrain.CellCount).First(cell => terrain.IsWalkable(cell) && fits(terrain, cell)
            && !match.Deposits.Any(deposit => UnitMover.FlatDistance(deposit.Position, terrain.CellCenter(cell)) < 5f)
            && !match.Buildings.Any(building => UnitMover.FlatDistance(building.Position, terrain.CellCenter(cell)) < 7f)));
    }
}
