using GdUnit4;
using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Spectator;
using NexusClash.Ui.Screens;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Systems.FogOfWar;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Spectator;

/// <summary>
/// The Spectator view of a Host who takes no Seat: Bots play every Side while the Host watches
/// with a fog switcher, a line for every Side, read-only info cards, a north-up camera and Minimap,
/// and a results screen naming the winner.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SpectatorViewTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
    }

    private readonly List<string> _loads = new();

    private static void Click(ArenaHudController hud, int line) => hud.SideLines.Lines[line].EmitSignal(BaseButton.SignalName.Pressed);

    private NavSceneRoot WatchBotVsBot(string? mode = null)
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.BotVsBot };
        SceneRoutes.UseMatchSettings(mode == null ? settings : PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(mode)));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        _loads.Clear();
        SceneRoutes.SceneChanger = _loads.Add;
        return nav;
    }

    [TestCase]
    public void TheCameraStartsOverTheMapCentreFacingNorthAndTheMinimapIsNotTurned()
    {
        NavSceneRoot nav = WatchBotVsBot();
        RtsCameraController camera = nav.Arena!.CameraController;

        AssertThat(nav.MatchController.LocalHq).IsNull();
        AssertThat(camera.FocusPoint.X).IsEqualApprox(0f, 0.01f);
        AssertThat(camera.FocusPoint.Z).IsEqualApprox(0f, 0.01f);
        AssertThat(camera.StartHeadingDegrees).IsEqual(StartHeading.North);
        nav.Hud!.Minimap.RefreshNow(nav.MatchController);
        AssertThat(nav.Hud.Minimap.UpHeadingDegrees).IsEqual(180);
    }

    [TestCase]
    public void InTwoVsTwoTheFogSwitcherAlsoOffersEachTeamsView()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with
        {
            Format = MatchFormat.TwoVsTwo,
            Seats = MatchSeats.Of(SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
        });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        FogOfWarSystem fog = nav.FogOfWar;
        Unit cyanWorker = nav.MatchController.GetUnits(SideId.Cyan)[0];
        Unit orangeWorker = nav.MatchController.GetUnits(SideId.Orange)[0];
        Unit limeWorker = nav.MatchController.GetUnits(SideId.Lime)[0];

        var cyanTeam = FogView.Of(SideId.Cyan, SideId.Orange);
        var limeTeam = FogView.Of(SideId.Lime, SideId.Magenta);
        AssertThat(fog.SpectatorViewChoices).ContainsExactly(
            FogView.FullReveal, cyanTeam, limeTeam,
            FogView.Of(SideId.Cyan), FogView.Of(SideId.Orange), FogView.Of(SideId.Lime), FogView.Of(SideId.Magenta));
        AssertThat(nav.Hud!.SideLines.FogChoiceNames).Contains("Cyan + Orange", "Lime + Magenta");
        AssertThat(nav.Hud.SideLines.Lines.Select(line => line.MarkColour).Distinct().Count()).IsEqual(4);

        fog.ShowSpectatorView(cyanTeam);
        AssertThat(fog.SpectatorView).IsEqual(cyanTeam);
        AssertThat(cyanWorker.IsVisibleToPlayer).IsTrue();
        AssertThat(orangeWorker.IsVisibleToPlayer).IsTrue();
        AssertThat(limeWorker.IsVisibleToPlayer).IsFalse();
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void TheFogSwitcherShowsTheWholeMapOrWhatOneSideSeesWithoutMovingTheCamera()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchController match = nav.MatchController;
        FogOfWarSystem fog = nav.FogOfWar;
        RtsCameraController camera = nav.Arena!.CameraController;
        match.RunTicks(1); // the Teams see from the first tick
        Vector3 cyanHq = match.PlayerHq!.GlobalPosition;
        Unit cyanWorker = match.GetUnits(SideId.Cyan)[0];
        Unit orangeWorker = match.GetUnits(SideId.Orange)[0];

        AssertThat(fog.SpectatorViewChoices).ContainsExactly(FogView.FullReveal, FogView.Of(SideId.Cyan), FogView.Of(SideId.Orange));
        AssertThat(fog.SpectatorView).IsEqual(FogView.FullReveal);
        AssertThat(fog.GetPlayerVisibilityAt(cyanHq)).IsEqual(VisibilityState.Visible);
        AssertThat(cyanWorker.IsVisibleToPlayer).IsTrue();
        AssertThat(orangeWorker.IsVisibleToPlayer).IsTrue();

        Vector3 focus = camera.FocusPoint;
        fog.ShowSpectatorView(FogView.Of(SideId.Orange));
        AssertThat(fog.GetPlayerVisibilityAt(cyanHq)).IsEqual(VisibilityState.Unexplored);
        AssertThat(cyanWorker.IsVisibleToPlayer).IsFalse();
        AssertThat(orangeWorker.IsVisibleToPlayer).IsTrue();

        fog.ShowSpectatorView(FogView.Of(SideId.Cyan));
        AssertThat(fog.GetPlayerVisibilityAt(cyanHq)).IsEqual(VisibilityState.Visible);
        AssertThat(cyanWorker.IsVisibleToPlayer).IsTrue();
        AssertThat(orangeWorker.IsVisibleToPlayer).IsFalse();
        AssertThat(camera.FocusPoint).IsEqual(focus);
    }

    [TestCase]
    public void TheMinimapShowsOnlyWhatTheWatchedSideSeesLikeTheFog()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchController match = nav.MatchController;
        FogOfWarSystem fog = nav.FogOfWar;
        MinimapView minimap = nav.Hud!.Minimap;
        match.RunTicks(1);
        Unit cyanWorker = match.GetUnits(SideId.Cyan)[0];
        Unit orangeWorker = match.GetUnits(SideId.Orange)[0];
        Building cyanHq = match.PlayerHq!;

        fog.ShowSpectatorView(FogView.Of(SideId.Orange));
        minimap.RefreshNow(match);
        AssertThat(minimap.IsEntityVisibleOnMinimap(orangeWorker)).IsTrue();
        AssertThat(minimap.IsEntityVisibleOnMinimap(cyanWorker)).IsFalse();
        AssertThat(minimap.IsEntityVisibleOnMinimap(cyanHq)).IsFalse();

        fog.ShowSpectatorView(FogView.FullReveal);
        minimap.RefreshNow(match);
        AssertThat(minimap.IsEntityVisibleOnMinimap(cyanWorker)).IsTrue();
        AssertThat(minimap.IsEntityVisibleOnMinimap(cyanHq)).IsTrue();
    }

    [TestCase]
    public void TheSpectatorSelectsAnySidesUnitsAndBuildingsButNoInputPathGivesOrders()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionManager selection = input.Selection;
        RtsCameraController camera = nav.Arena!.CameraController;
        Vector2 screen = camera.GetViewport().GetVisibleRect().Size;

        // Box selection takes the Units of whichever Side is in view.
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            camera.CenterOn(match.GetHq(side)!.GlobalPosition);
            input.PerformBoxSelection(Vector2.Zero, screen, addHeld: false);
            AssertThat(selection.SelectedUnits.Count).IsGreater(0);
            foreach (Unit unit in selection.SelectedUnits)
            {
                AssertThat(unit.Side).IsEqual(side);
            }
        }

        // Right-clicking with Orange's Workers selected moves nothing and attacks nothing.
        List<Unit> selected = new(selection.SelectedUnits);
        input.HandleRightClickTarget(nav.Arena.Ground, Vector3.Zero, addHeld: false);
        input.HandleRightClickTarget(match.PlayerHq, match.PlayerHq!.GlobalPosition, addHeld: false);
        foreach (Unit unit in selected)
        {
            AssertThat(unit.Mover!.IsMoving).IsFalse();
        }

        AssertThat(input.IssueMoveOrderForLocalPlayer(selected, Vector3.Zero).AnyAccepted).IsFalse();
        AssertThat(input.IssueAssignWorkerOrderForLocalPlayer(selected, match.OrangeHq!).AnyAccepted).IsFalse();
        AssertThat(input.IssueBuildOrderForLocalPlayer(selected, match.OrangeHq!).AnyAccepted).IsFalse();
        AssertThat(input.IssueDeliverCargoOrderForLocalPlayer(selected, match.OrangeHq!).AnyAccepted).IsFalse();
        AssertThat(input.IssueAttackOrderForLocalPlayer(selected, match.PlayerHq!).AnyAccepted).IsFalse();
        AssertThat(input.IssueRearmOrderForLocalPlayer(selected, null)).IsFalse();

        // A Robot Factory's info card is read-only: no queue controls, and its hotkeys do nothing.
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        Building factory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
        MatchStaging.FinishConstruction(factory);
        selection.SelectSingleBuilding(factory);
        SelectionPanelView card = nav.Hud!.SelectionView;
        AssertThat(card.IsVisible).IsTrue();
        AssertThat(card.FactoryPanel.IsShown).IsFalse();
        card.FactoryPanel.OnQueueClicked(UnitIds.Worker);
        AssertThat(input.HandleHotkey(GameActions.QueueWorker, addHeld: false, match)).IsFalse();
        AssertThat(factory.ProductionBuilding!.WaitingCount).IsEqual(0);
        AssertThat(factory.ProductionBuilding.HasActiveBuild).IsFalse();
    }

    [TestCase]
    public void EachSideHasOneLineAndAClickOpensTheDetailsOfThatSide()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchController match = nav.MatchController;
        ArenaHudController hud = nav.Hud!;
        WatchedSideView details = hud.WatchedSide;
        match.SetGoods(SideId.Orange, ShippedGoods.Of(7, 8, 9, 10, 11));
        UiTestHelper.PlacePlayerBuilding(match, BuildingIds.WoodStation);
        match.RunTicks(1);
        hud.SideLines.Refresh();

        AssertThat(hud.StockpileBar.Panel.IsVisibleInTree()).IsFalse();
        AssertThat(hud.BuildBar.Panel.IsVisibleInTree()).IsFalse();
        AssertThat(hud.SideLines.IsShown).IsTrue();
        AssertThat(hud.SideLines.Lines.Select(line => line.SideName)).ContainsExactly("Cyan", "Orange");
        AssertThat(details.Panel.IsVisibleInTree()).IsFalse();
        string units = $"{match.GetSide(SideId.Orange).UsedUnitCap}/{match.Config.DefaultFaction.UnitCap}";
        AssertThat(hud.SideLines.Lines[1].NumberText).IsEqual(units);

        Click(hud, 1);
        AssertThat(details.Panel.IsVisibleInTree()).IsTrue();
        AssertThat(details.Side).IsEqual(SideId.Orange);
        AssertThat(details.Stockpile.AmountText(ShippedGoods.Wood)).IsEqual("7");
        AssertThat(details.Stockpile.AmountText(ShippedGoods.Ammo)).IsEqual("11");
        AssertThat(details.Stockpile.UnitCapText).IsEqual(units);
        AssertThat(details.BuildingCountText).IsEqual("1 building");

        // Another line switches it, and the same one closes it.
        Click(hud, 0);
        AssertThat(details.Side).IsEqual(SideId.Cyan);
        AssertThat(details.BuildingCountText).IsEqual("2 buildings");
        Click(hud, 0);
        AssertThat(details.Panel.IsVisibleInTree()).IsFalse();
    }

    /// <summary>No Format has as many Sides yet.</summary>
    [TestCase]
    public async Task EightSidesHaveALineEachClearOfTheMinimap()
    {
        NavSceneRoot nav = WatchBotVsBot();
        SideLinesView lines = nav.Hud!.SideLines;
        lines.Show("Worth", [.. Enumerable.Range(0, 8).Select(i => new SideStanding((SideId)i, $"Side {i}", Colors.White, $"{i}000", IsDefeated: false))]);
        lines.SetProcess(false);
        SceneTree tree = nav.GetTree();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        AssertThat(lines.Lines.Select(line => line.SideName)).ContainsExactly(Enumerable.Range(0, 8).Select(i => $"Side {i}"));
        AssertThat(lines.Lines.All(line => line.IsVisibleInTree() && lines.Panel.GetGlobalRect().Encloses(line.GetGlobalRect()))).IsTrue();
        AssertThat(lines.Panel.GetGlobalRect().Intersects(nav.Hud.Minimap.GetGlobalRect())).IsFalse();
    }

    [TestCase]
    public void EverythingElseStartsClosedAndIsRememberedApartFromPlaying()
    {
        using System.IDisposable settings = UiTestHelper.UseIsolatedSettings("user://test_settings_watching_286.cfg");
        NavSceneRoot nav = WatchBotVsBot("short_economy");
        HudPanels panels = nav.Hud!.Panels;
        AssertThat(HudPanelTable.All.Where(panels.IsOpen)).IsEmpty();

        panels.Open(HudPanelTable.Market);
        nav.Hud.SideLines.MinimiseButton.InvokeClick();
        AssertThat(nav.Hud.SideLines.Lines.All(line => line.GetNode<Control>("Line/Name").Visible)).IsFalse();

        panels.UseLayout("short_economy", isWatching: false);
        AssertThat(HudPanelTable.All.Where(panels.IsOpen)).ContainsExactly(HudPanelTable.SmallMarket);
        panels.UseLayout("short_economy", isWatching: true);
        AssertThat(HudPanelTable.All.Where(panels.IsOpen)).ContainsExactly(HudPanelTable.Market);
        AssertThat(nav.Hud.SideLines.Lines.Any(line => line.GetNode<Control>("Line/Name").Visible)).IsFalse();
    }

    [TestCase]
    public void TheFogSwitcherListsFullRevealAndEverySide()
    {
        NavSceneRoot nav = WatchBotVsBot();
        SideLinesView panel = nav.Hud!.SideLines;

        AssertThat(panel.FogChoiceNames).ContainsExactly("Full reveal", "Cyan", "Orange");
        panel.SelectFogChoice(2);
        AssertThat(nav.FogOfWar.SpectatorView).IsEqual(FogView.Of(SideId.Orange));
        panel.SelectFogChoice(0);
        AssertThat(nav.FogOfWar.SpectatorView).IsEqual(FogView.FullReveal);
    }

    [TestCase]
    public void APlayerWithASeatSeesTheirOwnSideHudAndNoLinesOfTheSides()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;

        AssertThat(nav.FogOfWar.SpectatorView).IsNull();
        AssertThat(nav.Hud!.SideLines.IsShown).IsFalse();
        AssertThat(nav.Hud.StockpileBar.Panel.IsVisibleInTree()).IsTrue();
        AssertThat(nav.Hud.BuildBar.Panel.IsVisibleInTree()).IsTrue();
    }

    [TestCase]
    public void WhenAnHqFallsTheSpectatorSeesWhichSideWon()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchController match = nav.MatchController;
        MatchFlowController flow = nav.MatchFlow!;

        // No Side is the Spectator's own, so no HQ-under-attack alert.
        MatchStaging.Damage(match.PlayerHq!, 10);
        AssertThat(nav.Hud!.HqAlertPanel.Visible).IsFalse();

        MatchStaging.Destroy(match.OrangeHq!);

        AssertThat(match.Result).IsEqual(MatchResult.Spectated);
        AssertThat(match.WinningSide).IsEqual(SideId.Cyan);
        AssertThat(flow.IsVictoryScreenVisible).IsTrue();
        AssertThat(flow.VictoryHeading!.Text).IsEqual("Cyan wins");
        AssertThat(flow.VictoryReasonText!.Text).IsEqual("HQ destroyed");
        AssertThat(flow.VictorySummaryText!.Text).NotContains("Units");
        AssertThat(flow.VictoryRestartButton!.Visible).IsTrue();
        AssertThat(flow.VictoryQuitToTitleButton!.Visible).IsTrue();
    }

    [TestCase]
    public void TheSpectatorCanLeaveAtAnyTimeAndHasNoSideToSurrender()
    {
        NavSceneRoot nav = WatchBotVsBot();
        MatchFlowController flow = nav.MatchFlow!;

        flow.PauseMatch();
        AssertThat(flow.PauseSurrenderButton!.Visible).IsFalse();
        flow.SurrenderMatch();
        AssertThat(nav.MatchController.HasMatchEnded).IsFalse();

        flow.PauseQuitButton!.InvokeClick();
        flow.ConfirmActionButton!.InvokeClick();
        AssertThat(_loads).ContainsExactly(new[] { SceneRoutes.TitleSceneName });
        AssertThat(nav.MatchController.HasMatchEnded).IsFalse();
    }
}
