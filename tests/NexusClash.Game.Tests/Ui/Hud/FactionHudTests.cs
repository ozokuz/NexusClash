using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Spectator;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using Bees = NexusClash.Simulation.Tests.Shared.ShippedCombhold;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Crows = NexusClash.Simulation.Tests.Shared.ShippedBlackquill;
using Elarans = NexusClash.Simulation.Tests.Shared.ShippedElarans;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;
using Kobolds = NexusClash.Simulation.Tests.Shared.ShippedCinderhoard;
using Goblins = NexusClash.Simulation.Tests.Shared.ShippedSnaggletooths;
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

        input.HandleHotkey(GameActions.BuildingMode, addHeld: false, match);
        AssertThat(bar.Cards.Select(card => card.Badge.Key).ToArray()).IsEqual(new[] { "1", "2", "3", "4" });
        input.HandleHotkey(Key.Key4, addHeld: false, match);
        AssertThat(nav.Arena.PlacementController.IsPlacing).IsTrue();
        AssertThat(nav.Arena.PlacementController.ActiveBuildingType == SecondFaction.Workshop).IsTrue();
        nav.Arena.PlacementController.CancelPlacement();

        input.HandleHotkey(Key.Key5, addHeld: false, match);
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
        ProductionBuildingPanelView panel = view.FactoryPanel;

        AssertThat(panel.QueueButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { SecondFaction.Hauler });
        AssertThat(panel.QueueButtons[0].Button.Badge!.Key).IsEqual(ControlBindings.Current.Label(GameActions.QueueWorker));
        AssertThat(panel.RingTooltip()!.Body).IsEqual($"Queue a unit with {ControlBindings.Current.Label(GameActions.QueueWorker)}.");

        AssertThat(input.HandleHotkey(GameActions.QueueCombatUnit, addHeld: false, match)).IsFalse();
        AssertThat(input.HandleHotkey(GameActions.QueueWorker, addHeld: false, match)).IsTrue();
        match.RunTicks(1);
        AssertThat(workshop.ProductionBuilding!.ActiveUnit).IsEqual(SecondFaction.Hauler);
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
    public void AnElaranPlayerSeesOnlyTheirOwnFactionsUnitsAndGoods()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Elarans.Id, SecondFaction.Clankers);
        MatchController match = nav.MatchController;
        StockpileBarView bar = nav.Hud!.StockpileBar;

        AssertThat(match.Config.UnitsOf(SideId.Cyan).Select(unit => unit.DefinitionId).ToArray())
            .IsEqual(new[] { Elarans.Worker, Elarans.Guard, Elarans.Mage, HeroIds.Maren, HeroIds.Ysolde });
        AssertThat(match.Config.UnitsOf(SideId.Orange).Select(unit => unit.DefinitionId).ToArray())
            .IsEqual(new[] { UnitIds.Worker, UnitIds.CombatRobot, HeroIds.Foreman, HeroIds.Bulwark });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray()).IsEqual(new[] { Elarans.Worker, Elarans.Guard, Elarans.Mage });
        var debugMenu = MatchDebugMenu.Instantiate();
        _host!.AddChild(debugMenu);
        debugMenu.Open(match);
        AssertThat(debugMenu.ShownUnits.Select(unit => unit.DefinitionId).ToArray())
            .IsEqual(new[] { Elarans.Worker, Elarans.Guard, Elarans.Mage, HeroIds.Maren, HeroIds.Ysolde });
        AssertThat(bar.IsShown(ShippedGoods.Mana)).IsTrue();
        AssertThat(bar.IsShown(ShippedGoods.Ammo)).IsFalse();
        nav.PlayerInput.ToggleBuildingMode();
        AssertThat(nav.Hud.BuildBar.Cards.Select(card => card.Badge.Key).ToArray()).IsEqual(new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-" });
    }

    [TestCase]
    public void ASnaggletoothPlayerSeesOnlyTheirOwnFactionsContent()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Goblins.Id, Elarans.Id);
        MatchController match = nav.MatchController;
        StockpileBarView bar = nav.Hud!.StockpileBar;

        AssertThat(nav.Hud.BuildBar.Cards.Select(card => card.Type).ToArray()).IsEqual(new[]
        {
            Goblins.WoodStation, Goblins.OreStation, Goblins.CrystalStation, Goblins.Hovel, Goblins.FightPit, Goblins.ScrapWorkshop, Goblins.RocketPost, HeroIds.WalkerShed, HeroIds.BangHut, Goblins.Hq,
        });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray()).IsEqual(new[] { Goblins.Worker, Goblins.Stabber, Goblins.Boomer });
        AssertThat(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Ammo, ShippedGoods.Mana, ShippedGoods.Scrap }.Where(bar.IsShown).ToArray())
            .IsEqual(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Scrap });

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, crystal: 500, scrap: 500));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Goblins.FightPit));
        match.RunTicks(1);
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        nav.Hud.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(nav.Hud.SelectionView.RetrainButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { Goblins.Stabber, Goblins.Boomer });
    }

    [TestCase]
    public void AGorrakaiPlayerSeesOnlyTheirOwnFactionsContent()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Orcs.Id, Elarans.Id);
        MatchController match = nav.MatchController;
        StockpileBarView bar = nav.Hud!.StockpileBar;

        AssertThat(nav.Hud.BuildBar.Cards.Select(card => card.Type).ToArray()).IsEqual(new[]
        {
            Orcs.WoodStation, Orcs.OreStation, Orcs.HideTent, Orcs.FightingRing, Orcs.Forge, Orcs.MootStone, Orcs.BoulderTower, HeroIds.TuskHall, HeroIds.GreatDrum, Orcs.Hq,
        });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray())
            .IsEqual(new[] { Orcs.Worker, Orcs.Cleaver, Orcs.Drummer, Orcs.EliteCleaver, Orcs.EliteDrummer });
        AssertThat(match.Config.Goods.All.Where(bar.IsShown).ToArray()).IsEqual(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Metal, ShippedGoods.Glory });
        AssertThat(nav.Hud.RuleStates.Own.Single().TitleText).IsEqual("No Moot Stone");

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500, glory: 20));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Orcs.FightingRing));
        match.RunTicks(1);
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        AssertThat(ShownJobs(match.GetUnits(SideId.Cyan)[0])).IsEqual(new[] { Orcs.Cleaver, Orcs.Drummer });

        // A Drummer has no weapon, but is picked, trained and drawn like any other fighter.
        Unit drummer = match.SpawnUnit(SideId.Cyan, Orcs.Drummer, match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Orcs.MootStone));
        match.RunTicks(1);
        AssertThat(ShownJobs(drummer)).ContainsExactlyInAnyOrder(Orcs.Worker, Orcs.EliteDrummer);
        AssertThat(drummer.Combat!.State).IsEqual(CombatUnitState.Idle);

        DefinitionId[] ShownJobs(Unit unit)
        {
            selection.SelectSingleUnit(unit);
            nav.Hud!.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
            return [.. nav.Hud.SelectionView.RetrainButtons.Select(button => button.Type)];
        }
    }

    [TestCase]
    public void ACinderhoardPlayerSeesOnlyTheirOwnFactionsContent()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Kobolds.Id, Elarans.Id);
        MatchController match = nav.MatchController;

        AssertThat(nav.Hud!.BuildBar.Cards.Select(card => card.Type).ToArray()).IsEqual(new[]
        {
            Kobolds.WoodStation, Kobolds.OreStation, Kobolds.CrystalStation, Kobolds.WarrenHole, Kobolds.DrillCave, Kobolds.MeltingPit, Kobolds.EmberShrine, Kobolds.EmberSpitter, HeroIds.VolcanoNest, HeroIds.TaxVault, Kobolds.Hq,
        });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray()).IsEqual(new[] { Kobolds.Worker, Kobolds.Spearling, Kobolds.EmberPriest });
        AssertThat(match.Config.Goods.All.Where(nav.Hud.StockpileBar.IsShown).ToArray())
            .IsEqual(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Embers });
        AssertThat(nav.Hud.RuleStates.Own.Single().TitleText).IsEqual("Hoard");

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Kobolds.DrillCave));
        match.RunTicks(1);
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        nav.Hud.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(nav.Hud.SelectionView.RetrainButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { Kobolds.Spearling, Kobolds.EmberPriest });
    }

    [TestCase]
    public void ABlackquillPlayerSeesOnlyTheirOwnFactionsContent()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Crows.Id, SecondFaction.Clankers);
        MatchController match = nav.MatchController;

        AssertThat(nav.Hud!.BuildBar.Cards.Select(card => card.Type).ToArray()).IsEqual(new[]
        {
            Crows.WoodStation, Crows.OreStation, Crows.CrystalStation, Crows.CrowsNest, Crows.BoardingSchool, Crows.Smithy, Crows.FencesStall, Crows.HookTower, HeroIds.WreckedProw, HeroIds.BackRoom, Crows.Hq,
        });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray()).IsEqual(new[] { Crows.Worker, Crows.Pilferer, Crows.Hookblade });
        AssertThat(match.Config.Goods.All.Where(nav.Hud.StockpileBar.IsShown).ToArray())
            .IsEqual(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Shinies });

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500, metal: 50, shinies: 50));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Crows.BoardingSchool));
        match.RunTicks(1);
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        nav.Hud.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(nav.Hud.SelectionView.RetrainButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { Crows.Pilferer, Crows.Hookblade });

        // With what it stole, a Pilferer carries a sack.
        Building robbed = match.GetHq(SideId.Orange)!;
        Unit thief = match.SpawnUnit(SideId.Cyan, Crows.Pilferer, robbed.GlobalPosition + new Vector3(-5f, 0f, 0f));
        match.RunTicks(1);
        AssertThat(thief.IsSackShown).IsFalse();
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [thief.Id], robbed.Id));
        match.RunTicks(6 * TickRate.TicksPerSecond);
        AssertThat(thief.IsSackShown).IsTrue();
    }

    [TestCase]
    public void ACombholdPlayerSeesOnlyTheirOwnFactionsContentAndWhereAGuardIsAtHome()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Bees.Id, SecondFaction.Clankers);
        MatchController match = nav.MatchController;

        AssertThat(nav.Hud!.BuildBar.Cards.Select(card => card.Type).ToArray()).IsEqual(new[]
        {
            Bees.WoodStation, Bees.OreStation, Bees.CrystalStation, Bees.HoneyPress, Bees.HexHive, Bees.RoyalYard, Bees.WaxSmelter, Bees.StingPost, HeroIds.QueenCell, HeroIds.WaxGate, Bees.Hq,
        });
        AssertThat(nav.Hud.IdleFinder.ShownUnits.Select(unit => unit.DefinitionId).ToArray()).IsEqual(new[] { Bees.Worker, Bees.Stinger, Bees.DroneGuard });
        AssertThat(match.Config.Goods.All.Where(nav.Hud.StockpileBar.IsShown).ToArray())
            .IsEqual(new[] { ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Honey });

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500, metal: 50, honey: 50));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Bees.RoyalYard));
        match.RunTicks(1);
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        nav.Hud.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(nav.Hud.SelectionView.RetrainButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { Bees.Stinger, Bees.DroneGuard });

        Unit guard = match.SpawnUnit(SideId.Cyan, Bees.DroneGuard, match.PlayerHq!.GlobalPosition + new Vector3(4f, 0f, 4f));
        match.RunTicks(1);
        selection.SelectSingleUnit(guard);
        nav.Hud.SelectionView.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(nav.Hud.SelectionView.DetailsLabel.Text).Contains("Near its buildings");
    }

    [TestCase]
    public void ARetrainButtonSaysWhenTheJobIsFree()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, Elarans.Id, SecondFaction.Clankers);
        MatchController match = nav.MatchController;
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        SelectionPanelView view = nav.Hud!.SelectionView;
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Elarans.Barracks));
        match.RunTicks(1);

        selection.SelectSingleUnit(match.SpawnUnit(SideId.Cyan, Elarans.Mage, match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f)));
        view.Refresh(selection, match.GetSide(SideId.Cyan), match);
        UnitQueueButton toWorker = view.RetrainButtons.Single();
        AssertThat(toWorker.Type).IsEqual(Elarans.Worker);
        AssertThat(toWorker.IsShownFree).IsTrue();

        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        view.Refresh(selection, match.GetSide(SideId.Cyan), match);
        AssertThat(view.RetrainButtons.Count).IsEqual(2);
        AssertThat(view.RetrainButtons.Any(button => button.IsShownFree)).IsFalse();
    }

    [TestCase]
    public void ASpectatorSeesEachSidesFactionAndItsGoods()
    {
        NavSceneRoot nav = Start(MatchSeats.BotVsBot, SecondFaction.Clankers, SecondFaction.Homesteaders);
        WatchedSideView side = nav.Hud!.WatchedSide;

        side.Toggle(SideId.Cyan);
        AssertThat(side.FactionName).IsEqual("Clankers");
        AssertThat(side.Stockpile.IsShown(ShippedGoods.Ammo)).IsTrue();
        side.Toggle(SideId.Orange);
        AssertThat(side.FactionName).IsEqual("Homesteaders");
        AssertThat(side.Stockpile.IsShown(ShippedGoods.Ammo)).IsFalse();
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
    public void TheAutoRearmIconIsTheGoodTheUnitsWeaponFires()
    {
        NavSceneRoot nav = Start(MatchSeats.HostVsBot, SecondFaction.Clankers, SecondFaction.Clankers, RulesWithManaWell());
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        input.Selection.ReplaceWithUnits(new List<Unit> { SpawnCombatRobot(match), match.GetUnits(SideId.Cyan)[0] });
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
            [TestCatalogs.CopyUnit(UnitIds.CombatRobot, unit => unit.WeaponGood = ShippedGoods.Crystal.Value)]);
    }

    private static Unit SpawnCombatRobot(MatchController match) =>
        match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, match.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 10f));

    private static string NoticeWhenRearmingNowhere(NavSceneRoot nav)
    {
        MatchController match = nav.MatchController;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        input.Selection.SelectSingleUnit(SpawnCombatRobot(match));
        input.HandleHotkey(GameActions.RearmCombatUnits, addHeld: false, match);
        match.RunTicks(1);
        return nav.Hud!.PassingNotice.Message;
    }
}
