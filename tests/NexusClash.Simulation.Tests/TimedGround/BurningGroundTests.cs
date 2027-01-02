using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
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

        // Workers leave in time by themselves, so this one is put back at the last moment.
        EntityId caught = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), match.GetBuilding(depot).Position);
        Assert.True(TestMatches.RunUntil(match, () => match.GroundAhead.ClosesIn(ChannelsRecord.Middle) <= 2, 5f));
        match.GetUnit(caught).Position = taken.Position;
        Assert.True(TestMatches.RunUntil(match, () => match.ClosedGround == Middle, 5f));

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
