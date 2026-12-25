using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// A test-only Environment with other Raw resources than the shipped ones, by its record alone: Stone and Ice form
/// Starter Clusters, Sulfur prefers High ground and Spice lies anywhere. Its ground rises two levels at most.
/// </summary>
public sealed class AddedRawResourceTests
{
    private static readonly DefinitionId _stone = new("stone");
    private static readonly DefinitionId _ice = new("ice");
    private static readonly DefinitionId _sulfur = new("sulfur");
    private static readonly DefinitionId _spice = new("spice");
    private static readonly DefinitionId _iceStation = new("ice_station");

    private static readonly EnvironmentRecord _environment = new()
    {
        Id = new DefinitionId("test_world"),
        MaxElevationLevels = 2,
        RawResources =
        [
            new RawResourceRules { Good = _stone, Deposits = new DepositCountRange(3, 4), ClusterRadius = 6f, FormsStarterClusters = true, DefaultClusters = 9 },
            new RawResourceRules { Good = _sulfur, Deposits = new DepositCountRange(1, 1), ClusterRadius = 3.8f, PrefersHighGround = true, DefaultClusters = 4 },
            new RawResourceRules { Good = _ice, Deposits = new DepositCountRange(2, 2), ClusterRadius = 5f, FormsStarterClusters = true, DefaultClusters = 7 },
            new RawResourceRules { Good = _spice, Deposits = new DepositCountRange(2, 3), ClusterRadius = 5f, DefaultClusters = 3 },
        ],
    };

    private static readonly MapGenerationRules _rules = _environment.ApplyTo(TestMapRules.Shipped());

    private static readonly MapSettings _settings = TestMapSettings.Standard(MapShape.Square, 112, 112) with
    {
        StarterClustersPerSide = 1,
        Clusters =
        [
            new ClusterCount(_stone, 8),
            new ClusterCount(_sulfur, 4),
            new ClusterCount(_ice, 6),
            new ClusterCount(_spice, 3),
        ],
    };

    [Fact]
    public void AMapHoldsTheClustersOfTheListedRawResources()
    {
        GeneratedMap map = Generate(_settings);

        Assert.Equal(
            [(_ice, 6), (_spice, 3), (_stone, 8), (_sulfur, 4)],
            map.Clusters.GroupBy(cluster => cluster.Good).Select(group => (group.Key, group.Count())).OrderBy(entry => entry.Key.Value));
        Assert.All(map.Clusters.Where(cluster => cluster.Good == _stone), cluster => Assert.InRange(cluster.Deposits.Count, 1, 4));
        Assert.All(map.Clusters.Where(cluster => cluster.Good == _sulfur), cluster => Assert.Single(cluster.Deposits));
    }

    [Fact]
    public void EachSideIsGuaranteedStarterClustersOfOnlyTheRawResourcesThatFormThem()
    {
        GeneratedMap map = Generate(_settings);

        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            Assert.Equal(
                [_ice, _stone],
                map.Clusters.Where(c => c.Role == ClusterRole.Starter && c.Side == side).Select(c => c.Good).OrderBy(good => good.Value));
        }
    }

    [Fact]
    public void TheMapIsFairInEveryListedRawResource()
    {
        foreach (int seed in new[] { 1, 2, 3, 4 })
        {
            GeneratedMap map = Generate(_settings, seed);
            Assert.True(map.Fairness!.Passed);

            float[] cyan = NearestByGround(map, map.PlayerHq);
            float[] orange = NearestByGround(map, map.OrangeHq);
            for (int i = 0; i < cyan.Length; i++)
            {
                // The field reaches cell centres, up to a metre or so off the Worker's own approach.
                Assert.InRange(MathF.Abs(cyan[i] - orange[i]), 0f, _rules.NearestGoodTolerance + 1.5f);
            }
        }
    }

    [Fact]
    public void AMapUnfairInOneListedRawResourceFailsTheChecks()
    {
        MapDraft draft = new(_settings, _rules, MapTerrain.CreateFlat(112, 112));
        draft.SetHqs(draft.Terrain.Index(20, 56), draft.Terrain.Index(92, 56));
        draft.AddCluster(new GeneratedCluster(_spice, ClusterRole.Contested, null, [new Vector3(-20f, 0f, 0f)]));

        FairnessReport report = MapFairness.Evaluate(draft);

        Assert.False(report.Passed);
        Assert.Equal(new RawResourceFailure(RawResourceFailureKind.UnfairDistance, _spice), report.Failure.RawResource);
    }

    [Fact]
    public void OnlyTheRawResourceThatPrefersHighGroundGoesThereFirst()
    {
        MapSettings raised = _settings with { ElevationLevels = 1, ElevationCoverage = 45, PreferHighGround = true };
        int onHighGround = 0;
        int sulfur = 0;
        int spiceBelow = 0;
        foreach (int seed in new[] { 1, 2, 3 })
        {
            GeneratedMap map = Generate(raised, seed);
            foreach (GeneratedCluster cluster in map.Clusters)
            {
                bool high = cluster.Deposits[0].Y > 0.5f;
                sulfur += cluster.Good == _sulfur ? 1 : 0;
                onHighGround += cluster.Good == _sulfur && high ? 1 : 0;
                spiceBelow += cluster.Good == _spice && !high ? 1 : 0;
            }
        }

        Assert.Equal(12, sulfur);
        Assert.Equal(sulfur, onHighGround);
        Assert.True(spiceBelow > 0);
    }

    [Fact]
    public void ClustersOfAGoodThatIsNoRawResourceAreRefused()
    {
        MapGenerationResult result = MapGenerator.Generate(_settings.WithClusters(ShippedGoods.Metal, 2), 1, _rules);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.AttemptsUsed);
        Assert.Contains("metal", result.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public void MapSettingsMadeForAnotherEnvironmentAreFittedToThisOne()
    {
        MapSettings forest = TestMapSettings.Standard(MapShape.Square, 128, 128).WithClusters(_ice, 5) with { ElevationLevels = 3, ElevationCoverage = 30 };

        MapSettings fitted = _environment.Fit(forest);

        // Its own Goods in its own order: the count already chosen where there is one, or else its default.
        Assert.Equal([new ClusterCount(_stone, 9), new ClusterCount(_sulfur, 4), new ClusterCount(_ice, 5), new ClusterCount(_spice, 3)], fitted.Clusters);
        Assert.Equal(forest with { Clusters = fitted.Clusters, ElevationLevels = 2 }, fitted);
        Assert.Equal(fitted, _environment.Fit(fitted));
    }

    /// <summary>The counts of a Map preset are meant for the usual few kinds of Cluster; those chosen in such a mode stay.</summary>
    [Fact]
    public void AModeWithRawResourcesOfItsOwnBringsItsOwnClusterCounts()
    {
        DefinitionId colony = new("test_colony");
        RawResourceRules stone = _environment.RawResources[0];
        EnvironmentRecord world = _environment with
        {
            RawResources = [stone],
            Modes = [new EnvironmentModeRecord { Mode = colony, RawResources = [stone with { DefaultClusters = 6 }, _environment.RawResources[2]] }],
        };
        MapSettings usual = TestMapSettings.Default with { Clusters = [new ClusterCount(_stone, 12)] };

        MapSettings fitted = world.Fit(usual, colony);
        MapSettings chosen = fitted.WithClusters(_stone, 8);

        Assert.Equal([new ClusterCount(_stone, 6), new ClusterCount(_ice, 7)], fitted.Clusters);
        Assert.Equal(chosen, world.Fit(chosen, colony));
        Assert.Equal([new ClusterCount(_stone, 12)], world.Fit(usual, TestMatches.ShortCombat.Id).Clusters);
    }

    [Fact]
    public void GroundHigherThanTheEnvironmentAllowsIsRefused()
    {
        MapGenerationResult result = MapGenerator.Generate(_settings with { ElevationLevels = 3, ElevationCoverage = 30 }, 1, _rules);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.AttemptsUsed);
        Assert.Contains("between Flat and 2", result.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailureAboutARawResourceNamesItAndWhatItNeeds()
    {
        MapGenerationResult result = MapGenerator.Generate(_settings.WithClusters(_stone, 1), 1, _rules);

        Assert.False(result.Succeeded);
        Assert.Equal(
            new RawResourceFailure(RawResourceFailureKind.TooFewClusters, _stone, _settings.StarterClustersPerSide * 2, _settings.StarterClustersPerSide),
            result.RawResourceFailure);
    }

    [Fact]
    public void AWorkerGathersAndDeliversOneOfThem()
    {
        (Match match, EntityId worker) = MatchWithAnIceWorker();

        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[_ice] == 10, 40f));

        Assert.Equal(_ice, match.GetUnit(worker).Gathering!.CargoType);
        Assert.Contains(match.Deposits, deposit => deposit.Good == _ice && deposit.RemainingYield <= deposit.MaxYield - 10);
    }

    [Fact]
    public void ACarriedLoadAndItsDepositSurviveAKeyframeAndTheWire()
    {
        (Match match, EntityId worker) = MatchWithAnIceWorker();
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering!.CargoAmount > 0, 30f));

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match restored = CreateMatch();
        restored.RestoreKeyframe(keyframe);
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
        Assert.Equal(_ice, restored.GetUnit(worker).Gathering!.CargoType);

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, view);
        using PacketReader reader = new(writer.ToArray());
        MatchView received = MatchViewCodec.Read(reader);
        Assert.Equal(_ice, received.Units.Single(unit => unit.Id == worker).Detail!.Cargo);
        Assert.Equal(view.Deposits, received.Deposits);
    }

    private static (Match Match, EntityId Worker) MatchWithAnIceWorker()
    {
        Match match = CreateMatch();
        Vector3 hq = match.Buildings.First(building => building.Side == SideId.Cyan).Position;
        DepositState nearest = match.Deposits.Where(deposit => deposit.Good == _ice).MinBy(deposit => Vector3.Distance(deposit.Position, hq))!;
        BuildPlacement spot = SpotBeside(match, nearest.Position);
        EntityId station = match.AddBuilding(SideId.Cyan, _iceStation, spot);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, hq + new Vector3(0f, 0f, 4f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        return (match, worker);
    }

    private static BuildPlacement SpotBeside(Match match, Vector3 deposit)
    {
        for (int step = 0; step < 64; step++)
        {
            Vector3 at = deposit + new Vector3(MathF.Cos(step) * 5f, 0f, MathF.Sin(step) * 5f);
            PlacementCheck check = match.CheckPlacement(SideId.Cyan, _iceStation, at);
            if (check.IsValid)
            {
                return check.Placement;
            }
        }

        throw new InvalidOperationException("No room for a Station.");
    }

    private static Match CreateMatch()
    {
        MatchDefinitions shipped = TestMatches.Definitions();
        MatchDefinitions definitions = new(
            shipped.Rules,
            shipped.BotTuning,
            [
                .. shipped.Goods,
                .. new[] { _stone, _ice, _sulfur, _spice }.Select(good => new GoodRecord { Id = good, DepositYield = 80 }),
            ],
            [.. shipped.Units.Select(unit => unit.Gathering is { } gathering ? unit with { Gathering = gathering with { Goods = [_ice] } } : unit)],
            [.. shipped.Buildings, shipped.GetBuilding(TestMatches.Station) with { Id = _iceStation, StationGood = _ice }],
            shipped.Recipes,
            [shipped.Factions[0] with { Buildings = [.. shipped.Factions[0].Buildings, _iceStation] }],
            shipped.Modes,
            [.. shipped.Environments, _environment]);
        GeneratedMap map = Generate(_settings);
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, map.Seed) { Environment = _environment.Id, Map = map, FogOfWar = false }, definitions, new DotRecastPathfinder(map.Terrain));
    }

    private static GeneratedMap Generate(MapSettings settings, int seed = 4242)
    {
        MapGenerationResult result = MapGenerator.Generate(settings, seed, _rules);
        Assert.True(result.Succeeded, result.FailureReason);
        return result.Map!;
    }

    /// <summary>The ground distance from <paramref name="hq"/> to its nearest Deposit of each Raw resource, in the order of the rules.</summary>
    private static float[] NearestByGround(GeneratedMap map, Vector3 hq)
    {
        MapTerrain terrain = map.Terrain;
        Assert.True(terrain.TryWorldToCell(hq, out int x, out int z));
        var field = GroundDistanceField.From(terrain, terrain.Index(x, z));
        return [.. _rules.RawResources.Select(resource => map.Clusters
            .Where(cluster => cluster.Good == resource.Good)
            .SelectMany(cluster => cluster.Deposits)
            .Min(deposit => terrain.TryWorldToCell(deposit, out int dx, out int dz) ? field.MetersAt(terrain.Index(dx, dz)) : float.PositiveInfinity))];
    }
}
