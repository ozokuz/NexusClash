using NexusClash.Simulation.Buildings;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Camera bounds, Fog of war, the Minimap and building-placement bounds follow the generated
/// Map's outline and size instead of a fixed 96 × 96 square.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MapOutlineInMatchTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
    }

    private NavSceneRoot LoadMatch(MapShape shape, int width, int depth)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Map = TestMapSettings.Standard(shape, width, depth), MapSeed = 31337 });
        return UiTestHelper.CreateMatchScene(out _host);
    }

    [TestCase]
    public void CameraFogAndMinimapFollowARectangleMap()
    {
        NavSceneRoot nav = LoadMatch(MapShape.Rectangle, 128, 80);
        MatchController match = nav.MatchController;
        RtsCameraController cam = nav.Arena!.CameraController;
        cam.InitializeForMatch(match);
        FogOfWarSystem fog = match.FogOfWar!;
        MinimapView minimap = nav.Hud!.Minimap;
        fog.RefreshVisibility();
        minimap.RefreshNow(match);

        AssertThat(match.MapSize).IsEqual(new Vector2(128f, 80f));
        AssertThat(cam.MaxPanBounds).IsEqual(new Vector2(62f, 38f));
        AssertThat(cam.MinPanBounds).IsEqual(new Vector2(-62f, -38f));
        AssertThat(fog.GridWidth).IsEqual(128);
        AssertThat(fog.GridHeight).IsEqual(80);

        // The Minimap keeps the Map's proportions, whichever quarter turn it shows: the 80 m Depth
        // spans only 80/128 of the side the 128 m Width fills.
        Vector2 nearZ = minimap.WorldToNormalizedMapPoint(new Vector3(0f, 0f, -40f));
        Vector2 farZ = minimap.WorldToNormalizedMapPoint(new Vector3(0f, 0f, 40f));
        AssertThat(nearZ.DistanceTo(farZ)).IsEqualApprox(80f / 128f, 0.01f);
        Vector2 nearX = minimap.WorldToNormalizedMapPoint(new Vector3(-64f, 0f, 0f));
        Vector2 farX = minimap.WorldToNormalizedMapPoint(new Vector3(64f, 0f, 0f));
        AssertThat(nearX.DistanceTo(farX)).IsEqualApprox(1f, 0.01f);

        // Outside the outline the Minimap shows the "outside" colour, whatever the fog says.
        Color outside = minimap.GetThemeColor("outside", MinimapView.ThemeType);
        Image terrain = minimap.TerrainTexture!.GetImage();
        AssertThat(IsSameColour(terrain.GetPixel(0, 0), outside)).IsTrue();
        AssertThat(IsSameColour(terrain.GetPixel(terrain.GetWidth() / 2, terrain.GetHeight() / 2), outside)).IsFalse();
    }

    [TestCase]
    public void BuildingsCanOnlyBePlacedInsideTheOutline()
    {
        NavSceneRoot nav = LoadMatch(MapShape.Round, 96, 96);
        MatchController match = nav.MatchController;
        match.FogOfWar!.ToggleFullMapReveal();

        // Inside the 96 m bounding square but outside the Round outline.
        PlacementValidationResult corner = BuildingPlacementService.ValidatePlacement(
            SideId.Cyan, BuildingIds.Turret, new Vector3(-42f, 0f, -42f), match);
        AssertThat(corner.Reason).IsEqual(PlacementRejection.OutOfBounds);

        // Straddling the curved edge is out of bounds too.
        PlacementValidationResult edge = BuildingPlacementService.ValidatePlacement(
            SideId.Cyan, BuildingIds.Turret, new Vector3(0f, 0f, 47.5f), match);
        AssertThat(edge.Reason).IsEqual(PlacementRejection.OutOfBounds);

        // Well inside the outline the bounds check passes (whatever else the spot hits).
        PlacementValidationResult inside = BuildingPlacementService.ValidatePlacement(
            SideId.Cyan, BuildingIds.Turret, new Vector3(0f, 0f, 30f), match);
        AssertThat(inside.Reason).IsNotEqual(PlacementRejection.OutOfBounds);
    }

    private static bool IsSameColour(Color a, Color b)
    {
        const float byteStep = 1.5f / 255f;
        return Mathf.Abs(a.R - b.R) <= byteStep && Mathf.Abs(a.G - b.G) <= byteStep
            && Mathf.Abs(a.B - b.B) <= byteStep && Mathf.Abs(a.A - b.A) <= byteStep;
    }
}
