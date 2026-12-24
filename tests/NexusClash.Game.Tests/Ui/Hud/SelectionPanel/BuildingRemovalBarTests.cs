using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>The Info card's Deconstruct and Demolish buttons for the player's own buildings.</summary>
[TestSuite]
public sealed class BuildingRemovalBarTests
{
    private static int TicksFor(float seconds) => Mathf.CeilToInt(seconds * TickRate.TicksPerSecond);

    [TestCase]
    [RequireGodotRuntime]
    public void DeconstructCanBeStartedAndCancelledAndIsRefusedAtTheCursorUnderAttack()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController hud = nav.Hud!;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);
            match.SetGoods(side.Side, new GoodAmounts(500, 500));
            SelectionPanelView view = hud.SelectionView;
            BuildingRemovalBar bar = view.RemovalBar;
            Building factory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.MetalFactory);
            MatchStaging.FinishConstruction(factory);

            input.Selection.SelectSingleBuilding(factory);
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.IsShown).IsTrue();
            AssertThat(bar.DeconstructButton.Text).IsEqual("Deconstruct");
            AssertThat(bar.DemolishButton.Visible).IsTrue();

            MatchStaging.Damage(factory, 10);
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.DeconstructButton.Text).IsEqual("Deconstruct (5 s)");
            AssertThat(bar.DemolishButton.Text).IsEqual("Demolish (5 s)");
            AssertThat(bar.IsGreyedOut).IsTrue();
            bar.DeconstructButton.InvokeClick();
            AssertThat(factory.IsDeconstructing).IsFalse();
            AssertThat(hud.CursorMessage.IsVisible).IsTrue();
            AssertThat(hud.CursorMessage.Message).StartsWith("Under attack");

            match.RunTicks(TicksFor(5.1f));
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.IsGreyedOut).IsFalse();
            bar.DeconstructButton.InvokeClick();
            match.RunTicks(1);
            AssertThat(factory.IsDeconstructing).IsTrue();
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.DeconstructButton.Text).IsEqual("Cancel Deconstruct");
            AssertThat(bar.StatusText).StartsWith("Deconstructing");

            bar.DeconstructButton.InvokeClick();
            match.RunTicks(1);
            AssertThat(factory.IsDeconstructing).IsFalse();
            AssertThat(factory.IsOperational).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DemolishNeedsAConfirmingSecondPressAndTheHqOffersNoDemolish()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController hud = nav.Hud!;
            HumanPlayerInput input = nav.Arena.PlayerInput;
            SideState side = match.GetSide(SideId.Cyan);
            match.SetGoods(side.Side, new GoodAmounts(500, 500));
            SelectionPanelView view = hud.SelectionView;
            BuildingRemovalBar bar = view.RemovalBar;
            Building turret = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.Turret);

            input.Selection.SelectSingleBuilding(turret);
            view.Refresh(input.Selection, side, match);
            bar.DemolishButton.InvokeClick();
            AssertThat(turret.IsAlive).IsTrue();
            AssertThat(bar.DemolishButton.Text).IsEqual("Confirm Demolish");
            bar.DemolishButton.InvokeClick();
            match.RunTicks(1);
            AssertThat(turret.IsAlive).IsFalse();

            input.Selection.SelectSingleBuilding(match.PlayerHq);
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.IsShown).IsTrue();
            AssertThat(bar.DemolishButton.Visible).IsFalse();
            bar.DeconstructButton.InvokeClick();
            AssertThat(match.PlayerHq!.IsDeconstructing).IsFalse();
            AssertThat(hud.CursorMessage.Message).IsEqual(BuildingRemovalService.HqNeedsAnotherHqReason);

            input.Selection.SelectSingleBuilding(match.OrangeHq);
            view.Refresh(input.Selection, side, match);
            AssertThat(bar.IsShown).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
