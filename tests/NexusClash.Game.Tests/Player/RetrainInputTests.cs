using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>
/// The player Retrains Units: a job picked in the selection panel, a right-click on the building, and
/// what the HUD keeps of a Unit while it is inside.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RetrainInputTests
{
    private IDisposable? _rules;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private StockpileBarView _bar = null!;
    private Building _yard = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        _rules = RetrainingRules.Install();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        _nav = nav;
        _match = nav.Arena!.MatchController;
        _input = nav.Arena.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _bar = nav.Hud.StockpileBar;
        _refusals.Clear();
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
        _input.OrderRefused += _refusals.Add;
        MatchStaging.SetGoods(_match, SideId.Cyan, ShippedGoods.Of(200, 200, 200, 200));
        _yard = LanTestHelper.PlaceOperationalBuilding(_match, SideId.Cyan, RetrainingRules.Yard, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 12f));
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _rules?.Dispose();
    }

    [TestCase]
    public void APickedJobAndARightClickRetrainAUnitThatKeepsItsCommandGroup()
    {
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        EntityId id = worker.Id;
        _input.Selection.SelectSingleUnit(worker);
        _input.HandleHotkey(Key.Key1, shiftHeld: false, _match, ctrlHeld: true);
        Refresh();
        AssertThat(_panel.RetrainButtons.Select(button => button.Type).ToArray()).IsEqual(new[] { UnitIds.CombatRobot, RetrainingRules.Pikeman });
        AssertThat(_panel.RetrainButtons[0].CostRow.AmountText(ShippedGoods.Metal)).IsEqual("6");

        _panel.RetrainButtons[0].Button.InvokeClick();
        AssertThat(_input.PickedRetrainJob).IsEqual(UnitIds.CombatRobot);
        AssertThat(_panel.DetailsLabel.Text).Contains("Right-click a building to Retrain as Combat");
        RightClickYard();
        AssertThat(_input.PickedRetrainJob).IsNull();
        _match.RunTicks(1);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("to Retrain as Combat");

        AssertThat(RunUntil(() => IsInside(id))).IsTrue();
        _input._Process(0.0);
        AssertThat(_match.TryGetUnit(id, out _)).IsFalse();
        AssertThat(_input.Selection.HasUnitSelection).IsFalse();
        AssertThat(_input.HandleHotkey(Key.Key1, shiftHeld: false, _match)).IsFalse();
        _input.Selection.SelectSingleBuilding(_yard);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Inside 1/2");
        AssertThat(_panel.DetailsLabel.Text).Contains("Worker → Combat");

        AssertThat(RunUntil(() => !IsInside(id))).IsTrue();
        AssertThat(_match.TryGetUnit(id, out Unit? fighter)).IsTrue();
        AssertThat(fighter!.Type).IsEqual(UnitIds.CombatRobot);
        AssertThat(_input.HandleHotkey(Key.Key1, shiftHeld: false, _match)).IsTrue();
        AssertThat(_input.Selection.SelectedUnitIds.ToArray()).IsEqual(new[] { id });
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void ARightClickWithoutAPickedJobAsksForOneEvenWhereTheBuildingOffersOnlyOne()
    {
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        Unit fighter = _match.SpawnUnit(SideId.Cyan, RetrainingRules.Pikeman, _yard.GlobalPosition + new Vector3(6f, 0f, 0f));
        foreach (Unit unit in new[] { worker, fighter })
        {
            _refusals.Clear();
            _input.Selection.SelectSingleUnit(unit);
            RightClickYard();
            _match.RunTicks(1);
            AssertThat(_refusals.Single()).Contains("Pick a job");
            AssertThat(_match.Simulation!.GetUnit(unit.Id).Retraining).IsNull();
        }
    }

    [TestCase]
    public void TheUnitCapTooltipCountsThoseInsideAsAliveAndNotAsBeingBuilt()
    {
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        EntityId id = worker.Id;
        SideState side = _match.GetSide(SideId.Cyan);
        int count = side.LiveUnitCount;
        AssertThat(_bar.UnitCapTooltip().Body).Contains($"{count} alive, 0 being built");

        _input.IssueRetrainOrderForLocalPlayer([worker], _yard, UnitIds.CombatRobot);
        AssertThat(RunUntil(() => IsInside(id))).IsTrue();
        AssertThat(_bar.UnitCapTooltip().Body).Contains($"{count} of {side.UnitCap} Units: {count} alive (1 inside buildings), 0 being built");
        AssertThat(side.UsedUnitCap).IsEqual(count);

        AssertThat(RunUntil(() => !IsInside(id))).IsTrue();
        AssertThat(_bar.UnitCapTooltip().Body).Contains($"{count} alive, 0 being built");
    }

    [TestCase]
    public void TheResultScreenCountsThoseInside()
    {
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        EntityId id = worker.Id;
        int count = _match.GetSide(SideId.Cyan).LiveUnitCount;
        _input.IssueRetrainOrderForLocalPlayer([worker], _yard, UnitIds.CombatRobot);
        AssertThat(RunUntil(() => IsInside(id))).IsTrue();

        MatchStaging.Destroy(_match.GetHq(SideId.Orange)!);

        AssertThat(IsInside(id)).IsTrue();
        AssertThat(_nav.MatchFlow!.VictoryScreen.SummaryText.Text).EndsWith($"Units {count}");
    }

    [TestCase]
    public void AFighterQueuesASecondChangeToAnotherJobWithShift()
    {
        Unit fighter = _match.SpawnUnit(SideId.Cyan, RetrainingRules.Pikeman, _yard.GlobalPosition + new Vector3(6f, 0f, 0f));
        EntityId id = fighter.Id;
        _input.Selection.SelectSingleUnit(fighter);
        _input.ToggleRetrainJob(UnitIds.Worker);
        RightClickYard();
        _match.RunTicks(1);
        Refresh();

        AssertThat(_panel.RetrainButtons.Select(button => button.Type).ToArray()).Contains(UnitIds.CombatRobot);
        _input.ToggleRetrainJob(UnitIds.CombatRobot);
        RightClickYard(shift: true);

        AssertThat(RunUntil(() => _match.TryGetUnit(id, out Unit? unit) && unit.Type == UnitIds.CombatRobot)).IsTrue();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void ASecondBuildingWithoutTheJobRefusesItAndAnotherOrderForgetsThePickedJob()
    {
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        _input.Selection.SelectSingleUnit(worker);
        _input.IssueRetrainOrderForLocalPlayer([worker], _yard, UnitIds.Worker);
        _match.RunTicks(1);
        AssertThat(_refusals.Single()).Contains("can't Retrain");

        _input.ToggleRetrainJob(RetrainingRules.Pikeman);
        _input.HandleRightClickTarget(_host, worker.GlobalPosition + new Vector3(1f, 0f, 1f), shiftHeld: false);
        AssertThat(_input.PickedRetrainJob).IsNull();

        _input.ToggleRetrainJob(RetrainingRules.Pikeman);
        _input.Selection.Clear();
        AssertThat(_input.PickedRetrainJob).IsNull();
    }

    [TestCase]
    public void AnEvacuatedBuildingSaysWhenItOpensAgain()
    {
        MatchStaging.Damage(_yard, _yard.MaxHp * 4 / 50 * 10);
        _match.RunTicks(1);

        _input.Selection.SelectSingleBuilding(_yard);
        Refresh();

        AssertThat(_panel.DetailsLabel.Text).Contains("above 50% HP");
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);

    private void RightClickYard(bool shift = false) => _input.HandleRightClickTarget(_yard, _yard.GlobalPosition, shiftHeld: shift);

    private bool IsInside(EntityId id) => _match.Simulation!.UnitsInside.Any(unit => unit.Id == id);

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}
