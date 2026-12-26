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
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using Elarans = NexusClash.Simulation.Tests.Shared.ShippedElarans;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player crews the shipped Elaran buildings: a right-click sends Units in, the selection panel shows them and lets them out.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class CrewInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Elarans.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _input.OrderRefused += _refusals.Add;
        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ARightClickSendsWorkersInAndThePanelLetsThemOut()
    {
        Building smelter = Place(Elarans.Smelter);
        Unit[] workers = [.. _match.GetUnits(SideId.Cyan).Take(2)];
        EntityId[] ids = [.. workers.Select(worker => worker.Id)];
        Select(workers);

        RightClick(smelter);
        _match.RunTicks(1);
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        _input.Selection.SelectSingleUnit(workers[0]);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Moving to crew Smelter");
        AssertThat(RunUntil(() => InsideOf(smelter) == 2)).IsTrue();

        _input.Selection.SelectSingleBuilding(smelter);
        Refresh();
        AssertThat(_panel.CrewText).IsEqual("Crew 2/3, speed 100%");
        AssertThat(_panel.CrewRows.Select(row => row.Text).ToArray()).IsEqual(new[] { "Release Worker", "Release Worker" });

        _panel.CrewRows[0].InvokeClick();
        _match.RunTicks(1);
        Refresh();
        AssertThat(_panel.CrewText).IsEqual("Crew 1/3, speed 50%");
        AssertThat(_match.TryGetUnit(ids.Single(id => !IsInside(id)), out Unit? _)).IsTrue();

        _panel.ReleaseAllButton.InvokeClick();
        _match.RunTicks(1);
        Refresh();
        AssertThat(_panel.CrewText).IsEqual("Crew 0/3, speed 0%");
        AssertThat(_panel.CrewRows.Count).IsEqual(0);
        AssertThat(_panel.ReleaseAllButton.Visible).IsFalse();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void AnEmptyFactorySaysItHasNoCrewInThePanelAndInTheWorldAndATowerDoesNot()
    {
        Building well = Place(Elarans.ManaWell);
        Building tower = Place(Elarans.ArcaneTower);
        _match.RunTicks(1);

        AssertThat(well.NoCrewIcon!.Visible).IsTrue();
        AssertThat(tower.NoCrewIcon!.Visible).IsFalse();
        _input.Selection.SelectSingleBuilding(well);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).IsEqual("No crew");
        _input.Selection.SelectSingleBuilding(tower);
        Refresh();
        AssertThat(_panel.CrewText).IsEqual("Crew 0/1, speed 100%");
        AssertThat(_panel.DetailsLabel.Text).NotContains("crew");

        Select(_match.GetUnits(SideId.Cyan)[0]);
        RightClick(well);
        AssertThat(RunUntil(() => InsideOf(well) == 1)).IsTrue();
        _match.RunTicks(1);
        AssertThat(well.NoCrewIcon.Visible).IsFalse();
    }

    [TestCase]
    public void MoreThanFitGoInWithoutARefusalAndAFullCrewRefuses()
    {
        Building smelter = Place(Elarans.Smelter);
        Unit[] workers = [.. _match.GetUnits(SideId.Cyan)];
        Select(workers);
        RightClick(smelter);
        _match.RunTicks(1);

        AssertThat(workers.Count(worker => !_match.Simulation!.GetUnit(worker.Id).Crewing.IsNone)).IsEqual(3);
        AssertThat(_refusals).IsEmpty();
        AssertThat(RunUntil(() => InsideOf(smelter) == 3)).IsTrue();

        Select(_match.GetUnits(SideId.Cyan)[0]);
        RightClick(smelter);
        _match.RunTicks(1);
        AssertThat(_refusals.Single()).IsEqual("Its crew is full");
    }

    [TestCase]
    public void MagesRearmAtAManaWellThatWorkersCrew()
    {
        Building well = Place(Elarans.ManaWell);
        Unit mage = SpawnMage();
        Select(mage);
        RightClick(well);
        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetUnit(mage.Id).Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo).IsTrue();
        AssertThat(_input.CrewHintFor(well)).IsEmpty();

        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        Select(mage, worker);
        RightClick(well);
        _match.RunTicks(1);
        AssertThat(_match.Simulation.GetUnit(worker.Id).Crewing).IsEqual(well.Id);
        AssertThat(_match.Simulation.GetUnit(mage.Id).Crewing.IsNone).IsTrue();
    }

    [TestCase]
    public void AWorkerThatRetrainsAsAMageQueuesToRearmWhileTheOthersCrew()
    {
        Building well = Place(Elarans.ManaWell);
        Building barracks = Place(Elarans.Barracks);
        Unit trainee = _match.GetUnits(SideId.Cyan)[0];
        Unit worker = _match.GetUnits(SideId.Cyan)[1];
        _input.IssueRetrainOrderForLocalPlayer([trainee], barracks, Elarans.Mage);
        _match.RunTicks(1);

        Select(trainee, worker);
        RightClick(well, shift: true);
        _match.RunTicks(1);

        AssertThat(_match.Simulation!.GetUnit(worker.Id).Crewing).IsEqual(well.Id);
        AssertThat(_match.Simulation.GetUnit(trainee.Id).Queue.Count).IsEqual(1);
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void ShiftQueuesACrewOrderAndNothingCanFollowIt()
    {
        Building tower = Place(Elarans.ArcaneTower);
        Unit mage = SpawnMage();
        Select(mage);
        _input.HandleRightClickTarget(_host, mage.GlobalPosition + new Vector3(1f, 0f, 1f), shiftHeld: false);
        RightClick(tower, shift: true);
        _match.RunTicks(1);
        _input.HandleRightClickTarget(_host, mage.GlobalPosition, shiftHeld: true);

        AssertThat(_refusals.Single()).IsEqual(UnitCommandService.QueueAfterLoopingOrderRefusal);
        AssertThat(RunUntil(() => InsideOf(tower) == 1)).IsTrue();
    }

    [TestCase]
    public void HoveringABuildingTheSelectionCanCrewSaysSo()
    {
        Building smelter = Place(Elarans.Smelter);
        Building tower = Place(Elarans.ArcaneTower);
        _match.RunTicks(1);
        AssertThat(_input.CrewHintFor(smelter)).IsEmpty();

        Select(_match.GetUnits(SideId.Cyan)[0]);
        AssertThat(_input.CrewHintFor(smelter)).IsEqual("Right-click to crew the Smelter (0/3)");
        AssertThat(_input.CrewHintFor(tower)).IsEmpty();
        AssertThat(_input.CrewHintFor(_match.PlayerHq)).IsEmpty();

        Select(SpawnMage());
        AssertThat(_input.CrewHintFor(smelter)).IsEmpty();
        AssertThat(_input.CrewHintFor(tower)).IsEqual("Right-click to crew the Arcane Tower (0/1)");
    }

    [TestCase]
    public async System.Threading.Tasks.Task TheHintShowsAtTheCursorOverTheBuilding()
    {
        Building smelter = Place(Elarans.Smelter);
        Select(_match.GetUnits(SideId.Cyan)[0]);
        await smelter.ToSignal(smelter.GetTree(), SceneTree.SignalName.PhysicsFrame);
        await smelter.ToSignal(smelter.GetTree(), SceneTree.SignalName.PhysicsFrame);
        Camera3D camera = _host!.GetViewport().GetCamera3D();
        camera.LookAtFromPosition(smelter.GlobalPosition + new Vector3(0f, 20f, 12f), smelter.GlobalPosition);
        Vector2 cursor = camera.UnprojectPosition(smelter.GlobalPosition + new Vector3(0f, 1f, 0f));

        AssertThat(_input.RightClickHintAt(cursor)).IsEqual("Right-click to crew the Smelter (0/3)");
        _nav.Hud!.ShowCursorHint(_input.RightClickHintAt(cursor), cursor);
        AssertThat(_nav.Hud.CursorHint.Message).IsEqual("Right-click to crew the Smelter (0/3)");
        AssertThat(_nav.Hud.CursorHint.IsVisible).IsTrue();
        _nav.Hud.ShowCursorHint(string.Empty, cursor);
        AssertThat(_nav.Hud.CursorHint.IsVisible).IsFalse();
    }

    private Building Place(DefinitionId type)
    {
        Building building = UiTestHelper.PlacePlayerBuilding(_match, type);
        MatchStaging.FinishConstruction(building);
        _match.RunTicks(1);
        return building;
    }

    private Unit SpawnMage() => _match.SpawnUnit(SideId.Cyan, Elarans.Mage, _match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));

    private void Select(params Unit[] units)
    {
        _input.Selection.SelectSingleUnit(units[0]);
        foreach (Unit unit in units.Skip(1))
        {
            _input.Selection.ToggleUnit(unit);
        }
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);

    private void RightClick(Building building, bool shift = false) => _input.HandleRightClickTarget(building, building.GlobalPosition, shiftHeld: shift);

    private bool IsInside(EntityId id) => _match.Simulation!.UnitsInside.Any(unit => unit.Id == id);

    private int InsideOf(Building building) => building.ShownDetail?.Interior?.Units.Count ?? 0;

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}
