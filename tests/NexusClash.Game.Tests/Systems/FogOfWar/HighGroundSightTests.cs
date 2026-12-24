using NexusClash.Simulation.Matches;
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
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.FogOfWar;

/// <summary>
/// High-ground Sight in the views: what the Cliff hides from the low Side is hidden in the world and
/// on the Minimap until a friendly Robot reaches the level. The Sight rules themselves are simulation
/// tests (HighGroundSightTests, HighGroundTests).
/// </summary>
[TestSuite]
public sealed class HighGroundSightTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task TheWorldAndMinimapHideWhatACliffHidesUntilAFriendReachesTheLevel()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HighGroundSightScene" });
        Node3D root = new() { Name = "HighGroundSightRoot" };
        runner.Scene().AddChild(root);

        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            var config = MatchConfig.LoadDefault();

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
            EntityId highOrange = MatchStaging.SpawnRobot(match, SideId.Orange, RobotType.CombatRobot, highEnemyPos);
            Building lowPlayerTurret = ArenaBuilder.CreateBuildingNode("LowPlayerTurret", lowBuildingPos, SideId.Cyan, BuildingIds.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(lowPlayerTurret);
            Building highOrangeTurret = ArenaBuilder.CreateBuildingNode("HighOrangeTurret", highBuildingPos, SideId.Orange, BuildingIds.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(highOrangeTurret);

            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            // Low-ground Robot and Building cannot see across the Cliff onto High ground.
            AssertThat(fog.GetPlayerVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(match.TryGetRobot(highOrange, out _)).IsFalse();
            AssertThat(highOrangeTurret.IsVisibleToPlayer).IsFalse();
            AssertThat(minimap.GetTerrainVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(minimap.IsEntityVisibleOnMinimap(highOrangeTurret)).IsFalse();

            // Friendly unit reaches the high level -> plateau and enemy become visible in world and on Minimap.
            MatchStaging.WalkRobot(lowPlayer, map.Terrain.OnGround(new Vector3(2f, 0f, -10f).ToNumerics()).ToGodot());
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(fog.GetPlayerVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Visible);
            AssertThat(match.TryGetRobot(highOrange, out Robot? seenOrange)).IsTrue();
            AssertThat(seenOrange!.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.GetTerrainVisibilityAt(highEnemyPos)).IsEqual(VisibilityState.Visible);
            AssertThat(minimap.IsEntityVisibleOnMinimap(seenOrange)).IsTrue();
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }
}
