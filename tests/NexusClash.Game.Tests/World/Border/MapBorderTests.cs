using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Border;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Border;

[TestSuite]
[RequireGodotRuntime]
public sealed class MapBorderTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>The line follows the edge of a Map that is no rectangle, all round, and shows only while the player places something.</summary>
    [TestCase]
    public void TheLineIsOnTheEdgeAndShowsOnlyWhileSomethingIsBeingPlaced()
    {
        // A Long match, as it has roads to place.
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined"));
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { Shape = MapShape.Irregular } });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        MapTerrain terrain = nav.MatchController.Map!.Terrain;
        List<(Vector3 From, Vector3 To)> sides = [.. MapBorder.Sides(terrain)];
        AssertThat(sides.All(side => IsInside(side, 0.5f) != IsInside(side, -0.5f))).IsTrue();
        // Each corner is the end of one side and the start of the next, so there is no gap.
        AssertThat(sides.SelectMany(side => new[] { side.From, side.To }).GroupBy(corner => new Vector2(corner.X, corner.Z)).All(corner => corner.Count() % 2 == 0)).IsTrue();

        var border = (MapBorder)_host!.FindChild("MapBorder", owned: false);
        BuildingPlacementController placement = nav.PlacementController;
        placement.SetProcess(false);
        border._Process(0.0);
        AssertThat(border.Visible).IsFalse();
        foreach (DefinitionId kind in new[] { new DefinitionId("wood_station"), new DefinitionId("road_dirt") })
        {
            Vector3 at = nav.MatchController.GetHq(Simulation.SideId.Cyan)!.GlobalPosition + new Vector3(6f, 0f, 0f);
            placement.BeginPlacement(kind);
            placement.UpdatePreviewAt(at, Vector2.Zero);
            border._Process(0.0);
            AssertThat(border.Visible).IsTrue();
            AssertThat(border.ClearNear!.Value.DistanceTo(at)).IsLess(2f);

            placement.CancelPlacement();
            border._Process(0.0);
            AssertThat(border.Visible).IsFalse();
        }

        bool IsInside((Vector3 From, Vector3 To) side, float aside)
        {
            Vector3 along = (side.To - side.From).Normalized();
            Vector3 at = ((side.From + side.To) * 0.5f) + (new Vector3(along.Z, 0f, -along.X) * aside);
            return terrain.IsInside(Mathf.FloorToInt(at.X - terrain.Origin.X), Mathf.FloorToInt(at.Z - terrain.Origin.Y));
        }
    }
}
