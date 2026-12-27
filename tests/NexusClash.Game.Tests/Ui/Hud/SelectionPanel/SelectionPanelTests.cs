using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>
/// GdUnit4 port of Unity's SelectionPanelVerifier: HP / Cargo / Magazine bars,
/// multi-selection groups, other buildings, and the Conveyor Production building panel
/// (fixed height, slots, Waiting state, Pause [P]).
/// </summary>
[TestSuite]
public sealed class SelectionPanelTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void UnitBarsMultiSelectionGroupsAndBuildingsDisplayCorrectly()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController? hud = nav.Hud;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);
            SelectionPanelView view = hud!.SelectionView;
            ProductionBuildingPanelView factoryView = view.FactoryPanel;

            // Worker
            Vector3 pos = match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f);
            Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, pos);
            input.Selection.SelectSingleUnit(worker);
            view.Refresh(input.Selection, side, match);
            AssertThat(view.IsVisible).IsTrue();
            AssertThat(view.TitleLabel.Text).IsEqual("Worker");
            AssertThat(view.HpBar.Visible).IsTrue();
            AssertThat(view.HpBar.ValueText).IsEqual($"{worker.CurrentHp}/{worker.MaxHp}");
            AssertThat(view.CargoBar.Visible).IsTrue();
            AssertThat(view.CargoBar.ValueText).StartsWith("Cargo 0/");
            AssertThat(view.MagazineBar.Visible).IsFalse();
            AssertThat(factoryView.IsShown).IsFalse();

            // Combat robot
            Unit combat = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, pos + new Vector3(2f, 0f, 0f));
            input.Selection.SelectSingleUnit(combat);
            view.Refresh(input.Selection, side, match);
            AssertThat(view.TitleLabel.Text).IsEqual("Combat robot");
            AssertThat(view.MagazineBar.Visible).IsTrue();
            AssertThat(view.MagazineBar.Icon.Texture).IsEqual(UiIcons.Good(ShippedGoods.Ammo));
            AssertThat(view.CargoBar.Visible).IsFalse();

            MatchStaging.SetAmmo(combat, 3);
            view.Refresh(input.Selection, side, match);
            AssertThat(view.MagazineBar.ValueText).IsEqual($"Magazine 3/{combat.MagazineCapacity}");

            // Multi-selection groups
            Unit combat2 = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, pos + new Vector3(4f, 0f, 0f));
            input.Selection.ReplaceWithUnits(new List<Unit> { worker, combat, combat2 });
            view.Refresh(input.Selection, side, match);
            AssertThat(view.TitleLabel.Text).IsEqual("3 Units");
            AssertThat(view.IsGroupsShown).IsTrue();
            AssertThat(view.GroupCountText(UnitIds.Worker)).IsEqual("×1");
            AssertThat(view.GroupCountText(UnitIds.CombatRobot)).IsEqual("×2");

            view.GroupButton(UnitIds.CombatRobot).InvokeClick();
            match.RunTicks(1);
            AssertThat(input.Selection.SelectedUnits.Count).IsEqual(2);
            AssertThat(input.Selection.SelectedUnits[0].Type).IsEqual(UnitIds.CombatRobot);

            // HQ
            input.Selection.SelectSingleBuilding(match.PlayerHq);
            view.Refresh(input.Selection, side, match);
            AssertThat(view.HpBar.ValueText).IsEqual($"{match.PlayerHq.CurrentHp}/{match.PlayerHq.MaxHp}");
            AssertThat(factoryView.IsShown).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProductionBuildingConveyorShowsStatusSlotsWaitingAndPause()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController? hud = nav.Hud;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);
            SelectionPanelView view = hud!.SelectionView;
            ProductionBuildingPanelView factoryView = view.FactoryPanel;

            match.AddGoods(side.Side, ShippedGoods.Wood, 500);
            match.AddGoods(side.Side, ShippedGoods.Ore, 500);
            Building building = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
            MatchStaging.FinishConstruction(building);
            ProductionBuilding? factory = building.ProductionBuilding;
            match.TrySpendGoods(side.Side, ShippedGoods.Of(0, 0, match.GoodsOf(side.Side).Crystal, match.GoodsOf(side.Side).Metal, 0));

            input.Selection.SelectSingleBuilding(building);
            view.Refresh(input.Selection, side, match);

            AssertThat(factoryView.IsShown).IsTrue();
            AssertThat(factoryView.IsChipShown).IsTrue();
            AssertThat(factoryView.ChipText).IsEqual("IDLE");
            AssertThat(factoryView.RingCenterText).IsEqual("idle");
            AssertThat(factoryView.ProductionPauseButton!.Badge!.Key).IsEqual("P");
            AssertThat(factoryView.QueueButton(UnitIds.Worker).Button.Badge!.Key).IsEqual(ControlBindings.Current.Label(GameActions.QueueWorker));
            AssertThat(factoryView.QueueButton(UnitIds.CombatRobot).Button.Badge!.Key).IsEqual(ControlBindings.Current.Label(GameActions.QueueCombatUnit));

            // Queue blocked unit -> Waiting + amber ring + note
            factoryView.QueueButton(UnitIds.CombatRobot).Button.InvokeClick();
            match.RunTicks(1);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory!.HasActiveBuild).IsFalse();
            AssertThat(factory.WaitingCount).IsEqual(1);
            AssertThat(factoryView.Status).IsEqual(FactoryStatus.Waiting);
            AssertThat(factoryView.ChipText).IsEqual("WAITING");
            AssertThat(factoryView.RingColor).IsEqual(UiTheme.Amber);
            AssertThat(factoryView.RingProgress).IsEqualApprox(1f, 0.01f);
            AssertThat(factoryView.NoteLabel.Text).IsEqual("Waiting for 4 Crystal and 8 Metal");
            AssertThat(factoryView.IsSlotFull(0)).IsTrue();
            AssertThat(factoryView.SlotIcon(0).Texture).IsEqual(UiIcons.Unit(match.Config.Units.Find(UnitIds.CombatRobot)));

            // Goods arrive -> Producing + teal ring
            match.AddGoods(side.Side, ShippedGoods.Metal, 400);
            match.AddGoods(side.Side, ShippedGoods.Crystal, 400);
            TestTicks.RunSeconds(match, 0.1f);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory.HasActiveBuild).IsTrue();
            AssertThat(factoryView.Status).IsEqual(FactoryStatus.Producing);
            AssertThat(factoryView.ChipText).IsEqual("PRODUCING");
            AssertThat(factoryView.RingColor).IsEqual(UiTheme.AccentTeal);
            AssertThat(factoryView.RingUnitIcon.Visible).IsTrue();

            // Queue 10 waiting -> last slot shows +6
            for (int n = 1; n <= 10; n++)
            {
                factoryView.QueueButton(n % 2 == 0 ? UnitIds.CombatRobot : UnitIds.Worker).Button.InvokeClick();
            }
            match.RunTicks(1);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory.WaitingCount).IsEqual(10);
            AssertThat(factoryView.SlotMoreText(4)).IsEqual("+6");
            AssertThat(factoryView.SlotTooltip(4)!.Title).IsEqual("6 more queued");

            // Clicking slot 1 removes entry without touching Stockpile
            GoodAmounts before = match.GoodsOf(side.Side);
            factoryView.Slot(1).InvokeClick();
            match.RunTicks(1);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory.WaitingCount).IsEqual(9);
            AssertThat(match.GoodsOf(side.Side).Equals(before)).IsTrue();

            // Pause button pauses and resumes
            factoryView.ProductionPauseButton.InvokeClick();
            match.RunTicks(1);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory.IsPaused).IsTrue();
            AssertThat(factoryView.ChipText).IsEqual("PAUSED");
            AssertThat(factoryView.ProductionPauseButton.Text).IsEqual("Resume");
            AssertThat(factoryView.ProductionPauseIcon.Texture).IsEqual(UiIcons.Get(UiIcon.Play));

            factoryView.ProductionPauseButton.InvokeClick();
            match.RunTicks(1);
            view.Refresh(input.Selection, side, match);
            AssertThat(factory.IsPaused).IsFalse();
            AssertThat(factoryView.ProductionPauseButton.Text).IsEqual("Pause");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
