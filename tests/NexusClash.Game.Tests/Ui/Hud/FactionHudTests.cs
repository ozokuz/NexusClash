using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Spectator;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>
/// The HUD follows the Faction the player's Side plays: the Build bar, production panel, their hotkeys,
/// the Stockpile bar and the Rearm texts and icon; a Spectator sees which Faction each Side plays.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FactionHudTests
{
    private Node3D? _host;
    private IDisposable? _secondFaction;

    [BeforeTest]
    public void SetUp() => _secondFaction = SecondFaction.Install();

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
        _secondFaction?.Dispose();
    }

    private NavSceneRoot Start(MatchSeats seats, DefinitionId cyan, DefinitionId orange, MatchRulesResource? rules = null)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = seats, Factions = [cyan, orange] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created, rules);
        _host = created;
        SceneRoutes.SceneChanger = _ => { };
        return nav;
    }

    private NavSceneRoot StartAsHomesteaders() => Start(MatchSeats.HostVsBot, SecondFaction.Homesteaders, SecondFaction.Clankers);

    [TestCase]
    public void TheBuildBarAndItsKeysHoldOnlyWhatTheFactionBuilds()
    {
        NavSceneRoot nav = StartAsHomesteaders();
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        BuildBarView bar = nav.Hud!.BuildBar;

        AssertThat(bar.Cards.Select(card => card.Type).ToArray()).IsEqual(SecondFaction.Buildings);
        AssertThat(bar.Cards.Select(card => card.Badge.Key).ToArray()).IsEqual(new[] { "1", "2", "3", "4" });

        input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
        input.HandleHotkey(Key.Key4, shiftHeld: false, match);
        AssertThat(nav.Arena.PlacementController.IsPlacing).IsTrue();
        AssertThat(nav.Arena.PlacementController.ActiveBuildingType == SecondFaction.Workshop).IsTrue();
        nav.Arena.PlacementController.CancelPlacement();

        input.HandleHotkey(ControlBindings.BuildMenu, shiftHeld: false, match);
        input.HandleHotkey(Key.Key5, shiftHeld: false, match);
        AssertThat(nav.Arena.PlacementController.IsPlacing).IsFalse();
    }

    [TestCase]
    public void TheProductionPanelAndItsKeysHoldOnlyWhatTheFactoryMakes()
    {
        NavSceneRoot nav = StartAsHomesteaders();
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        SelectionPanelView view = nav.Hud!.SelectionView;
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        Building workshop = UiTestHelper.PlacePlayerBuilding(match, SecondFaction.Workshop);
        MatchStaging.FinishConstruction(workshop);
        input.Selection.SelectSingleBuilding(workshop);
        view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);
        RobotFactoryPanelView panel = view.FactoryPanel;

        AssertThat(panel.QueueButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { SecondFaction.Hauler });
        AssertThat(panel.QueueButtons[0].Button.Badge!.Key).IsEqual("Z");
        AssertThat(panel.RingTooltip()!.Body).IsEqual("Queue a robot with Z.");

        AssertThat(input.HandleHotkey(Key.X, shiftHeld: false, match)).IsFalse();
        AssertThat(input.HandleHotkey(Key.Z, shiftHeld: false, match)).IsTrue();
        match.RunTicks(1);
        AssertThat(workshop.RobotFactory!.ActiveRobot).IsEqual(SecondFaction.Hauler);
    }

    [TestCase]
    public void TheStockpileBarShowsOnlyTheGoodsTheFactionUses()
    {
        StockpileBarView bar = StartAsHomesteaders().Hud!.StockpileBar;

        AssertThat(bar.IsShown(ShippedGoods.Wood)).IsTrue();
        AssertThat(bar.IsShown(ShippedGoods.Ore)).IsTrue();
        AssertThat(bar.IsShown(ShippedGoods.Metal)).IsTrue();
        AssertThat(bar.IsShown(ShippedGoods.Crystal)).IsFalse();
        AssertThat(bar.IsShown(ShippedGoods.Ammo)).IsFalse();
    }

    [TestCase]
    public void ASpectatorSeesEachSidesFactionAndItsGoods()
    {
        NavSceneRoot nav = Start(MatchSeats.BotVsBot, SecondFaction.Clankers, SecondFaction.Homesteaders);
        IReadOnlyList<SpectatorSideRow> rows = nav.Hud!.SpectatorPanel.SideRows;

        AssertThat(rows[0].FactionName).IsEqual("Clankers");
        AssertThat(rows[1].FactionName).IsEqual("Homesteaders");
        AssertThat(rows[0].Stockpile.IsShown(ShippedGoods.Ammo)).IsTrue();
        AssertThat(rows[1].Stockpile.IsShown(ShippedGoods.Ammo)).IsFalse();
    }

    [TestCase]
    public void RearmTextsNameTheFactionsOwnBuildingForTheWeaponsGood()
    {
        AssertThat(NoticeWhenRearmingNowhere(Start(MatchSeats.HostVsBot, SecondFaction.Clankers, SecondFaction.Clankers, RulesWithManaWell())))
            .IsEqual("No reachable Mana Well");
    }

    [TestCase]
    public void AFactionWithNoRearmBuildingForTheWeaponGetsANeutralText()
    {
        AssertThat(NoticeWhenRearmingNowhere(StartAsHomesteaders())).IsEqual("No reachable building to Rearm at");
    }

    [TestCase]
    public void TheAutoRearmIconIsTheGoodTheRobotsWeaponFires()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, SecondFaction.Clankers, SecondFaction.Clankers, RulesWithManaWell());
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        input.Selection.ReplaceWithRobots(new List<Robot> { SpawnCombatRobot(match), match.GetRobots(SideId.Cyan)[0] });
        SelectionPanelView view = nav.Hud!.SelectionView;
        view.Refresh(input.Selection, match.GetSide(SideId.Cyan), match);

        AssertThat(view.Tiles.Tile(1).AutoRearmIndicator.Texture).IsEqual(UiIcons.Good(ShippedGoods.Crystal));
    }

    /// <summary>The shipped rules, without the second Faction, with a Combat robot that fires Crystal and Rearms at the Munitions Factory, named Mana Well.</summary>
    private MatchRulesResource RulesWithManaWell()
    {
        _secondFaction!.Dispose();
        return TestCatalogs.RulesWithChanged(
            [TestCatalogs.CopyBuilding(BuildingIds.MunitionsFactory, building =>
            {
                building.DisplayName = "Mana Well";
                building.RearmGood = ShippedGoods.Crystal.Value;
            })],
            [TestCatalogs.CopyRobot(RobotIds.CombatRobot, robot => robot.WeaponGood = ShippedGoods.Crystal.Value)]);
    }

    private static Robot SpawnCombatRobot(MatchController match) =>
        match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f));

    private static string NoticeWhenRearmingNowhere(NavSceneRoot nav)
    {
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        input.Selection.SelectSingleRobot(SpawnCombatRobot(match));
        input.HandleHotkey(ControlBindings.RearmCombatRobots, shiftHeld: false, match);
        match.RunTicks(1);
        return nav.Hud!.Notice.Message;
    }
}
