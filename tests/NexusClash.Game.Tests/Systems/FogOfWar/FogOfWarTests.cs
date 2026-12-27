using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.FogOfWar;

/// <summary>
/// Fog of war in the views: what is hidden is not drawn, the overlay texture follows the grid, the
/// debug reveal works in solo play only, and a LAN Guest sees from its own Side. The sight rules
/// themselves are simulation tests (FogOfWarTests, HighGroundSightTests, ObserverTests).
/// </summary>
[TestSuite]
public sealed class FogOfWarTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TheFogCoversTheTallestTreeAlsoOnTheHighestGround()
    {
        MatchSettings settings = MatchSettings.Default with { MapSeed = 86 };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ElevationLevels = 3, ElevationCoverage = 35 } });
        ArenaBuildResult arena = UiTestHelper.CreateMatchScene(out Node3D host).Arena!;
        try
        {
            arena.FogOfWar.ExploreWholeMap();
            float highest = arena.Map.Terrain.MaxLevel * MapTerrain.LevelHeight;
            float tallest = arena.MatchController.Deposits.Max(deposit => deposit.DrawnHeight);

            AssertThat(arena.Map.Terrain.MaxLevel).IsGreater(1);
            AssertThat(tallest).IsGreater(0f);
            AssertThat(arena.FogOfWar.FogMaterial!.GetShaderParameter("fog_top").AsSingle()).IsGreater(highest + tallest);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task HiddenEntitiesAreNotDrawnSeenOnesAreAndAFoundDepositStaysDrawn()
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
            AssertThat(fog.IsInitialized).IsTrue();
            AssertThat(fog.GridWidth).IsEqual(96);
            AssertThat(fog.GridHeight).IsEqual(96);

            Deposit centerDeposit = CreateTestDeposit(arena.DepositsRoot, new Vector3(0f, 0f, 0f), ShippedGoods.Crystal);
            match.RegisterDeposit(centerDeposit);
            EntityId centerOrangeUnit = MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.Worker, new Vector3(2f, 0f, 0f));
            Building centerOrangeBuilding = ArenaBuilder.CreateBuildingNode("CenterOrangeStation", new Vector3(-2f, 0f, 4f), SideId.Orange, BuildingIds.OreStation, config, arena.BuildingsRoot);
            match.RegisterBuilding(centerOrangeBuilding);
            Building centerOrangeSite = ArenaBuilder.CreateBuildingNode("CenterOrangeSite", new Vector3(4f, 0f, -4f), SideId.Orange, BuildingIds.WoodStation, config, arena.BuildingsRoot, startUnderConstruction: true);
            match.RegisterBuilding(centerOrangeSite);
            EntityId buildingId = centerOrangeBuilding.Id;
            EntityId siteId = centerOrangeSite.Id;
            fog.RefreshVisibility();

            // Unexplored: nothing there is drawn, and the hidden Unit has no node.
            AssertThat(fog.GetPlayerVisibilityAt(match.PlayerHq!.GlobalPosition)).IsEqual(VisibilityState.Visible);
            AssertThat(fog.GetPlayerVisibilityAt(Vector3.Zero)).IsEqual(VisibilityState.Unexplored);
            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Unexplored);
            AssertThat(centerDeposit.IsRenderedForPlayer).IsFalse();
            AssertThat(AnyVisualVisible(centerDeposit)).IsFalse();
            AssertThat(match.TryGetUnit(centerOrangeUnit, out _)).IsFalse();
            AssertThat(match.TryGetBuilding(buildingId, out _)).IsFalse();
            AssertThat(match.TryGetBuilding(siteId, out _)).IsFalse();

            // A site finished out of sight still has no node.
            MatchStaging.FinishConstruction(match, siteId);
            AssertThat(match.Simulation!.GetBuilding(siteId).IsUnderConstruction).IsFalse();
            AssertThat(match.TryGetBuilding(siteId, out _)).IsFalse();

            // In sight: drawn.
            Unit scout = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, Vector3.Zero);
            MatchStaging.WalkUnit(scout, Vector3.Zero);
            fog.RefreshVisibility();
            AssertThat(fog.GetPlayerVisibilityAt(Vector3.Zero)).IsEqual(VisibilityState.Visible);
            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Visible);
            AssertThat(AnyVisualVisible(centerDeposit)).IsTrue();
            AssertThat(match.TryGetUnit(centerOrangeUnit, out Unit? seenUnit)).IsTrue();
            AssertThat(seenUnit!.IsVisibleToPlayer).IsTrue();
            AssertThat(AnyVisualVisible(seenUnit)).IsTrue();
            AssertThat(match.TryGetBuilding(buildingId, out Building? seenBuilding)).IsTrue();
            AssertThat(seenBuilding!.IsVisibleToPlayer).IsTrue();
            AssertThat(AnyVisualVisible(seenBuilding)).IsTrue();

            // Out of sight again: the found Deposit stays drawn, the enemy Unit and building do not.
            MatchStaging.WalkUnit(scout, new Vector3(-40f, 0f, -40f));
            fog.RefreshVisibility();
            AssertThat(fog.GetPlayerVisibilityAt(Vector3.Zero)).IsEqual(VisibilityState.Explored);
            AssertThat(centerDeposit.PlayerVisibility).IsEqual(VisibilityState.Explored);
            AssertThat(centerDeposit.IsDiscoveredByPlayer).IsTrue();
            AssertThat(AnyVisualVisible(centerDeposit)).IsTrue();
            AssertThat(match.TryGetUnit(centerOrangeUnit, out _)).IsFalse();
            AssertThat(match.TryGetBuilding(buildingId, out _)).IsFalse();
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

            EntityId hiddenEnemy = MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.CombatRobot, new Vector3(10f, 0f, 10f));
            MatchStaging.WalkUnit(match, hiddenEnemy, new Vector3(10f, 0f, 10f));
            fog.RefreshVisibility();
            AssertThat(match.TryGetUnit(hiddenEnemy, out _)).IsFalse();

            // Solo debug actions work.
            Vector3 center = Vector3.Zero;
            AssertThat(fog.GetPlayerVisibilityAt(center)).IsEqual(VisibilityState.Unexplored);

            // The reveal watches as a spectator: the hidden enemy is drawn while it lasts.
            fog.ToggleFullMapReveal();
            AssertThat(fog.IsFullMapRevealEnabled).IsTrue();
            AssertThat(match.LocalViewer).IsEqual(Viewer.Spectator);
            AssertThat(match.TryGetUnit(hiddenEnemy, out Unit? revealed)).IsTrue();
            AssertThat(revealed!.IsVisibleToPlayer).IsTrue();
            fog.ToggleFullMapReveal();
            AssertThat(fog.IsFullMapRevealEnabled).IsFalse();
            AssertThat(match.LocalViewer).IsEqual(Viewer.Of(SideId.Cyan));
            AssertThat(match.TryGetUnit(hiddenEnemy, out _)).IsFalse();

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
            // The opening view must be right before any tick: a short frame runs none.
            match.SimulationSpeed = 0f;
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
            Unit scout = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, Vector3.Zero);
            MatchStaging.WalkUnit(scout, Vector3.Zero);
            fog.RefreshVisibility();
            AssertThat(fog.FogImage.GetPixel(centerX, centerZ).R8).IsEqual(255);

            MatchStaging.WalkUnit(scout, new Vector3(-40f, 0f, -40f));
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

    private static Deposit CreateTestDeposit(Node parent, Vector3 pos, DefinitionId type)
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
