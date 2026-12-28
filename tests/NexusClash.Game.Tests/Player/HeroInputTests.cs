using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player selects their Hero, uses its abilities by key and by button, and heals and revives it at its building.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HeroInputTests
{
    private Node3D? _host;
    private OpenCountry? _country;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp() => _country = new OpenCountry();

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _country?.Dispose();
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void TheKeySelectsTheHeroOrAddsItAndADoubleTapCentersTheCamera()
    {
        (Unit hero, _) = Start("clankers", HeroIds.SwitchRoom);
        MoveTo(hero, new Vector3(9f, 0f, 6f));
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        _input.Selection.SelectSingleUnit(worker);

        Press(GameActions.SelectHero, shift: true);
        AssertThat(_input.Selection.SelectedUnits.ToArray()).ContainsExactlyInAnyOrder(worker, hero);

        Vector3 before = _nav.Arena!.CameraController.GlobalPosition;
        Press(GameActions.SelectHero);
        AssertThat(_input.Selection.SelectedUnits.Single()).IsSame(hero);
        AssertThat(_nav.Arena.CameraController.GlobalPosition).IsEqual(before);
        Press(GameActions.SelectHero);
        AssertThat(_nav.Arena.CameraController.GlobalPosition).IsNotEqual(before);
    }

    [TestCase]
    public void TheHeroIsNeitherPickedByTheCombatUnitKeyNorListedAsIdle()
    {
        Start("clankers", HeroIds.SwitchRoom);
        Unit robot = _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, _match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));
        _match.RunTicks(1);

        Press(GameActions.SelectCombatUnits);

        AssertThat(_input.Selection.SelectedUnits.Single()).IsSame(robot);
        AssertThat(_nav.Hud!.IdleFinder.ShownUnits.Any(unit => unit.IsHero)).IsFalse();
        List<Unit> idle = [];
        IdleUnits.Collect(_match, SideId.Cyan, null, idle);
        AssertThat(idle.Any(unit => unit.Definition!.IsHero)).IsFalse();
        AssertThat(idle.Count).IsGreater(0);
    }

    [TestCase]
    public void HWithoutALiveHeroSaysWhenItCanComeBack()
    {
        (Unit hero, _) = Start("clankers", HeroIds.SwitchRoom);
        Kill(hero);

        Press(GameActions.SelectHero);

        AssertThat(_refusals.Single()).Contains("Your Hero can come back in ");
    }

    [TestCase]
    public void ZCastsAnAbilityThatNeedsNoTargetAndItsButtonCountsDown()
    {
        (Unit hero, _) = Start("clankers", HeroIds.SwitchRoom);
        SelectHero(hero);
        AssertThat(_panel.AbilityButtons.Count).IsEqual(5);
        AssertThat(_panel.AbilityButtons.All(button => button.IconTexture != null)).IsTrue();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEmpty();
        AssertThat(ButtonOf(AbilitySlot.CombatPassive).Button.Interactable).IsFalse();

        Press(GameActions.HeroFirstCombat);
        _match.RunTicks(1);
        Refresh();

        AssertThat(_input.AimedAbility).IsNull();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEqual("30");
        Press(GameActions.HeroFirstCombat);
        AssertThat(_refusals.Single()).IsEqual("Overclock is ready in 30 s");
    }

    [TestCase]
    public void XAimsAnAbilityThatNeedsAPointAndAClickInRangeCastsIt()
    {
        (Unit hero, _) = Start("clankers", HeroIds.SwitchRoom);
        MoveTo(hero, new Vector3(9f, 0f, 6f));
        SelectHero(hero);

        Press(GameActions.HeroSecondCombat);
        Refresh();
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.SecondCombat);
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).IsLit).IsTrue();

        _input.ConfirmAim(null, hero.GlobalPosition + new Vector3(30f, 0f, 0f), Vector2.Zero);
        AssertThat(_refusals.Single()).IsEqual("Out of range");
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.SecondCombat);

        _input.ConfirmAim(null, hero.GlobalPosition + new Vector3(3f, 0f, 3f), Vector2.Zero);
        AssertThat(_input.AimedAbility).IsNull();
        _match.RunTicks(2);
        AssertThat(_match.GetBuildings(SideId.Cyan).Any(building => building.Type == HeroIds.FieldTurret)).IsTrue();
        AssertThat(_refusals.Count).IsEqual(1);
    }

    [TestCase]
    public void CAimsAtAFriendlyBuildingOnly()
    {
        (Unit hero, Building home) = Start("clankers", HeroIds.BlastDock);
        MoveTo(hero, home.GlobalPosition - _match.PlayerHq!.GlobalPosition + new Vector3(4f, 0f, 0f));
        SelectHero(hero);

        Press(GameActions.HeroSupport);
        _input.ConfirmAim(null, Vector3.Zero, Vector2.Zero);
        _input.ConfirmAim(_match.OrangeHq, Vector3.Zero, Vector2.Zero);
        AssertThat(_refusals.ToArray()).IsEqual(new[] { "Pick a friendly building", "Pick a friendly building" });

        _input.ConfirmAim(home, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(home.ConditionIcon!.Visible).IsTrue();
        AssertThat(_input.AimedAbility).IsNull();
    }

    [TestCase]
    public void ARightClickPutsTheAimBackWithoutCastingOrMovingAndTheMenuLeavesIt()
    {
        (Unit hero, _) = Start("clankers", HeroIds.SwitchRoom);
        SelectHero(hero);

        Press(GameActions.HeroSecondCombat);
        _nav.MatchFlow!.HandleEscapePressed();
        AssertThat(_nav.MatchFlow.IsPaused).IsTrue();
        _input._Process(0.0);
        _nav.MatchFlow.HandleEscapePressed();
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.SecondCombat);

        _input._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = new Vector2(400f, 300f) });
        AssertThat(_input.AimedAbility).IsNull();

        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetUnit(hero.Id).Queue.Count).IsEqual(0);
        Refresh();
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText).IsEmpty();
    }

    [TestCase]
    public void AnAbilityButtonDoesWhatItsKeyDoes()
    {
        (Unit hero, _) = Start("clankers", HeroIds.BlastDock);
        SelectHero(hero);

        ButtonOf(AbilitySlot.FirstCombat).Button.InvokeClick();
        _match.RunTicks(2);
        Refresh();

        AssertThat(hero.IsWallShown).IsTrue();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).IsLit).IsTrue();
        ButtonOf(AbilitySlot.FirstCombat).Button.InvokeClick();
        _match.RunTicks(2);
        AssertThat(hero.IsWallShown).IsFalse();
    }

    [TestCase]
    public void AKeyTheFactorySharesWithAnAbilityWorksTheFactoryWithoutTheHeroSelected()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_shared_key_244.cfg");
        AssertThat(ControlBindings.Current.Set(GameActions.QueueWorker, GameActions.HeroFirstCombat.Defaults)).IsEqual(BindOutcome.Bound);
        Start("clankers", HeroIds.SwitchRoom);
        Building factory = Place(BuildingIds.RobotFactory);
        _input.Selection.SelectSingleBuilding(factory);

        Press(GameActions.HeroFirstCombat);
        _match.RunTicks(1);

        AssertThat(factory.ShownDetail!.ProductionBuilding!.Active).IsEqual(UnitIds.Worker);
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void AHurtHeroGoesInsideOnARightClickAndTheExitButtonLetsItOut()
    {
        (Unit hero, Building home) = Start("clankers", HeroIds.SwitchRoom);
        MoveTo(hero, home.GlobalPosition - _match.PlayerHq!.GlobalPosition + new Vector3(4f, 0f, 0f));
        SelectHero(hero);
        AssertThat(_input.CrewHintFor(home)).IsEmpty();
        MatchStaging.Damage(hero, 200);
        _match.RunTicks(1);
        AssertThat(_input.CrewHintFor(home)).IsEqual("Right-click to heal Foreman-01 inside The Switch Room");

        _input.HandleRightClickTarget(home, home.GlobalPosition, addHeld: false);
        AssertThat(RunUntil(() => home.ShownDetail?.Interior?.Units.Count == 1)).IsTrue();
        Press(GameActions.SelectHero);
        AssertThat(_input.Selection.SelectedBuilding).IsSame(home);
        Refresh();
        AssertThat(_panel.HeroHomeText).IsEqual("Foreman-01 is healing inside");
        AssertThat(_panel.HeroHomeHpBar.Visible).IsTrue();
        AssertThat(_panel.ReviveButton.Visible).IsFalse();

        _panel.ExitHeroButton.InvokeClick();
        _match.RunTicks(2);
        Refresh();
        AssertThat(_panel.HeroHomeText).IsEqual("Foreman-01 is out on the Map");
        AssertThat(_panel.ExitHeroButton.Visible).IsFalse();
    }

    [TestCase]
    public void ReviveNowShowsACostThatFallsAndBringsTheHeroBack()
    {
        (Unit hero, Building home) = Start("clankers", HeroIds.SwitchRoom);
        Kill(hero);
        _input.Selection.SelectSingleBuilding(home);
        Refresh();
        AssertThat(_panel.HeroHomeText).IsEqual("Foreman-01 comes back in 60 s");
        AssertThat(_panel.ReviveCostRow.AmountText(ShippedGoods.Metal)).IsEqual("16");
        AssertThat(_panel.ReviveCostRow.AmountText(ShippedGoods.Crystal)).IsEqual("8");

        _match.RunTicks(30 * TickRate.TicksPerSecond);
        Refresh();
        AssertThat(_panel.ReviveCostRow.AmountText(ShippedGoods.Metal)).IsEqual("8");
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 0, 0));
        _match.RunTicks(1);
        Refresh();
        AssertThat(_panel.ReviveButton.Interactable).IsFalse();

        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 100, 100));
        _match.RunTicks(1);
        Refresh();
        _panel.ReviveButton.InvokeClick();
        _match.RunTicks(2);
        AssertThat(HeroOf(SideId.Cyan)).IsNotNull();
        Refresh();
        AssertThat(_panel.ReviveButton.Visible).IsFalse();
    }

    [TestCase]
    public void TheSecondHeroBuildingWaitsUntilTheFirstIsGone()
    {
        Start("clankers", HeroIds.SwitchRoom);
        _nav.Hud!.RefreshBuildMenuVisuals();

        AssertThat(_nav.Hud.BuildBar.CardFor(HeroIds.BlastDock)!.IsAvailable).IsFalse();
        AssertThat(_nav.Hud.BuildBar.CardFor(BuildingIds.Turret)!.IsAvailable).IsTrue();
        AssertThat(_nav.Hud.BuildBar.CardFor(HeroIds.BlastDock)!.MoreCostRow.Visible).IsTrue();
    }

    [TestCase]
    public void NoHeroBuildingIsOfferedWhileOneIsBeingBuilt()
    {
        StartMatch("clankers");
        Building site = UiTestHelper.PlacePlayerBuilding(_match, HeroIds.SwitchRoom);
        AssertThat(site.IsUnderConstruction).IsTrue();
        _nav.Hud!.RefreshBuildMenuVisuals();

        AssertThat(HeroOf(SideId.Cyan)).IsNull();
        AssertThat(_nav.Hud.BuildBar.CardFor(HeroIds.SwitchRoom)!.IsAvailable).IsFalse();
        AssertThat(_nav.Hud.BuildBar.CardFor(HeroIds.BlastDock)!.IsAvailable).IsFalse();
        AssertThat(_nav.Hud.BuildBar.CardFor(BuildingIds.Turret)!.IsAvailable).IsTrue();
    }

    [TestCase]
    public void AStormAndAPortalPairAreDrawnForAsLongAsTheyLast()
    {
        (Unit hero, _) = Start("elarans", HeroIds.ManaSpire);
        MoveTo(hero, new Vector3(9f, 0f, 6f));
        SelectHero(hero);
        AbilityAreas areas = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");

        Press(GameActions.HeroSecondCombat);
        _input.ConfirmAim(null, hero.GlobalPosition + new Vector3(4f, 0f, 4f), Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(areas.Visuals.Count).IsEqual(1);
        Press(GameActions.HeroSupport);
        _input.ConfirmAim(null, hero.GlobalPosition + new Vector3(3f, 0f, 6f), Vector2.Zero);
        _match.RunTicks(2);
        AssertThat(areas.Visuals.Count).IsEqual(3);

        _match.RunTicks(12 * TickRate.TicksPerSecond);
        AssertThat(areas.Visuals.Count).IsEqual(0);
    }

    [TestCase]
    public void EjectKeepsTheHeroSelectedAndItsButtonCountsTheMissingScrap()
    {
        (Unit walker, _) = Start("snaggletooths", HeroIds.WalkerShed);
        MoveTo(walker, new Vector3(9f, 0f, 6f));
        SelectHero(walker);
        AssertThat(_panel.AbilityButtons.Count(button => button.IconTexture != null)).IsEqual(5);

        Press(GameActions.HeroSecondCombat);
        _input.ConfirmAim(null, walker.GlobalPosition + new Vector3(4f, 0f, 0f), Vector2.Zero);
        _match.RunTicks(2);
        _input._Process(0.0);
        Refresh();

        int missing = ShippedAbilities.Effect<LeaveBody>(HeroIds.Grizzik).RebuildGoods;
        Unit onFoot = HeroOf(SideId.Cyan)!;
        AssertThat(onFoot.Type).IsEqual(HeroIds.GrizzikOnFoot);
        AssertThat(_input.Selection.SelectedUnits.Single()).IsSame(onFoot);
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText).IsEqual($"-{missing}");
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEmpty();
        AssertThat(_panel.DetailsLabel.Text).Contains($"On foot  •  Needs {missing} more Scrap");
        Press(GameActions.HeroSecondCombat);
        AssertThat(_refusals.Single()).IsEqual($"Eject! needs {missing} more Scrap first");
        AssertThat(_input.AimedAbility).IsNull();
    }

    [TestCase]
    public void AHeroOnFootGetsItsBodyBackInsideItsBuilding()
    {
        (Unit walker, Building shed) = Start("snaggletooths", HeroIds.WalkerShed);
        MoveTo(walker, shed.GlobalPosition - _match.PlayerHq!.GlobalPosition + new Vector3(4f, 0f, 0f));
        MatchStaging.Damage(walker, 200);
        AssertThat(RunUntil(() => _match.LastView!.Piles.Count == 0)).IsTrue(); // The shooters' wrecks are armour, which he loses again.
        SelectHero(walker);
        Press(GameActions.HeroSecondCombat);
        _input.ConfirmAim(null, walker.GlobalPosition + new Vector3(2f, 0f, 0f), Vector2.Zero);
        _match.RunTicks(TickRate.TicksPerSecond);
        _input._Process(0.0);
        AssertThat(_input.CrewHintFor(shed)).IsEqual("Right-click to rebuild what Boss Grizzik left behind inside The Walker Shed");

        _input.HandleRightClickTarget(shed, shed.GlobalPosition, addHeld: false);
        AssertThat(RunUntil(() => shed.ShownDetail?.Interior?.Units.Count == 1)).IsTrue();
        _match.RunTicks(1);
        _input.Selection.SelectSingleBuilding(shed);
        Refresh();
        AssertThat(_panel.HeroHomeText).IsEqual("Boss Grizzik is healing inside");

        AssertThat(RunUntil(() => HeroOf(SideId.Cyan) != null)).IsTrue();
        AssertThat(HeroOf(SideId.Cyan)!.Type).IsEqual(HeroIds.Grizzik);
        SelectHero(HeroOf(SideId.Cyan)!);
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText.ToInt()).IsBetween(40, 60);
    }

    [TestCase]
    public void AKickedBuildingShowsThatAHeroCranksIt()
    {
        (Unit hero, Building shed) = Start("snaggletooths", HeroIds.WalkerShed);
        SelectHero(hero);

        Press(GameActions.HeroSupport);
        _match.RunTicks(2);
        _input.Selection.SelectSingleBuilding(shed);
        Refresh();

        AssertThat(shed.ConditionIcon!.Visible).IsTrue();
        AssertThat(_panel.DetailsLabel.Text).Contains("Cranked by a Hero: works faster, loses no HP");
        AssertThat(_panel.CrankBar.Button.Text).IsEqual("Crank");
        _panel.CrankBar.Button.InvokeClick();
        _match.RunTicks(2);
        Refresh();
        AssertThat(_panel.CrankBar.Button.Text).IsEqual("Stop Cranking");
        AssertThat(_panel.CrankBar.StatusText).IsEmpty();
    }

    /// <summary>Starts a match as <paramref name="faction"/> with <paramref name="home"/> built, which brings its Hero.</summary>
    private (Unit Hero, Building Home) Start(string faction, DefinitionId home)
    {
        StartMatch(faction);
        Building building = Place(home);
        AssertThat(RunUntil(() => HeroOf(SideId.Cyan) != null)).IsTrue();
        return (HeroOf(SideId.Cyan)!, building);
    }

    private void StartMatch(string faction)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [new DefinitionId(faction), new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _input.OrderRefused += _refusals.Add;
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500, scrap: faction == "snaggletooths" ? 500 : 0));
    }

    private Building Place(DefinitionId type)
    {
        Building building = UiTestHelper.PlacePlayerBuilding(_match, type);
        MatchStaging.FinishConstruction(building);
        _match.RunTicks(1);
        return building;
    }

    private Unit? HeroOf(SideId side) => _match.GetUnits(side).FirstOrDefault(unit => unit.Definition is { IsHero: true });

    private void SelectHero(Unit hero)
    {
        _input.Selection.SelectSingleUnit(hero);
        Refresh();
    }

    private void MoveTo(Unit unit, Vector3 fromHq)
    {
        MatchStaging.WalkUnit(unit, _match.PlayerHq!.GlobalPosition + fromHq);
        _match.RunTicks(1);
    }

    private void Kill(Unit hero)
    {
        MatchStaging.Damage(hero, 10000);
        _match.RunTicks(1);
    }

    private void Press(GameAction key, bool shift = false) => _input.HandleHotkey(key, shift, _match);

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh()
    {
        _panel.AimedAbility = _input.AimedAbility;
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}
