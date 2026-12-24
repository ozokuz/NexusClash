using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// On Maps with High ground, Cliffs and Ramps the Bot picks Deposits and building sites by the ground
/// path its Workers walk, not by the straight line; on generated elevated Maps it gathers all three
/// Raw Goods, builds its economy and destroys a passive Side's HQ.
/// </summary>
public sealed class BotOnElevatedMapTests
{
    private static readonly DefinitionId _woodStation = new("wood_station");
    private static readonly DefinitionId _oreStation = new("ore_station");
    private static readonly DefinitionId _crystalStation = new("crystal_station");
    private static readonly DefinitionId _munitionsFactory = new("munitions_factory");
    private const float StationRange = 12f;

    [Fact]
    public void TheBotBuildsByTheDepositThatIsTheShortestWalkNotTheShortestLine()
    {
        // Orange stands high at (20, -20). Below the Cliff, Wood at (-4, -20) is 24 m away in a
        // straight line but a ~45 m walk round by the Ramp; up on its own level, Wood at (20, 12)
        // is 32 m away either way.
        Vector3 below = new(-4f, 0f, -20f);
        Vector3 level = new(20f, 0f, 12f);
        MatchRunner runner = OrangeBot(TestElevationMaps.TwoLevelMap(clusters: [Cluster(RawResourceType.Wood, below), Cluster(RawResourceType.Wood, level)]));

        BuildingState station = RunUntilPlaced(runner, _woodStation);

        Assert.True(Horizontal(station.Position, level) < StationRange, $"The Wood Station at {station.Position} is not by the Wood on Orange's level.");
        Assert.True(Horizontal(station.Position, below) > StationRange, $"The Wood Station at {station.Position} serves the Wood below the Cliff.");
    }

    [Fact]
    public void BuildingsNearTheHqSkipGroundBelowTheCliffThatIsALongWalkAway()
    {
        // Orange stands high at (6, -20), 4 m from the Cliff edge past its footprint; the low ground
        // just past the edge is close as the crow flies but a long walk round by the Ramp. Its
        // Deposits lie east, so only the buildings it puts near its HQ could go below.
        GeneratedCluster[] clusters =
        [
            Cluster(RawResourceType.Wood, new Vector3(26f, 0f, -28f)),
            Cluster(RawResourceType.Ore, new Vector3(26f, 0f, -12f)),
            Cluster(RawResourceType.Crystal, new Vector3(26f, 0f, 14f)),
        ];
        MatchRunner runner = OrangeBot(TestElevationMaps.TwoLevelMap(clusters: clusters, orangeHq: new Vector3(6f, 0f, -20f)));

        RunUntilPlaced(runner, _munitionsFactory);

        List<BuildingState> nearHq = [.. runner.Match.Buildings.Where(b => b.Side == SideId.Orange && runner.Match.Definitions.GetBuilding(b.Definition).StationGood == null)];
        Assert.True(nearHq.Count >= 4, "Orange built fewer than its three factories beside its HQ.");
        string below = string.Join(", ", nearHq.Where(b => b.Position.Y < MapTerrain.LevelHeight - 0.1f).Select(b => $"{b.Definition} at {b.Position}"));
        Assert.Equal(string.Empty, below);
    }

    [Fact]
    public void WithNoRoomBesideTheNearestDepositTheBotBuildsAtTheNextOne()
    {
        // The nearest Crystal by the walk sits on a level-1 strip 2 m wide reached by its own Ramp:
        // no Station fits on its level. The next Crystal stands in the open, further from Orange.
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 32; z < terrain.CellsZ; z++)
        {
            for (int x = 30; x < 32; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        terrain.AddRamp(new MapRamp(0, 30, 28, 2, 4, RampUphill.PlusZ));
        Vector3 strip = terrain.OnGround(new Vector3(-0.5f, 0f, 4.5f));
        Vector3 open = new(28f, 0f, 16f);
        GeneratedCluster[] clusters =
        [
            Cluster(RawResourceType.Wood, new Vector3(22f, 0f, -16f)),
            Cluster(RawResourceType.Ore, new Vector3(22f, 0f, 4f)),
            Cluster(RawResourceType.Crystal, strip),
            Cluster(RawResourceType.Crystal, open),
        ];
        GeneratedMap map = new(
            new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain,
            terrain.OnGround(new Vector3(-20f, 0f, -20f)), terrain.OnGround(new Vector3(12f, 0f, -6f)), clusters);
        MatchRunner runner = OrangeBot(map);

        BuildingState station = RunUntilPlaced(runner, _crystalStation);

        Assert.True(Horizontal(station.Position, open) < StationRange, $"The Crystal Station at {station.Position} is not by the Crystal in the open.");
        Assert.True(Horizontal(station.Position, strip) > StationRange, $"The Crystal Station at {station.Position} serves the Crystal on the strip.");
    }

    [Theory]
    [Trait("Category", "Soak")]
    [InlineData(101)]
    [InlineData(202)]
    [InlineData(303)]
    public void TheBotGathersBuildsAndDestroysAPassiveHqOnAnElevatedMap(int seed)
    {
        const int maxSeconds = 1500;
        MapSettings mapSettings = TestMapSettings.Standard(MapShape.Square, 112, 112) with
        {
            ElevationLevels = 2,
            ElevationCoverage = 40,
            ObstacleDensity = 15,
            CrystalPrefersHighGround = true,
        };
        GeneratedMap map = MapGenerator.Generate(mapSettings, seed, TestMapRules.Shipped()).Map
            ?? throw new InvalidOperationException($"Seed {seed} made no Map.");
        MatchStartSettings settings = new(MatchFormat.OneVsOne, seed) { Map = map, SidesKnowingEnemyHqs = [SideId.Orange] };
        Match match = new(settings, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
        MatchBot bot = new(SideId.Orange);
        MatchRunner runner = new(match, [bot], record: false);

        bool hadEveryStation = false;
        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            runner.Step();
            hadEveryStation |= Has(match, _woodStation) && Has(match, _oreStation) && Has(match, _crystalStation);
        }

        GoodAmounts goods = match.Goods.Available(SideId.Orange, GoodsContext.SideWide);
        string diagnostics = $"seed {seed}, tick {match.Tick}, Orange W{goods.Wood} O{goods.Ore} C{goods.Crystal} M{goods.Metal} A{goods.Ammo}, "
            + $"stations W{Has(match, _woodStation)} O{Has(match, _oreStation)} C{Has(match, _crystalStation)}, launches {bot.LaunchCount}";
        Assert.True(hadEveryStation, $"The Bot never had a station for every Raw Good: {diagnostics}");
        Assert.True(match.Outcome.IsOver && match.IsDefeated(SideId.Cyan) && !match.IsDefeated(SideId.Orange), $"The Bot didn't destroy the passive HQ: {diagnostics}");
    }

    /// <summary>A 1v1 match on <paramref name="map"/> without Fog of war, with a Bot for Orange only and Goods enough for its whole opening.</summary>
    private static MatchRunner OrangeBot(GeneratedMap map)
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 1) { Map = map, FogOfWar = false };
        Match match = new(settings, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood, 2000);
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ore, 2000);
        return new MatchRunner(match, [new MatchBot(SideId.Orange)]);
    }

    /// <summary>Runs the match until Orange places a <paramref name="building"/>, and returns its site.</summary>
    private static BuildingState RunUntilPlaced(MatchRunner runner, DefinitionId building)
    {
        const int maxSeconds = 60;
        for (int tick = 0; tick < maxSeconds * TickRate.TicksPerSecond; tick++)
        {
            runner.Step();
            if (runner.Match.Buildings.FirstOrDefault(b => b.Side == SideId.Orange && b.Definition == building) is BuildingState placed)
            {
                return placed;
            }
        }

        Assert.Fail($"Orange placed no {building} within {maxSeconds} s.");
        throw new InvalidOperationException();
    }

    private static bool Has(Match match, DefinitionId building) =>
        match.Buildings.Any(b => b.Side == SideId.Orange && b.IsAlive && b.Definition == building);

    private static GeneratedCluster Cluster(RawResourceType good, Vector3 at) => new(good, ClusterRole.Contested, null, [at]);

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
