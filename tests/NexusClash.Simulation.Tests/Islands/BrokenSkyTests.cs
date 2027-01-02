using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Wildlife;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Islands;

/// <summary>A world of islands (ADR 0056), on its own Map: what is left of the Crystal under a small one decides whether it takes buildings and whether it is still there after the next Storm.</summary>
public sealed class BrokenSkyTests
{
    private static readonly DefinitionId _world = new("broken_sky");

    /// <summary>The whole way down: it leans and takes no buildings, then everybody is told, and only the Storm after that takes it and what stands on it. Everybody on it lives.</summary>
    [Fact]
    public void AnIslandWithoutCrystalFallsInTheNextStormAndTakesEverythingButThePeople()
    {
        Match match = WildlifeMapTests.Begin(_world, MatchFormat.OneVsOne, 7919);
        match.Step();
        IslandState island = match.Islands[0];
        int mask = 1 << (island.Mark - 1);
        MapTerrain terrain = match.Map!.Terrain;
        DepositState[] keel = [.. match.Deposits.Where(deposit => deposit.Good == ShippedGoods.Crystal && terrain.MarkAt(deposit.Position) == island.Mark)];
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, FreeOn(match, island.Mark));
        UnitState worker = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), island.Center));

        keel[^1].Extract(1, null);
        foreach (DepositState deposit in keel.SkipLast(1))
        {
            deposit.Extract(deposit.RemainingYield, null);
        }

        keel[^1].Extract(keel[^1].RemainingYield - 1, null);
        Assert.Contains(RunTicks(match, 20), news => news is IslandLeans leans && leans.Mark == island.Mark);
        Assert.Equal(OrderRejection.IslandLeans, Place(match, TestColonies.Depot, FreeOn(match, island.Mark)).Rejection);

        keel[^1].Extract(1, null);
        Assert.Contains(RunTicks(match, 20), news => news is IslandWillFall falls && falls.Mark == island.Mark);
        Assert.Contains(TestDeals.Seen(match, SideId.Cyan).Ground!.Islands, seen => seen.Mark == island.Mark && seen.Falls);
        Assert.True(match.GetBuilding(depot).IsAlive);

        match.StageWeather(WeatherPhase.Omen, 1f);
        Assert.Contains(RunTicks(match, 2 * TickRate.TicksPerSecond), news => news is IslandFell fell && fell.Mark == island.Mark);
        Assert.DoesNotContain(match.Buildings, building => building.Id == depot && building.IsAlive);
        Assert.True(worker.IsAlive);
        Assert.NotEqual(island.Mark, terrain.MarkAt(worker.Position));

        // The bridges open again after the Storm. The island never does.
        match.StageWeather(WeatherPhase.Storm, 1f);
        RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(mask, match.ClosedGround);
    }

    /// <summary>Mined out while the Omen is on, an island stays up in the Storm that follows: everybody has a whole Omen to get off.</summary>
    [Fact]
    public void AStormThatIsAlreadyComingTakesNoIsland()
    {
        Match match = WildlifeMapTests.Begin(_world, MatchFormat.OneVsOne, 7919);
        match.Step();
        IslandState island = match.Islands[0];
        match.StageWeather(WeatherPhase.Omen, 2f);
        foreach (DepositState deposit in match.Deposits.Where(deposit => deposit.Good == ShippedGoods.Crystal && match.Map!.Terrain.MarkAt(deposit.Position) == island.Mark).ToArray())
        {
            deposit.Extract(deposit.RemainingYield, null);
        }

        RunTicks(match, 4 * TickRate.TicksPerSecond);

        Assert.Equal((WeatherPhase.Storm, 0), (match.Weather!.Phase, match.ClosedGround & (1 << (island.Mark - 1))));
        Assert.Equal(2, island.FallsInStorm);
    }

    private static OrderOutcome Place(Match match, DefinitionId building, Vector3 at) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, building, match.BuildGrid.Near(match.Definitions.GetBuilding(building), at)));

    /// <summary>Open ground for a Depot on the island with <paramref name="mark"/>.</summary>
    private static Vector3 FreeOn(Match match, int mark)
    {
        MapTerrain terrain = match.Map!.Terrain;
        IEnumerable<Vector3> spots = Enumerable.Range(0, terrain.CellCount).Where(cell => terrain.MarkAt(cell) == mark).Select(cell => terrain.CellCenter(cell));
        return spots.First(spot => match.CheckPlacement(SideId.Cyan, TestColonies.Depot, match.BuildGrid.Near(match.Definitions.GetBuilding(TestColonies.Depot), spot)).Rejection is PlacementRejection.None or PlacementRejection.IslandLeans
            && Enumerable.Range(0, 9).All(i => terrain.MarkAt(spot + new Vector3((i % 3) - 1, 0f, (i / 3) - 1) * 2f) == mark));
    }

    private static List<TickEvent> RunTicks(Match match, int ticks)
    {
        List<TickEvent> news = [];
        for (int i = 0; i < ticks; i++)
        {
            news.AddRange(match.Step().Events);
        }

        return news;
    }
}
