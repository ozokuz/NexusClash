using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Systems.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.FogOfWar;

/// <summary>
/// Two-level High-ground Sight rules (#107): Robots and buildings cannot see across a Cliff onto a
/// higher Elevation level, High ground sees down normally, Ramps are not Cliffs, and Minimap
/// honours FogOfWar and entity visibility.
/// </summary>
[TestSuite]
public sealed class HighGroundSightTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task LowGroundUnitsAndBuildingsCannotSeeAcrossCliffUntilReachingSameLevel()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HighGroundSightScene" });
        Node3D root = new() { Name = "HighGroundSightRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();
            AssertThat(config.UphillMissChance).IsGreater(0f);
            AssertThat(config.UphillMissChance).IsLess(1f);
            AssertThat(config.HighGroundRevealSeconds).IsEqualApprox(2f, 0.01f);

            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;
            Control minimapPanel = GD.Load<PackedScene>("res://Game/Ui/Hud/Minimap/minimap.tscn").Instantiate<Control>();
            root.AddChild(minimapPanel);
            MinimapView minimap = minimapPanel.GetNode<MinimapView>("Content/Markers");

            // Low-ground Player Robot and Building face an Orange Robot and Building across the Cliff (8 m apart, well within 10-12 m sight).
            Vector3 lowRobotPos = map.Terrain.OnGround(new Vector3(-4f, 0f, -10f).ToNumerics()).ToGodot();
            Vector3 highEnemyPos = map.Terrain.OnGround(new Vector3(4f, 0f, -10f).ToNumerics()).ToGodot();
            Vector3 lowBuildingPos = map.Terrain.OnGround(new Vector3(-4f, 0f, 12f).ToNumerics()).ToGodot();
            Vector3 highBuildingPos = map.Terrain.OnGround(new Vector3(4f, 0f, 12f).ToNumerics()).ToGodot();

            Robot lowPlayer = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, lowRobotPos);
            Robot highOrange = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, highEnemyPos);
            Building lowPlayerTurret = ArenaBuilder.CreateBuildingNode("LowPlayerTurret", lowBuildingPos, SideId.Cyan, BuildingType.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(lowPlayerTurret);
            Building highOrangeTurret = ArenaBuilder.CreateBuildingNode("HighOrangeTurret", highBuildingPos, SideId.Orange, BuildingType.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(highOrangeTurret);

            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            // Low-ground Robot and Building cannot see across the Cliff onto High ground.
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highOrange)).IsFalse();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highOrangeTurret)).IsFalse();
            AssertThat(fog.IsPositionVisibleTo(SideId.Cyan, highEnemyPos)).IsFalse();
            AssertThat(fog.GetPlayerVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(highOrange.IsVisibleToPlayer).IsFalse();
            AssertThat(highOrangeTurret.IsVisibleToPlayer).IsFalse();
            AssertThat(minimap.GetTerrainVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(minimap.IsEntityVisibleOnMinimap(highOrange)).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highOrangeTurret)).IsFalse();

            // High ground sees down normally (both Robot and Building).
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, lowPlayer)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, lowPlayerTurret)).IsTrue();
            AssertThat(fog.IsPositionVisibleTo(SideId.Orange, lowRobotPos)).IsTrue();

            // Looking straight up the Ramp (not across a Cliff) is not blocked.
            MapRamp ramp = map.Terrain.Ramps[0];
            Vector3 rampBottom = ramp.BottomLanding(map.Terrain).ToGodot();
            Vector3 rampTop = ramp.TopLanding(map.Terrain).ToGodot();
            Robot rampScout = match.SpawnRobot(SideId.Cyan, RobotType.Worker, rampBottom);
            Robot rampTopEnemy = match.SpawnRobot(SideId.Orange, RobotType.Worker, rampTop);
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, rampTopEnemy)).IsTrue();
            MatchStaging.PlaceRobot(rampScout, map.Terrain.OnGround(new Vector3(-20f, 0f, -20f).ToNumerics()).ToGodot());
            MatchStaging.PlaceRobot(rampTopEnemy, map.Terrain.OnGround(new Vector3(20f, 0f, -20f).ToNumerics()).ToGodot());

            // Friendly unit reaches the high level -> plateau and enemy become visible in world and on Minimap.
            MatchStaging.PlaceRobot(lowPlayer, map.Terrain.OnGround(new Vector3(2f, 0f, -10f).ToNumerics()).ToGodot());
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highOrange)).IsTrue();
            AssertThat(fog.GetPlayerVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Visible);
            AssertThat(highOrange.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.GetTerrainVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Visible);
            AssertThat(minimap.IsEntityVisibleOnMinimap(highOrange)).IsTrue();
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task OnlyHigherTargetsAreHiddenAcrossACliff()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RidgeSightScene" });
        Node3D root = new() { Name = "RidgeSightRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.RidgeMap();
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault(), map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            FogOfWarSystem fog = match.FogOfWar!;

            // A low Robot looks over the ridge: low ground beyond it is in sight, the ridge's two levels are not.
            Robot lowWatcher = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-5f, 0f, 0f).ToNumerics()).ToGodot());
            Robot lowBeyond = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(5f, 0f, 0f).ToNumerics()).ToGodot());
            Robot onLevelOne = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(-1f, 0f, 3f).ToNumerics()).ToGodot());
            Robot onLevelTwo = match.SpawnRobot(SideId.Orange, RobotType.Worker, map.Terrain.OnGround(new Vector3(1f, 0f, -3f).ToNumerics()).ToGodot());

            // A Robot on level 1 sees down past the higher level 2 but not onto it.
            Robot midWatcher = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-1.5f, 0f, 20f).ToNumerics()).ToGodot());
            Robot lowPastTop = match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(6f, 0f, 20f).ToNumerics()).ToGodot());
            Robot onTop = match.SpawnRobot(SideId.Cyan, RobotType.Worker, map.Terrain.OnGround(new Vector3(1f, 0f, 24f).ToNumerics()).ToGodot());
            fog.RefreshVisibility();

            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, lowBeyond)).IsTrue();
            AssertThat(fog.IsPositionVisibleTo(SideId.Cyan, map.Terrain.OnGround(new Vector3(5f, 0f, 0f).ToNumerics()).ToGodot())).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, onLevelOne)).IsFalse();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, onLevelTwo)).IsFalse();
            AssertThat(fog.IsPositionVisibleTo(SideId.Cyan, map.Terrain.OnGround(new Vector3(1f, 0f, -3f).ToNumerics()).ToGodot())).IsFalse();

            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, lowPastTop)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, onTop)).IsFalse();
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task HighGroundFireRevealsRobotAndBuildingToTargetSideUntilTimerExpires()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HighGroundRevealScene" });
        Node3D root = new() { Name = "HighGroundRevealRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();
            config.HighGroundRevealSeconds = 2f;

            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config, map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;
            Control minimapPanel = GD.Load<PackedScene>("res://Game/Ui/Hud/Minimap/minimap.tscn").Instantiate<Control>();
            root.AddChild(minimapPanel);
            MinimapView minimap = minimapPanel.GetNode<MinimapView>("Content/Markers");

            // Give Orange Ammo so the Turret can fire.
            match.AddGoods(SideId.Orange, GoodType.Ammo, 10);

            // Pair 1: Orange Combat robot on High ground vs Player Combat robot on low ground.
            Vector3 lowTarget1Pos = map.Terrain.OnGround(new Vector3(-3f, 0f, -10f).ToNumerics()).ToGodot();
            Vector3 highShooter1Pos = map.Terrain.OnGround(new Vector3(3f, 0f, -10f).ToNumerics()).ToGodot();
            Robot lowTarget1 = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, lowTarget1Pos);
            Robot highShooter1 = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, highShooter1Pos);
            MatchStaging.SetAmmo(highShooter1, 10);

            // Pair 2: Orange Turret on High ground vs Player Worker on low ground.
            Vector3 lowTarget2Pos = map.Terrain.OnGround(new Vector3(-3f, 0f, 12f).ToNumerics()).ToGodot();
            Vector3 highTurretPos = map.Terrain.OnGround(new Vector3(3f, 0f, 12f).ToNumerics()).ToGodot();
            Robot lowTarget2 = match.SpawnRobot(SideId.Cyan, RobotType.Worker, lowTarget2Pos);
            Building highTurret = ArenaBuilder.CreateBuildingNode("HighOrangeTurret", highTurretPos, SideId.Orange, BuildingType.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(highTurret);

            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            // Initially hidden across the Cliff.
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highShooter1)).IsFalse();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highTurret)).IsFalse();
            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, highShooter1)).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highShooter1)).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highTurret)).IsFalse();

            // High-ground Combat robot and Turret fire down at low targets.
            RobotCommandService.IssueAttackOrder(highShooter1, lowTarget1, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            TestTicks.RunSeconds(match, 0.05f);
            TestTicks.RunSeconds(match, 0.05f);
            minimap.RefreshNow(match);

            // Both high-ground shooters are now revealed to Player (world, targeting, and Minimap).
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highShooter1)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highTurret)).IsTrue();
            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, highShooter1)).IsTrue();
            AssertThat(highShooter1.IsVisibleToPlayer).IsTrue();
            AssertThat(highTurret.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highShooter1)).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highTurret)).IsTrue();

            // With their targets gone they stop firing, or each shot would reveal them again.
            MatchStaging.Destroy(lowTarget1);
            MatchStaging.Destroy(lowTarget2);

            // Still revealed halfway through the tuned duration.
            TestTicks.RunSeconds(match, 1.0f);
            minimap.RefreshNow(match);
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highShooter1)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highTurret)).IsTrue();

            // Reveal ends after the tuned duration elapses.
            TestTicks.RunSeconds(match, 1.1f);
            minimap.RefreshNow(match);
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highShooter1)).IsFalse();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, highTurret)).IsFalse();
            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, highShooter1)).IsFalse();
            AssertThat(highShooter1.IsVisibleToPlayer).IsFalse();
            AssertThat(highTurret.IsVisibleToPlayer).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highShooter1)).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(highTurret)).IsFalse();

            // Side-specific check: Player firing down from High ground reveals to Orange only.
            Vector3 playerHighPos = map.Terrain.OnGround(new Vector3(3f, 0f, 26f).ToNumerics()).ToGodot();
            Vector3 orangeLowPos = map.Terrain.OnGround(new Vector3(-3f, 0f, 26f).ToNumerics()).ToGodot();
            Robot playerHigh = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, playerHighPos);
            MatchStaging.SetAmmo(playerHigh, 10);
            Robot orangeLow = match.SpawnRobot(SideId.Orange, RobotType.Worker, orangeLowPos);
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, playerHigh)).IsFalse();

            RobotCommandService.IssueAttackOrder(playerHigh, orangeLow, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            TestTicks.RunSeconds(match, 0.05f);
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, playerHigh)).IsTrue();

            // With its target gone it stops firing, or each shot would reveal it again.
            MatchStaging.Destroy(orangeLow);
            TestTicks.RunSeconds(match, 2.1f);
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, playerHigh)).IsFalse();
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }
}
