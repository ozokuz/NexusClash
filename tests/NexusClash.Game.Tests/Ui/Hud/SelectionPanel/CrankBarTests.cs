using System;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Combat;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>The player Cranks a building from the selection panel, sees how long it lasts and sees it explode.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CrankBarTests
{
    private IDisposable _rules = null!;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        _rules = WreckageRules.Install();
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _match.SetBotEnabled(false);
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _rules.Dispose();
    }

    [TestCase]
    public void TheButtonCranksTheBuildingAndStopsItAgain()
    {
        Building turret = PlaceTurret();
        Select(turret);
        CrankBar bar = _panel.CrankBar;
        AssertThat(bar.IsShown).IsTrue();
        AssertThat(bar.Button.Text).IsEqual("Crank");
        AssertThat(bar.StatusText).IsEmpty();
        AssertThat(bar.Tooltip().Body).IsEqual(
            "Works 2× as fast, but doesn't heal and loses 3% of its HP a second. At 0 HP it explodes: 40 damage to everything within 3 m, yours too.");

        bar.Button.InvokeClick();
        _match.RunTicks(TickRate.TicksPerSecond);
        Select(turret);
        AssertThat(_match.Simulation!.GetBuilding(turret.Id).IsCranked).IsTrue();
        AssertThat(turret.ConditionIcon!.Visible).IsTrue();
        AssertThat(bar.Button.Text).IsEqual("Stop Cranking");
        AssertThat(bar.StatusText).IsEqual("Explodes in 33 s");
        AssertThat(_panel.DetailsLabel.Text).Contains("Cranked: works faster, loses HP, explodes at 0 HP");

        bar.Button.InvokeClick();
        _match.RunTicks(1);
        Select(turret);
        AssertThat(_match.Simulation.GetBuilding(turret.Id).IsCranked).IsFalse();
        AssertThat(turret.ConditionIcon.Visible).IsFalse();
        AssertThat(bar.Button.Text).IsEqual("Crank");
    }

    [TestCase]
    public void OnlyOnesOwnFinishedBuildingsWithACrankHaveTheButton()
    {
        Select(_match.PlayerHq!);
        AssertThat(_panel.CrankBar.IsShown).IsFalse();

        Building site = UiTestHelper.PlacePlayerBuilding(_match, BuildingIds.Turret);
        _match.RunTicks(1);
        Select(site);
        AssertThat(_panel.CrankBar.IsShown).IsFalse();

        MatchStaging.FinishConstruction(site);
        _match.RunTicks(1);
        Select(site);
        AssertThat(_panel.CrankBar.IsShown).IsTrue();
        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan)[0]);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        AssertThat(_panel.CrankBar.IsShown).IsFalse();
    }

    [TestCase]
    public void ABuildingLeftCrankedExplodesInSight()
    {
        Explosions explosions = _nav.GetNode<Explosions>("MatchSystems/Explosions");
        Building turret = PlaceTurret();
        EntityId id = turret.Id;
        Select(turret);
        _panel.CrankBar.Button.InvokeClick();

        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond && explosions.Running.Count == 0; tick++)
        {
            _match.RunTicks(1);
        }

        AssertThat(explosions.Running.Count).IsEqual(1);
        AssertThat(explosions.Running[0].Reach).IsEqual(4f);
        AssertThat(_match.TryGetBuilding(id, out _)).IsFalse();
        _match.ClearRunningEffects();
        AssertThat(explosions.Running.Count).IsEqual(0);
    }

    private Building PlaceTurret()
    {
        Building turret = UiTestHelper.PlacePlayerBuilding(_match, BuildingIds.Turret);
        MatchStaging.FinishConstruction(turret);
        _match.RunTicks(1);
        return turret;
    }

    private void Select(Building building)
    {
        _input.Selection.SelectSingleBuilding(building);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
    }
}
