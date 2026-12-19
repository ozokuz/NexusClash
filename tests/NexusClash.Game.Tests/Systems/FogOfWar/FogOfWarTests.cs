using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.FogOfWar;

[TestSuite]
public sealed class FogOfWarTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task SightRangesAndExplorationLifecycle()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FogLifecycleScene" });
        Node3D root = new() { Name = "FogLifecycleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;
            AssertThat(fog).IsNotNull();
            AssertThat(fog.IsInitialized).IsTrue();
            AssertThat(fog.CellSize).IsEqualApprox(1f, 0.001f);
            AssertThat(fog.GridWidth).IsEqual(96);
            AssertThat(fog.GridHeight).IsEqual(96);

            // Verify shared sight ranges on both sides.
            AssertThat(match.PlayerHq!.SightRange).IsEqualApprox(18f, 0.001f);
            AssertThat(match.OrangeHq!.SightRange).IsEqualApprox(18f, 0.001f);

            Robot playerWorker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(-30f, 0f, -30f));
            Robot playerCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-40f, 0f, -40f));
            Robot orangeWorker = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(30f, 0f, 30f));
            Robot orangeCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, new Vector3(40f, 0f, 40f));

            AssertThat(playerWorker.SightRange).IsEqualApprox(10f, 0.001f);
            AssertThat(orangeWorker.SightRange).IsEqualApprox(10f, 0.001f);
            AssertThat(playerCombat.SightRange).IsEqualApprox(12f, 0.001f);
            AssertThat(orangeCombat.SightRange).IsEqualApprox(12f, 0.001f);

            Building woodStation = ArenaBuilder.CreateBuildingNode("PWood", new Vector3(-42f, 0f, -38f), SideId.Cyan, BuildingType.WoodStation, config, arena.BuildingsRoot);
            match.RegisterBuilding(woodStation);
            Building metalFactory = ArenaBuilder.CreateBuildingNode("PMetal", new Vector3(-38f, 0f, -42f), SideId.Cyan, BuildingType.MetalFactory, config, arena.BuildingsRoot);
            match.RegisterBuilding(metalFactory);
            Building turret = ArenaBuilder.CreateBuildingNode("PTurret", new Vector3(-36f, 0f, -36f), SideId.Cyan, BuildingType.Turret, config, arena.BuildingsRoot);
            match.RegisterBuilding(turret);

            AssertThat(woodStation.SightRange).IsEqualApprox(10f, 0.001f);
            AssertThat(metalFactory.SightRange).IsEqualApprox(10f, 0.001f);
            AssertThat(turret.SightRange).IsEqualApprox(12f, 0.001f);

            // Create an unexplored Deposit at (0, 0, 0) and register it on MatchController.
            Deposit centerDeposit = CreateTestDeposit(arena.DepositsRoot, new Vector3(0f, 0f, 0f), RawResourceType.Crystal);
            match.RegisterDeposit(centerDeposit);

            // Place an Orange Robot, Orange Building, and Orange Construction site near center.
            Robot centerOrangeRobot = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(2f, 0f, 0f));
            Building centerOrangeBuilding = ArenaBuilder.CreateBuildingNode("CenterOrangeStation", new Vector3(-2f, 0f, 4f), SideId.Orange, BuildingType.OreStation, config, arena.BuildingsRoot);
            match.RegisterBuilding(centerOrangeBuilding);
            Building centerOrangeSite = ArenaBuilder.CreateBuildingNode("CenterOrangeSite", new Vector3(4f, 0f, -4f), SideId.Orange, BuildingType.WoodStation, config, arena.BuildingsRoot, startUnderConstruction: true);
            match.RegisterBuilding(centerOrangeSite);

            AssertThat(centerOrangeSite.IsUnderConstruction).IsTrue();
            AssertThat(centerOrangeSite.SightRange).IsEqualApprox(6f, 0.001f);

            fog.RefreshVisibility();

            // Unexplored checks.
            AssertThat(fog.GetPlayerVisibilityAt(match.PlayerHq!.GlobalPosition)).IsEqual(VisibilityState.Visible);
            AssertThat(fog.GetPlayerVisibilityAt(new Vector3(0f, 0f, 0f))).IsEqual(VisibilityState.Unexplored);
            AssertThat(fog.GetPlayerVisibilityAt(match.OrangeHq!.GlobalPosition)).IsEqual(VisibilityState.Unexplored);

            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Unexplored);
            AssertThat(centerDeposit.IsRenderedForPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerDeposit)).IsFalse();

            AssertThat(centerOrangeRobot.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeRobot)).IsFalse();
            AssertThat(centerOrangeBuilding.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeBuilding)).IsFalse();
            AssertThat(centerOrangeSite.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeSite)).IsFalse();

            // Complete construction while still hidden -> must stay hidden, drawn as last seen.
            MatchStaging.FinishConstruction(centerOrangeSite);
            AssertThat(centerOrangeSite.BoundState!.IsUnderConstruction).IsFalse();
            AssertThat(centerOrangeSite.IsUnderConstruction).IsTrue();
            AssertThat(centerOrangeSite.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeSite)).IsFalse();

            // Exact 10m vs 12m boundary test against enemy Robot at (11.2, 0, -20) from scout at (0, 0, -20).
            Robot boundaryEnemy = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(11.2f, 0f, -20f));
            MatchStaging.PlaceRobot(boundaryEnemy, new Vector3(11.2f, 0f, -20f));
            MatchStaging.PlaceRobot(playerWorker, new Vector3(0f, 0f, -20f));
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, boundaryEnemy)).IsFalse();

            MatchStaging.PlaceRobot(playerCombat, new Vector3(0f, 0f, -20f));
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, boundaryEnemy)).IsTrue();

            // Scout center (0, 0, 0) with playerWorker.
            MatchStaging.PlaceRobot(playerWorker, new Vector3(0f, 0f, 0f));
            fog.RefreshVisibility();

            AssertThat(fog.GetPlayerVisibilityAt(new Vector3(0f, 0f, 0f))).IsEqual(VisibilityState.Visible);
            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Visible);
            AssertThat(AnyVisualVisible(centerDeposit)).IsTrue();
            AssertThat(centerOrangeRobot.IsVisibleToPlayer).IsTrue();
            AssertThat(AnyVisualVisible(centerOrangeRobot)).IsTrue();
            AssertThat(centerOrangeBuilding.IsVisibleToPlayer).IsTrue();
            AssertThat(AnyVisualVisible(centerOrangeBuilding)).IsTrue();

            // Exit from sight: move both scouts back near Player HQ.
            MatchStaging.PlaceRobot(playerWorker, new Vector3(-40f, 0f, -40f));
            MatchStaging.PlaceRobot(playerCombat, new Vector3(-40f, 0f, -40f));
            fog.RefreshVisibility();

            AssertThat(fog.GetPlayerVisibilityAt(new Vector3(0f, 0f, 0f))).IsEqual(VisibilityState.Explored);
            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Explored);
            AssertThat(centerDeposit.IsDiscoveredByPlayer).IsTrue();
            AssertThat(AnyVisualVisible(centerDeposit)).IsTrue();
            AssertThat(centerOrangeRobot.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeRobot)).IsFalse();
            AssertThat(centerOrangeBuilding.IsVisibleToPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerOrangeBuilding)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task OrangeSideSpecificSightDoesNotMutatePlayerExploration()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FogOrangeSightScene" });
        Node3D root = new() { Name = "FogOrangeSightRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;

            // The Bot starts knowing Player HQ, even without sight of it.
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Orange, match.PlayerHq!)).IsTrue();
            AssertThat(fog.CanSideTargetEntity(SideId.Orange, match.PlayerHq!)).IsTrue();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, match.OrangeHq!)).IsFalse();

            // Player builds a new building and has a Robot at (-10, 0, -25) (unknown to the Bot).
            Building playerNewBuilding = ArenaBuilder.CreateBuildingNode(
                "PlayerForwardFactory",
                new Vector3(-10f, 0f, -25f),
                SideId.Cyan,
                BuildingType.RobotFactory,
                config,
                arena.BuildingsRoot);
            match.RegisterBuilding(playerNewBuilding);
            Robot playerForwardRobot = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(-12f, 0f, -25f));
            MatchStaging.PlaceRobot(playerForwardRobot, new Vector3(-12f, 0f, -25f));
            fog.RefreshVisibility();

            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, playerNewBuilding)).IsFalse();
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Orange, playerNewBuilding)).IsFalse();
            AssertThat(fog.IsEntityVisibleTo(SideId.Orange, playerForwardRobot)).IsFalse();

            // Snapshot player exploration state at Orange scout location and Orange HQ before the Bot scouts.
            Vector3 orangeScoutPos = new(-4f, 0f, -20f); // ~7.8m from playerNewBuilding, ~9.4m from playerForwardRobot
            Vector3 farUnexploredPos = new(30f, 0f, 20f);
            AssertThat(fog.GetPlayerVisibilityAt(farUnexploredPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(fog.GetPlayerVisibilityAt(match.OrangeHq!.GlobalPosition)).IsEqual(VisibilityState.Unexplored);

            // Spawn Orange scout at farUnexploredPos first (far from player), then move to orangeScoutPos.
            Robot orangeScout = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, farUnexploredPos);
            MatchStaging.PlaceRobot(orangeScout, farUnexploredPos);
            fog.RefreshVisibility();
            AssertThat(fog.GetPlayerVisibilityAt(farUnexploredPos)).IsEqual(VisibilityState.Unexplored);

            MatchStaging.PlaceRobot(orangeScout, orangeScoutPos);
            fog.RefreshVisibility();

            // Query Orange side-specific sight.
            List<Robot> orangeVisibleRobots = new();
            List<Building> orangeVisibleBuildings = new();
            List<Building> orangeDiscoveredBuildings = new();
            fog.GetVisibleEnemyRobots(SideId.Orange, orangeVisibleRobots);
            fog.GetVisibleEnemyBuildings(SideId.Orange, orangeVisibleBuildings);
            fog.GetDiscoveredEnemyBuildings(SideId.Orange, orangeDiscoveredBuildings);

            AssertThat(fog.QuerySideSightAndRecordDiscovery(SideId.Orange, playerNewBuilding)).IsTrue();
            AssertThat(fog.HasSideDiscoveredBuilding(SideId.Orange, playerNewBuilding)).IsTrue();
            AssertThat(orangeVisibleRobots.Contains(playerForwardRobot)).IsTrue();
            AssertThat(orangeVisibleBuildings.Contains(playerNewBuilding)).IsTrue();
            AssertThat(orangeDiscoveredBuildings.Contains(playerNewBuilding)).IsTrue();
            AssertThat(orangeDiscoveredBuildings.Contains(match.PlayerHq!)).IsTrue();

            // Verify player exploration state was NOT altered by Bot discovery.
            AssertThat(fog.GetPlayerVisibilityAt(farUnexploredPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(fog.GetPlayerVisibilityAt(match.OrangeHq!.GlobalPosition)).IsEqual(VisibilityState.Unexplored);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task LocalViewerSideLanIsolationAndSoloDebugActions()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FogLanAndDebugScene" });
        Node3D root = new() { Name = "FogLanAndDebugRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;

            // Solo mode: hidden enemy cannot be targeted by Player, visible enemy can.
            Robot hiddenEnemy = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, new Vector3(10f, 0f, 10f));
            MatchStaging.PlaceRobot(hiddenEnemy, new Vector3(10f, 0f, 10f));
            fog.RefreshVisibility();

            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, hiddenEnemy)).IsFalse();

            Robot scout = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(8f, 0f, 10f));
            MatchStaging.PlaceRobot(scout, new Vector3(8f, 0f, 10f));
            fog.RefreshVisibility();

            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, hiddenEnemy)).IsTrue();
            MatchStaging.PlaceRobot(scout, new Vector3(-40f, 0f, -40f));
            fog.RefreshVisibility();
            AssertThat(fog.CanSideTargetEntity(SideId.Cyan, hiddenEnemy)).IsFalse();

            // Solo debug actions work.
            Vector3 center = Vector3.Zero;
            AssertThat(fog.GetPlayerVisibilityAt(center)).IsEqual(VisibilityState.Unexplored);

            fog.ToggleFullMapReveal();
            AssertThat(fog.IsFullMapRevealEnabled).IsTrue();
            AssertThat(hiddenEnemy.IsVisibleToPlayer).IsTrue();
            fog.ToggleFullMapReveal();
            AssertThat(fog.IsFullMapRevealEnabled).IsFalse();
            AssertThat(hiddenEnemy.IsVisibleToPlayer).IsFalse();

            fog.ExploreWholeMap();
            AssertThat(fog.GetPlayerVisibilityAt(center)).IsEqual(VisibilityState.Explored);

            // LAN Guest (SideId.Orange) perspective: re-initialize as LAN match with LocalViewerSide = Orange.
            match.SetLocalSide(SideId.Orange);
            fog.SetLanMatch(true);
            fog.Initialize(match);

            AssertThat(fog.LocalViewerSide).IsEqual(SideId.Orange);
            AssertThat(fog.LocalSide).IsEqual(SideId.Orange);
            AssertThat(fog.GetPlayerVisibilityAt(match.OrangeHq!.GlobalPosition)).IsEqual(VisibilityState.Visible);
            AssertThat(fog.GetPlayerVisibilityAt(match.PlayerHq!.GlobalPosition)).IsEqual(VisibilityState.Unexplored);
            AssertThat(match.OrangeHq!.IsVisibleToPlayer).IsTrue();
            AssertThat(match.PlayerHq!.IsVisibleToPlayer).IsFalse();
            // Who knows the enemy starting HQs is a Match setting fixed when the match is made
            // (xUnit FogOfWarTests.OnlySidesThatKnowTheEnemyHqsMayTargetThemUnseen).

            // Debug actions must be disabled in LAN mode.
            fog.ToggleFullMapReveal();
            AssertThat(fog.IsFullMapRevealEnabled).IsFalse();
            fog.ExploreWholeMap();
            AssertThat(fog.GetPlayerVisibilityAt(center)).IsEqual(VisibilityState.Unexplored);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task FogOverlayShaderAndTextureMatchGridState()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "FogOverlayScene" });
        Node3D root = new() { Name = "FogOverlayRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            FogOfWarSystem fog = match.FogOfWar!;

            // Shader and overlay mesh must load cleanly in headless mode.
            AssertThat(ResourceLoader.Exists(FogOfWarSystem.DefaultShaderPath)).IsTrue();
            AssertThat(fog.FogTexture).IsNotNull();
            AssertThat(fog.FogImage).IsNotNull();
            AssertThat(fog.FogMaterial).IsNotNull();
            AssertThat(fog.FogVolumeMesh).IsNotNull();
            AssertThat(fog.FogMaterial!.Shader).IsNotNull();

            // Texture dimensions match 1m cell grid (96x96).
            AssertThat(fog.FogTexture!.GetWidth()).IsEqual(96);
            AssertThat(fog.FogTexture.GetHeight()).IsEqual(96);
            AssertThat(fog.FogImage!.GetFormat()).IsEqual(Image.Format.R8);

            // Shader uniforms match Unity's exact alphas and fog color.
            AssertThat((float)fog.FogMaterial.GetShaderParameter("unexplored_alpha")).IsEqualApprox(0.98f, 0.001f);
            AssertThat((float)fog.FogMaterial.GetShaderParameter("explored_alpha")).IsEqualApprox(0.56f, 0.001f);
            var matColor = (Color)fog.FogMaterial.GetShaderParameter("fog_color");
            AssertThat(matColor.R).IsEqualApprox(0.04f, 0.001f);
            AssertThat(matColor.G).IsEqualApprox(0.06f, 0.001f);
            AssertThat(matColor.B).IsEqualApprox(0.09f, 0.001f);
            AssertThat((Vector2)fog.FogMaterial.GetShaderParameter("fog_origin")).IsEqual(new Vector2(-48f, -48f));
            AssertThat((Vector2)fog.FogMaterial.GetShaderParameter("fog_size")).IsEqual(new Vector2(96f, 96f));

            // Pixel values reflect Unexplored (0), Visible (255), and Explored (128).
            AssertThat(fog.TryWorldToCell(match.PlayerHq!.GlobalPosition, out int hqX, out int hqZ)).IsTrue();
            AssertThat(fog.TryWorldToCell(Vector3.Zero, out int centerX, out int centerZ)).IsTrue();

            AssertThat(fog.FogImage.GetPixel(hqX, hqZ).R8).IsEqual(255);
            AssertThat(fog.FogImage.GetPixel(centerX, centerZ).R8).IsEqual(0);

            // Scout center -> pixel becomes 255; retreat -> pixel becomes 128.
            Robot scout = match.SpawnRobot(SideId.Cyan, RobotType.Worker, Vector3.Zero);
            MatchStaging.PlaceRobot(scout, Vector3.Zero);
            fog.RefreshVisibility();
            AssertThat(fog.FogImage.GetPixel(centerX, centerZ).R8).IsEqual(255);

            MatchStaging.PlaceRobot(scout, new Vector3(-40f, 0f, -40f));
            fog.RefreshVisibility();
            AssertThat(fog.FogImage.GetPixel(centerX, centerZ).R8).IsEqual(128);

            // Full map reveal -> even unexplored Orange HQ pixel renders as 255.
            AssertThat(fog.TryWorldToCell(match.OrangeHq!.GlobalPosition, out int orangeX, out int orangeZ)).IsTrue();
            AssertThat(fog.FogImage.GetPixel(orangeX, orangeZ).R8).IsEqual(0);

            fog.ToggleFullMapReveal();
            AssertThat(fog.FogImage.GetPixel(orangeX, orangeZ).R8).IsEqual(255);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static Deposit CreateTestDeposit(Node parent, Vector3 pos, RawResourceType type)
    {
        var dep = Deposit.Instantiate(type);
        dep.Name = $"TestDeposit_{type}";
        dep.Position = pos;
        parent.AddChild(dep);
        return dep;
    }

    private static bool AnyVisualVisible(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child.Name == "SelectionRing" || child.Name == "SelectionOutline")
            {
                continue;
            }

            if (child is Node3D n3d && !n3d.Visible)
            {
                continue;
            }

            if (child is VisualInstance3D visual && visual.Visible)
            {
                return true;
            }

            if (AnyVisualVisible(child))
            {
                return true;
            }
        }

        return false;
    }
}
