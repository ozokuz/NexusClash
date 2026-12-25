using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>
/// The multi-Unit Info card: one tile per selected Unit, grouped by type, with live HP /
/// Magazine / Cargo mini bars; tile clicks and Shift-clicks change the selection; large
/// selections are capped with a "+N" overflow.
/// </summary>
[TestSuite]
public sealed class UnitTileGridTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void MixedSelectionShowsOneTilePerUnitGroupedByTypeWithLiveBars()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Unit combat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, pos);
            Unit workerA = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, pos + new Vector3(2f, 0f, 0f));
            Unit workerB = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, pos + new Vector3(4f, 0f, 0f));

            input.Selection.ReplaceWithUnits(new List<Unit> { combat, workerA, workerB });
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

            UnitTileGrid grid = view.Tiles;
            AssertThat(grid.Visible).IsTrue();
            AssertThat(grid.TileCount).IsEqual(3);
            AssertThat(grid.IsMoreShown).IsFalse();

            // Grouped by type: Workers first, then Combat units.
            AssertThat(grid.Tile(0).UnitId).IsEqual(SelectionManager.IdOf(workerA));
            AssertThat(grid.Tile(1).UnitId).IsEqual(SelectionManager.IdOf(workerB));
            AssertThat(grid.Tile(2).UnitId).IsEqual(SelectionManager.IdOf(combat));
            AssertThat(grid.Tile(0).IsCargoShown).IsTrue();
            AssertThat(grid.Tile(0).IsMagazineShown).IsFalse();
            AssertThat(grid.Tile(2).IsMagazineShown).IsTrue();
            AssertThat(grid.Tile(2).IsCargoShown).IsFalse();
            AssertThat(grid.Tile(2).HpFraction).IsEqualApprox(1f, 0.001f);
            AssertThat(grid.Tile(0).CargoFraction).IsEqualApprox(0f, 0.001f);

            // Live: damage and spent ammo show on the next refresh.
            MatchStaging.Damage(combat, combat.MaxHp / 2);
            MatchStaging.SetAmmo(combat, 0);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
            AssertThat(grid.Tile(2).HpFraction).IsEqualApprox(combat.CurrentHp / (float)combat.MaxHp, 0.001f);
            AssertThat(grid.Tile(2).HpFraction).IsLess(0.75f);
            AssertThat(grid.Tile(2).MagazineFraction).IsEqualApprox(0f, 0.001f);

            // A single Unit shows the single-Unit card, not the tiles.
            input.Selection.SelectSingleUnit(combat);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
            AssertThat(grid.Visible).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClickingATileSelectsOnlyThatUnitAndShiftClickRemovesIt()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, pos);
            Unit combatA = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, pos + new Vector3(2f, 0f, 0f));
            Unit combatB = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, pos + new Vector3(4f, 0f, 0f));
            SideState side = match.GetSide(SideId.Cyan);

            input.Selection.ReplaceWithUnits(new List<Unit> { worker, combatA, combatB });
            view.Refresh(input.Selection, side, match);

            view.Tiles.Tile(1).Click(shiftHeld: true);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(2);
            AssertThat(new List<Unit>(input.Selection.SelectedUnits).Contains(combatA)).IsFalse();
            AssertThat(view.Tiles.TileCount).IsEqual(2);

            view.Tiles.Tile(1).Click(shiftHeld: false);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(1);
            AssertThat(input.Selection.SelectedUnits[0]).IsSame(combatB);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LargeSelectionsAreCappedWithAPlusNOverflow()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            (MatchController match, HumanPlayerInput input, SelectionPanelView view) = Setup(nav);
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            List<Unit> units = new();
            for (int i = 0; i < 30; i++)
            {
                DefinitionId type = i % 3 == 0 ? UnitIds.Worker : UnitIds.CombatRobot;
                units.Add(match.SpawnUnit(SideId.Cyan, type, pos + new Vector3(i % 6 * 1.5f, 0f, i / 6 * 1.5f)));
            }

            input.Selection.ReplaceWithUnits(units);
            view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

            AssertThat(view.TitleLabel.Text).IsEqual("30 Units");
            AssertThat(view.Tiles.TileCount).IsEqual(UnitTileGrid.MaxTiles);
            AssertThat(UnitTileGrid.MaxTiles).IsEqual(24);
            AssertThat(view.Tiles.IsMoreShown).IsTrue();
            AssertThat(view.Tiles.MoreText).IsEqual("+6");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static (MatchController Match, HumanPlayerInput Input, SelectionPanelView View) Setup(NavSceneRoot nav)
    {
        MatchController match = nav.Arena!.MatchController;
        ArenaHudController hud = nav.Hud!;
        return (match, nav.Arena.PlayerInput, hud.SelectionView);
    }
}
