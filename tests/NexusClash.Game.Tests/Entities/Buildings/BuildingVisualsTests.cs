using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>Tests for building placement preview tinting and authored building scene visuals.</summary>
[TestSuite]
public sealed class BuildingVisualsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BuildingPlacementPreviewBuildsGhostAndRangeRingWithStateTinting()
    {
        Node3D root = new() { Name = "PlacementPreviewTestRoot" };
        try
        {
            Node3D preview = BuildingPlacementPreview.CreatePlacementPreview(
                BuildingIds.WoodStation,
                BuildingCatalog.Default.Find(BuildingIds.WoodStation)!.FootprintSize,
                12f,
                out MeshInstance3D[] tintRenderers);
            root.AddChild(preview);

            AssertThat(tintRenderers).IsNotNull();
            AssertThat(tintRenderers.Length).IsEqual(2);
            AssertThat(preview.GetNodeOrNull<Node3D>("GatherRangeRing")).IsNotNull();

            BuildingPlacementPreview.SetPreviewState(tintRenderers, PlacementPreviewState.WaitingForGoods);
            AssertThat(tintRenderers[0].MaterialOverride)
                .IsSame(BuildingPlacementPreview.GetPreviewMaterial(PlacementPreviewState.WaitingForGoods));

            BuildingPlacementPreview.SetPreviewValidity(tintRenderers, false);
            AssertThat(tintRenderers[0].MaterialOverride)
                .IsSame(BuildingPlacementPreview.GetPreviewMaterial(PlacementPreviewState.Invalid));
        }
        finally
        {
            root.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArenaHqAndBuildingsUseAuthoredBuildingScenes()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HqVisualsTestScene" });
        Node3D root = new() { Name = "HqVisualsRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = ArenaBuilder.BuildArena(root);
            AssertThat(arena.PlayerHq.GetNodeOrNull<Node3D>("OperationalVisuals")).IsNotNull();
            AssertThat(arena.PlayerHq.GetNodeOrNull<Node3D>("OperationalVisuals").Visible).IsTrue();
            AssertThat(arena.PlayerHq.GetNodeOrNull<Node3D>("ConstructionVisuals")).IsNotNull();
            AssertThat(arena.PlayerHq.GetNodeOrNull<Node3D>("ConstructionVisuals").Visible).IsFalse();
            AssertThat(arena.PlayerHq.GetNodeOrNull<Node3D>("SelectionOutline")).IsNotNull();

            Building woodStation = ArenaBuilder.CreateBuildingNode(
                "TestWoodStation",
                new Vector3(-24f, 0f, -24f),
                SideId.Cyan,
                BuildingIds.WoodStation,
                arena.Config,
                arena.BuildingsRoot);
            AssertThat(woodStation.GetNodeOrNull<Node3D>("OperationalVisuals/Model")?.SceneFilePath).IsEqual("res://Game/Entities/Buildings/ResourceStation/wood_station.glb");
            AssertThat(woodStation.IsOperational).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
