using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Match;
using NexusClash.Systems.Bot;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using static NexusClash.Tests.Systems.Bot.BotTestHarness;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// On generated Maps with High ground, Cliffs and Ramps, the Bot picks Clusters and building
/// sites by the ground path its Workers walk, not by the straight line: it gathers all three Raw
/// Goods, builds its economy and wins against a passive Player.
/// </summary>
[TestSuite]
public sealed class BotOnElevatedMapTests
{
    // On ElevationTestMaps.TwoLevelMap the high half (x > 0) has one Ramp, at z = -2 to 3.

    [TestCase]
    [RequireGodotRuntime]
    public async Task TheNearestDepositIsTheShortestWalkNotTheShortestLine()
    {
        // Orange stands high at (20, -20). Below the Cliff, Wood at (-4, -20) is 24 m away in a
        // straight line but a ~45 m walk round by the Ramp; up on its own level, Wood at (20, 12)
        // is 32 m away either way.
        GeneratedCluster[] clusters =
        {
            Wood(new Vector3(-4f, 0f, -20f)),
            Wood(new Vector3(20f, 0f, 12f))
        };
        await WithArena(ElevationTestMaps.TwoLevelMap(withRamp: true, clusters: clusters), match =>
        {
            Deposit? nearest = BotQueries.FindNearestAvailableDeposit(match, match.GetSide(SideId.Orange), RawResourceType.Wood);

            AssertThat(nearest).IsNotNull();
            AssertThat(nearest!.GlobalPosition.X).IsEqualApprox(20f, 0.5f);
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task BuildingsNearTheHqSkipGroundBelowTheCliffThatIsALongWalkAway()
    {
        // Orange stands high at (6, -20), 6 m from the Cliff edge; the low ground just past it is
        // close as the crow flies but a long walk round by the Ramp.
        await WithArena(ElevationTestMaps.TwoLevelMap(withRamp: true, orangeHq: new Vector3(6f, 0f, -20f)), match =>
        {
            SideState orange = match.GetSide(SideId.Orange);
            match.AddGoods(orange.Side, GoodType.Wood, 2000);
            match.AddGoods(orange.Side, GoodType.Ore, 2000);
            BotPlacementPlanner planner = new();
            for (int i = 0; i < 6; i++)
            {
                planner.TryPlaceNearHq(SideId.Orange, match, orange, BuildingType.Turret, match.OrangeHq);
            }

            List<string> low = new();
            foreach (Building building in orange.Buildings)
            {
                if (building.Type == BuildingType.Turret && building.GlobalPosition.Y < MapTerrain.LevelHeight - 0.1f)
                {
                    low.Add(building.GlobalPosition.ToString());
                }
            }

            AssertThat(BotTestHarness.CountBuildings(orange, BuildingType.Turret)).IsGreater(0);
            AssertThat(string.Join(", ", low)).IsEqual(string.Empty);
        });
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WithNoRoomBesideTheNearestDepositTheBotBuildsAtTheNextOne()
    {
        // The nearest Crystal sits on a level-1 strip 3 m wide, reached by its own Ramp: no Station
        // fits on its level. The next Crystal stands in the open, a little further from Orange and
        // in sight of the Worker WithArena posts at (20, 10).
        var terrain = MapTerrain.CreateFlat(64, 64);
        for (int z = 32; z < terrain.CellsZ; z++)
        {
            for (int x = 30; x < 33; x++)
            {
                terrain.SetLevel(terrain.Index(x, z), 1);
            }
        }

        terrain.AddRamp(new MapRamp(0, 30, 28, 3, 4, RampUphill.PlusZ));
        Vector3 strip = terrain.OnGround(new Vector3(-0.5f, 0f, 4.5f).ToNumerics()).ToGodot();
        Vector3 open = new(28f, 0f, 16f);
        GeneratedCluster[] clusters =
        {
            new(RawResourceType.Crystal, ClusterRole.Contested, null, new[] { strip.ToNumerics() }),
            new(RawResourceType.Crystal, ClusterRole.Contested, null, new[] { open.ToNumerics() })
        };
        GeneratedMap map = new(
            new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain,
            new Vector3(-20f, 0f, -20f).ToNumerics(), new Vector3(12f, 0f, -6f).ToNumerics(), clusters);

        await WithArena(map, match =>
        {
            SideState orange = match.GetSide(SideId.Orange);
            match.AddGoods(orange.Side, GoodType.Wood, 2000);
            match.AddGoods(orange.Side, GoodType.Ore, 2000);
            Deposit? nearest = BotQueries.FindNearestAvailableDeposit(match, orange, RawResourceType.Crystal);
            AssertThat(nearest!.GlobalPosition.X).IsEqualApprox(strip.X, 0.5f);

            bool placed = new BotPlacementPlanner().TryPlaceResourceStation(
                SideId.Orange, match, orange, BuildingType.CrystalStation, RawResourceType.Crystal);

            AssertThat(placed).IsTrue();
            AssertThat(match.CountDepositsInRange(StationOf(orange).GlobalPosition, RawResourceType.Crystal, match.Config!.ResourceStationDepositRange)).IsGreater(0);
            AssertThat(StationOf(orange).GlobalPosition.DistanceTo(open)).IsLess(match.Config!.ResourceStationDepositRange);
        });
    }

    private static Building StationOf(SideState side)
    {
        foreach (Building building in side.Buildings)
        {
            if (building.Type == BuildingType.CrystalStation)
            {
                return building;
            }
        }

        throw new System.InvalidOperationException("No Crystal Station.");
    }

    private static GeneratedCluster Wood(Vector3 at) => new(RawResourceType.Wood, ClusterRole.Contested, null, new[] { at.ToNumerics() });

    private static async Task WithArena(GeneratedMap map, System.Action<MatchController> check)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_Elevated_Authored" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault(), map);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            arena.BotController.SetProcess(false);
            // Give Orange sight of both levels around it, as its Workers would.
            IReadOnlyList<Robot> robots = match.GetRobots(SideId.Orange);
            Vector3[] posts = { new(-4f, 0f, -14f), new(-4f, 0f, -24f), new(4f, MapTerrain.LevelHeight, -12f), new(20f, MapTerrain.LevelHeight, 10f) };
            for (int i = 0; i < robots.Count && i < posts.Length; i++)
            {
                robots[i].GlobalPosition = posts[i];
            }

            match.FogOfWar!.RefreshVisibility();
            match.FogOfWar.ToggleFullMapReveal();
            check(match);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase(101)]
    [TestCase(202)]
    [TestCase(303)]
    [RequireGodotRuntime]
    public async Task TheBotGathersBuildsAndDestroysAPassiveHqOnAnElevatedMap(int seed)
    {
        var config = MatchConfig.LoadDefault();
        config.MapSettings = TestMapSettings.Standard(MapShape.Square, 112, 112) with
        {
            ElevationLevels = 2,
            ElevationCoverage = 40,
            ObstacleDensity = 15,
            CrystalPrefersHighGround = true
        };
        config.MapSeed = seed;
        GeneratedMap map = ArenaBuilder.GenerateMap(config);

        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_Elevated" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
        try
        {
            MatchController match = arena.MatchController;
            BotController bot = arena.BotController;
            match.InitializeMatch();
            bot.SetProcess(false);

            const float dt = 0.25f;
            float elapsed = 0f;
            bool hadEveryStation = false;
            SideState orange = match.GetSide(SideId.Orange);
            while (elapsed < MaxMatchSeconds && !match.HasMatchEnded)
            {
                StepSimulation(match, bot, null, dt);
                elapsed += dt;
                hadEveryStation |= CountBuildings(orange, BuildingType.WoodStation) > 0
                    && CountBuildings(orange, BuildingType.OreStation) > 0
                    && CountBuildings(orange, BuildingType.CrystalStation) > 0;
            }

            string diagnostics = $"seed {seed}, {elapsed:0} s, Orange stockpile W{match.GoodsOf(orange.Side).Wood} O{match.GoodsOf(orange.Side).Ore} C{match.GoodsOf(orange.Side).Crystal} "
                + $"M{match.GoodsOf(orange.Side).Metal} A{match.GoodsOf(orange.Side).Ammo}, stations W{CountBuildings(orange, BuildingType.WoodStation)} "
                + $"O{CountBuildings(orange, BuildingType.OreStation)} C{CountBuildings(orange, BuildingType.CrystalStation)}, launches {bot.LaunchCount}";
            AssertThat(hadEveryStation).OverrideFailureMessage($"The Bot never had a station for every Raw Good: {diagnostics}").IsTrue();
            AssertThat(match.Result).OverrideFailureMessage($"The Bot didn't destroy the passive HQ: {diagnostics}").IsEqual(MatchResult.Defeat);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    private const float MaxMatchSeconds = 1500f;
}
