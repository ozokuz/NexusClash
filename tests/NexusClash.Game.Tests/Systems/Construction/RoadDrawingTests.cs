using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Roads;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>Drawing roads in a match scene of Long Combined, as the mouse does it.</summary>
[TestSuite]
public sealed class RoadDrawingTests
{
    private static readonly DefinitionId _longCombined = new("long_combined");

    /// <summary>What shows while dragging is what is laid on letting go; the tool stays in hand, and a road over Rail-bed becomes a crossing.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void ADraggedRoadIsShownAndThenLaid()
    {
        NavSceneRoot nav = Begin(new DefinitionId("clankers"), out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            BuildingPlacementController placement = nav.Arena!.PlacementController;
            RoadViews views = RoadViews.FindFor(match)!;
            Vector3 from = OpenGround(nav);

            placement.BeginPlacement(RoadTools.RailBed);
            placement.DrawRoad(from, from + new Vector3(4f, 0f, 0f), letGo: false);
            AssertThat(views.Drawn.Shown.Values.Sum()).IsEqual(5);
            AssertThat(placement.RoadText).StartsWith("5 cells for ");
            AssertThat(views.Laid.Shown.Values.Sum()).IsEqual(0);

            placement.DrawRoad(from, from + new Vector3(4f, 0f, 0f));
            match.RunTicks(2);
            AssertThat(views.Laid.Shown.Values.Sum()).IsEqual(5);
            AssertThat(placement.IsDrawingRoad).IsTrue();

            placement.BeginPlacement(RoadTools.Dirt);
            placement.DrawRoad(from + new Vector3(2f, 0f, -2f), from + new Vector3(2f, 0f, 2f));
            match.RunTicks(2);
            AssertThat(views.Laid.Shown.GetValueOrDefault((RoadKind.RailBed, "Crossing"))).IsEqual(1);
            AssertThat(views.Laid.Shown.Where(shown => shown.Key.Kind == RoadKind.Dirt).Sum(shown => shown.Value)).IsEqual(4);

            placement.CancelPlacement();
            AssertThat(views.Drawn.Shown.Count).IsEqual(0);
            AssertThat(placement.IsDrawingRoad).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    /// <summary>A Faction that digs its roads sees them planned, and a right-click there sends the selected Workers to work on them.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void ARightClickOnAPlannedRoadSendsWorkersThere()
    {
        NavSceneRoot nav = Begin(new DefinitionId("elarans"), out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            Vector3 from = OpenGround(nav);
            Unit[] workers = [.. match.GetUnits(SideId.Cyan).Where(unit => match.Definitions!.GetUnit(unit.Type).CanBuild)];
            BuildingPlacementController placement = nav.Arena!.PlacementController;
            placement.BeginPlacement(RoadTools.Paved);
            placement.DrawRoad(from, from + new Vector3(4f, 0f, 0f));
            placement.CancelPlacement();
            match.RunTicks(2);
            AssertThat(RoadViews.FindFor(match)!.Planned.Shown.Values.Sum()).IsEqual(5);
            AssertThat(workers.Count(IsOnRoad)).IsEqual(1);

            HumanPlayerInput input = nav.Arena.PlayerInput;
            Unit idle = workers.First(unit => !IsOnRoad(unit));
            input.Selection.SelectSingleUnit(idle);
            AssertThat(input.RoadHintAt(from)).IsNotEmpty();
            input.HandleRightClickTarget(match, from, shiftHeld: false);
            match.RunTicks(2);
            AssertThat(IsOnRoad(idle)).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static bool IsOnRoad(Unit unit) => unit.Shown?.Detail?.Activity.Kind == Simulation.Views.UnitActivityKind.WorkingOnRoad;

    private static NavSceneRoot Begin(DefinitionId faction, out Node3D host)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, _longCombined) with { MapSeed = 4242, Factions = [faction, new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host);
        MatchStaging.SetTier(nav.MatchController, SideId.Cyan, 3);
        MatchStaging.SetGoods(nav.MatchController, SideId.Cyan, [.. new[] { "steel", "planks", "stone", "ore" }.Select(good => new GoodAmount(new DefinitionId(good), 50))]);
        nav.MatchController.RunTicks(2);
        return nav;
    }

    /// <summary>Ground near the HQ with room for a road of 5 cells and one across it.</summary>
    private static Vector3 OpenGround(NavSceneRoot nav) =>
        UiTestHelper.FindSpot(nav.MatchController, new DefinitionId("depot"), nav.Arena!.PlayerHq.GlobalPosition) - new Vector3(2f, 0f, 0f);
}
