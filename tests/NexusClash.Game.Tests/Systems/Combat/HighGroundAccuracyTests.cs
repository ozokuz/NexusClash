using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Combat;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// Two-level High-ground Accuracy rules (#107): shots fired up a Cliff miss with the tuned chance,
/// spawn visible miss feedback, deal no damage and spend no extra Ammo beyond the shot itself;
/// shots on level ground, downhill, or straight up a Ramp always hit.
/// </summary>
[TestSuite]
public sealed class HighGroundAccuracyTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task UphillCliffShotsMatchTunedHitRateAndUseNormalAmmoWithMissFeedback()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HighGroundAccuracyScene" });
        Node3D root = new() { Name = "HighGroundAccuracyRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();
            config.UphillMissChance = 0.35f;
            config.CombatRobotDamage = 1;
            config.TurretDamage = 1;
            config.CombatRobotShotInterval = 0.05f;
            config.TurretShotInterval = 0.05f;

            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            // Spotter on High ground keeps the plateau target visible across all shots.
            match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(8f, 0f, -10f).ToNumerics()).ToGodot());

            // Combat robot shooting up a Cliff (level 0 -> level 1).
            Robot lowShooter = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-3f, 0f, -10f).ToNumerics()).ToGodot());
            lowShooter.Combat!.SetAmmoForTesting(2);
            Robot highTarget = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(3f, 0f, -10f).ToNumerics()).ToGodot());
            match.FogOfWar!.RefreshVisibility();

            AssertThat(lowShooter.Combat.TryIssueAttackOrder(highTarget, out _, match)).IsTrue();

            CombatTracer.ResetDiagnosticsForTesting();
            const int robotShots = 400;
            int robotHits = 0;
            int totalAmmoSpent = 0;
            for (int i = 0; i < robotShots; i++)
            {
                lowShooter.Combat.SetAmmoForTesting(2);
                highTarget.Heal(highTarget.MaxHp);
                int hpBefore = highTarget.CurrentHp;
                int ammoBefore = lowShooter.Combat.CurrentAmmo;

                lowShooter.Combat.TickCombat(0.1f, match);

                int ammoSpent = ammoBefore - lowShooter.Combat.CurrentAmmo;
                AssertThat(ammoSpent).IsEqual(1);
                totalAmmoSpent += ammoSpent;

                if (highTarget.CurrentHp < hpBefore)
                {
                    robotHits++;
                }
            }

            int robotMisses = robotShots - robotHits;
            float robotHitRate = robotHits / (float)robotShots;
            AssertThat(totalAmmoSpent).IsEqual(robotShots);
            AssertThat(robotHitRate).IsGreater(0.55f);
            AssertThat(robotHitRate).IsLess(0.75f);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(robotShots);
            AssertThat(CombatTracer.MissedSpawnedCount).IsEqual(robotMisses);
            AssertThat(robotMisses).IsGreater(0);

            // Turret shooting up a Cliff (level 0 -> level 1) also respects UphillMissChance and 1 Ammo/shot.
            match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(8f, 0f, 12f).ToNumerics()).ToGodot());
            Building lowTurret = ArenaBuilder.CreateBuildingNode("LowTurret", map.Terrain.OnGround(new Vector3(-3f, 0f, 12f).ToNumerics()).ToGodot(), SideId.Cyan, BuildingType.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(lowTurret);
            Robot highTurretTarget = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(3f, 0f, 12f).ToNumerics()).ToGodot());
            match.FogOfWar.RefreshVisibility();

            const int turretShots = 200;
            match.GetStockpile(SideId.Cyan).Add(GoodType.Ammo, turretShots);
            int stockpileBefore = match.GetStockpile(SideId.Cyan).Ammo;
            CombatTracer.ResetDiagnosticsForTesting();
            int turretHits = 0;
            for (int i = 0; i < turretShots; i++)
            {
                highTurretTarget.Heal(highTurretTarget.MaxHp);
                int hpBefore = highTurretTarget.CurrentHp;
                lowTurret.Turret!.TickTurret(0.1f, match);
                if (highTurretTarget.CurrentHp < hpBefore)
                {
                    turretHits++;
                }
            }

            int turretMisses = turretShots - turretHits;
            float turretHitRate = turretHits / (float)turretShots;
            AssertThat(stockpileBefore - match.GetStockpile(SideId.Cyan).Ammo).IsEqual(turretShots);
            AssertThat(turretHitRate).IsGreater(0.50f);
            AssertThat(turretHitRate).IsLess(0.80f);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(turretShots);
            AssertThat(CombatTracer.MissedSpawnedCount).IsEqual(turretMisses);
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task LevelDownhillAndUpRampShotsAlwaysHitEvenAtFullMissChance()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AlwaysHitScene" });
        Node3D root = new() { Name = "AlwaysHitRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();
            config.UphillMissChance = 1f;
            config.CombatRobotDamage = 1;
            config.CombatRobotShotInterval = 0.05f;

            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            const int shotsPerCase = 20;

            // 1. Level ground (level 0 -> level 0).
            Robot levelShooter = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-12f, 0f, -10f).ToNumerics()).ToGodot());
            Robot levelTarget = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(-8f, 0f, -10f).ToNumerics()).ToGodot());
            match.FogOfWar!.RefreshVisibility();
            AssertAllShotsHit(match, levelShooter, levelTarget, shotsPerCase);

            // 2. Downhill across Cliff (level 1 -> level 0).
            Robot highShooter = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(3f, 0f, 14f).ToNumerics()).ToGodot());
            Robot lowTarget = match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(-3f, 0f, 14f).ToNumerics()).ToGodot());
            match.FogOfWar.RefreshVisibility();
            AssertAllShotsHit(match, highShooter, lowTarget, shotsPerCase);

            // 3. Straight up the Ramp (not across a Cliff).
            MapRamp ramp = map.Terrain.Ramps[0];
            Robot rampShooter = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, ramp.BottomLanding(map.Terrain).ToGodot());
            Robot rampTarget = match.SpawnRobot(SideId.Orange, RobotType.Worker, ramp.TopLanding(map.Terrain).ToGodot());
            match.FogOfWar.RefreshVisibility();
            AssertAllShotsHit(match, rampShooter, rampTarget, shotsPerCase);
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task UphillHitsAndMissesRepeatExactlyOnTheSameMapSeed()
    {
        string first = await RecordUphillHitsAsync(mapSeed: 4242);
        string second = await RecordUphillHitsAsync(mapSeed: 4242);

        AssertThat(first).Contains("x");
        AssertThat(first).Contains("o");
        AssertThat(second).IsEqual(first);
    }

    /// <summary>A fresh match shooting up a Cliff 60 times: "o" for each hit, "x" for each miss.</summary>
    private static async Task<string> RecordUphillHitsAsync(int mapSeed)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "UphillSeedScene" });
        Node3D root = new() { Name = "UphillSeedRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();
            config.MapSeed = mapSeed;
            config.UphillMissChance = 0.5f;
            config.CombatRobotDamage = 1;
            config.CombatRobotShotInterval = 0.05f;

            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();

            match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(8f, 0f, -10f).ToNumerics()).ToGodot());
            Robot shooter = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-3f, 0f, -10f).ToNumerics()).ToGodot());
            Robot target = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(3f, 0f, -10f).ToNumerics()).ToGodot());
            match.FogOfWar!.RefreshVisibility();
            shooter.Combat!.SetAmmoForTesting(2);
            AssertThat(shooter.Combat.TryIssueAttackOrder(target, out _, match)).IsTrue();

            System.Text.StringBuilder pattern = new();
            for (int i = 0; i < 60; i++)
            {
                shooter.Combat.SetAmmoForTesting(2);
                target.Heal(target.MaxHp);
                int hpBefore = target.CurrentHp;
                shooter.Combat.TickCombat(0.1f, match);
                pattern.Append(target.CurrentHp < hpBefore ? 'o' : 'x');
            }

            return pattern.ToString();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
            runner.Scene().QueueFree();
        }
    }

    private static void AssertAllShotsHit(MatchController match, Robot shooter, Robot target, int shots)
    {
        CombatTracer.ResetDiagnosticsForTesting();
        shooter.Combat!.SetAmmoForTesting(2);
        AssertThat(shooter.Combat.TryIssueAttackOrder(target, out _, match)).IsTrue();
        for (int i = 0; i < shots; i++)
        {
            shooter.Combat.SetAmmoForTesting(2);
            target.Heal(target.MaxHp);
            int hpBefore = target.CurrentHp;
            shooter.Combat.TickCombat(0.1f, match);
            AssertThat(target.CurrentHp).IsLess(hpBefore);
        }

        AssertThat(CombatTracer.MissedSpawnedCount).IsEqual(0);
    }
}
