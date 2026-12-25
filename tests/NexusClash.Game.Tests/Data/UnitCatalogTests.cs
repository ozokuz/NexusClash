using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.IdleFinder;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Screens;
using ShippedDefinitions = NexusClash.Simulation.Tests.Shared.ShippedDefinitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// A Unit is authored in its Resource, scene and catalogue alone: a third one added to a test
/// catalogue is queued, built, drawn, selected and found Idle, and a catalogue with bad ids does not load.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class UnitCatalogTests
{
    private static readonly DefinitionId _scout = new("scout");

    [TestCase]
    public void TheShippedUnitsKeepTheirIdsOrderAndKeys()
    {
        ValueList<UnitRecord> shipped = ShippedDefinitions.Create().Units;
        AssertThat(string.Join(" ", UnitCatalog.Default.All.Select(r => r.Id))).IsEqual(string.Join(" ", shipped.Select(unit => unit.Id)));
        AssertThat(UnitCatalog.Default.All.Select(r => r.CanGather).ToArray()).IsEqual(shipped.Select(unit => unit.Gathering != null).ToArray());
        AssertThat(ControlBindings.QueueUnitKey(UnitIds.Worker, [UnitIds.Worker, UnitIds.CombatRobot])).IsEqual(Key.Z);
        AssertThat(ControlBindings.QueueUnitKey(UnitIds.CombatRobot, [UnitIds.Worker, UnitIds.CombatRobot])).IsEqual(Key.X);
    }

    [TestCase]
    public void AThirdUnitIsQueuedBuiltDrawnAndSelected()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host, TestCatalogs.RulesWithAdded(Scout()));
        try
        {
            MatchController match = nav.Arena!.MatchController;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SelectionPanelView view = nav.Hud!.SelectionView;
            SideState side = match.GetSide(SideId.Cyan);
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
            Building factory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(factory);
            input.Selection.SelectSingleBuilding(factory);
            view.Refresh(input.Selection, side, match);

            ProductionBuildingPanelView panel = view.FactoryPanel;
            AssertThat(panel.QueueButtons.Count).IsEqual(3);
            AssertThat(panel.QueueButtons[2].Type).IsEqual(_scout);
            AssertThat(panel.QueueButtons[2].Button.Badge).IsNull();
            AssertThat(panel.QueueTooltip(_scout).Title).IsEqual("Queue Scout");
            AssertThat(panel.QueueTooltip(_scout).Cost!.Value.Metal).IsEqual(3);

            panel.QueueButtons[2].Button.InvokeClick();
            match.RunTicks(1);
            AssertThat(factory.ProductionBuilding!.ActiveUnit).IsEqual(_scout);
            TestTicks.RunSeconds(match, 2f);

            Unit built = match.GetUnits(SideId.Cyan).Single(r => r.Type == _scout);
            AssertThat(built.DisplayName).IsEqual("Scout");
            AssertThat(built.MaxHp).IsEqual(55);
            AssertThat(built.PicksTargets).IsTrue();
            AssertThat(built.GetNodeOrNull<MeshInstance3D>("Visuals/Chassis")).IsNotNull();
            AssertThat(match.LastView!.TryGetUnit(built.Id, out _)).IsTrue();

            input.Selection.SelectSingleUnit(built);
            view.Refresh(input.Selection, side, match);
            AssertThat(view.TitleLabel.Text).IsEqual("Scout");

            Unit worker = match.GetUnits(SideId.Cyan).First(r => r.Type == UnitIds.Worker);
            Unit combat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, built.GlobalPosition + new Vector3(3f, 0f, 0f));
            input.Selection.ReplaceWithUnits(new List<Unit> { built, combat, worker });
            view.Refresh(input.Selection, side, match);
            AssertThat(view.Tiles.TileCount).IsEqual(3);
            AssertThat(view.Tiles.Tile(2).UnitId).IsEqual(built.Id);
            AssertThat(view.GroupCountText(_scout)).IsEqual("×1");
            AssertThat(view.GroupCountText(UnitIds.CombatRobot)).IsEqual("×1");
            view.GroupButton(_scout).InvokeClick();
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(1);
            AssertThat(input.Selection.SelectedUnits[0]).IsSame(built);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    public void AThirdUnitSpawnsFromTheDebugMenuAndHasItsOwnIdleCount()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host, TestCatalogs.RulesWithAdded(Scout()));
        var menu = MatchDebugMenu.Instantiate();
        host.AddChild(menu);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            menu.Open(match);
            menu.SpawnButton(_scout).InvokeClick();
            match.RunTicks(1);
            Unit spawned = match.GetUnits(SideId.Cyan).Single(r => r.Type == _scout);

            IdleFinderView idle = nav.Hud!.IdleFinder;
            idle.Refresh();
            AssertThat(idle.IdleCount(_scout)).IsEqual(1);
            AssertThat(idle.IdleCount(UnitIds.CombatRobot)).IsEqual(0);
            idle.Button(_scout).InvokeClick();
            AssertThat(nav.Arena.PlayerInput.Selection.SelectedUnits.Single()).IsSame(spawned);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    public void ACatalogueWithARepeatedUnitIdDoesNotLoad()
    {
        AssertThat(LoadFailure(TestCatalogs.CopyUnit(UnitIds.Worker, r => r.DisplayName = "Second Worker")))
            .Contains("\"Second Worker\"").Contains("repeats the id \"worker\"");
    }

    [TestCase]
    public void ACatalogueWithAMissingUnitIdDoesNotLoad()
    {
        AssertThat(LoadFailure(TestCatalogs.CopyUnit(UnitIds.Worker, r => (r.Id, r.DisplayName) = ("", "Nameless Unit"))))
            .Contains("\"Nameless Unit\"").Contains("has no id");
    }

    private static UnitDefinition Scout() => TestCatalogs.CopyUnit(UnitIds.CombatRobot, r =>
    {
        r.Id = "scout";
        r.DisplayName = "Scout";
        r.BuildCost = new() { ["metal"] = 3 };
        r.BuildSeconds = 1f;
        r.MaxHp = 55;
    });

    private static string LoadFailure(UnitDefinition added)
    {
        try
        {
            MatchConfig.FromRules(TestCatalogs.RulesWithAdded(added));
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }

        return "The catalogue loaded.";
    }
}
