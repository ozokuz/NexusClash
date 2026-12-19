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
using NexusClash.Simulation.Bot;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using static NexusClash.Tests.Systems.Bot.BotTestHarness;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// On generated Maps with High ground, Cliffs and Ramps the Bot gathers all three Raw Goods,
/// builds its economy and wins against a passive Player.
/// </summary>
[TestSuite]
public sealed class BotOnElevatedMapTests
{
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
            match.InitializeMatch();
            MatchBot bot = match.BotFor(SideId.Orange)!;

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
