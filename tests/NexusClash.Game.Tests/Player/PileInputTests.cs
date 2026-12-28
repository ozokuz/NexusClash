using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>Piles lie in the world while the player sees them, and a right-click sends the Workers that gather their Good for them.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PileInputTests
{
    private IDisposable _rules = null!;
    private OpenCountry _country = null!;
    private Node3D? _host;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private PileViews _piles = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        _rules = WreckageRules.Install();
        _country = new OpenCountry();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        _match = nav.MatchController;
        _input = nav.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _piles = nav.GetNode<PileViews>("MatchSystems/Piles");
        _match.SetBotEnabled(false);
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _country.Dispose();
        _rules.Dispose();
    }

    [TestCase]
    public void AWorkerSentToAPileCarriesItHomeAndThePileGoes()
    {
        Pile pile = AddPile(1);
        AssertThat(pile.Good).IsEqual(WreckageRules.Scrap);
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        _input.Selection.SelectSingleUnit(worker);
        AssertThat(_input.PileHintFor(pile)).IsEqual("Right-click to gather 1 Scrap (gone in 120 s)");

        RightClick(pile);
        _match.RunTicks(1);
        AssertThat(DetailsText()).Contains("Moving to gather Scrap");

        AssertThat(RunUntil(() => ScrapHeld() == 1)).IsTrue();
        AssertThat(_piles.Visuals.Count).IsEqual(0);
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void OnlyThoseThatGatherItsGoodGoAndTheRestKeepToWhatTheyDo()
    {
        Pile pile = AddPile(20);
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        EntityId robot = MatchStaging.SpawnUnit(_match, SideId.Cyan, UnitIds.CombatRobot, _match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetUnit(robot, out Unit? fighter)).IsTrue();
        _input.Selection.ReplaceWithUnits([worker, fighter!]);

        RightClick(pile);
        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetUnit(worker.Id).Gathering!.Pile).IsEqual(pile.Id);
        AssertThat(_match.Simulation.GetUnit(robot).Mover.IsMoving).IsFalse();
        AssertThat(_refusals).IsEmpty();

        // With nobody who could take it, the click means the ground it lies on.
        _input.Selection.SelectSingleUnit(fighter!);
        AssertThat(_input.PileHintFor(pile)).IsEmpty();
        RightClick(pile);
        _match.RunTicks(1);
        AssertThat(_match.Simulation.GetUnit(robot).Mover.IsMoving).IsTrue();
    }

    [TestCase]
    public void AShiftClickQueuesAPileAfterAnother()
    {
        Pile first = AddPile(1);
        Pile second = AddPile(1, away: 14f);
        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan)[0]);

        RightClick(first);
        _match.RunTicks(1);
        RightClick(second, shift: true);

        AssertThat(RunUntil(() => ScrapHeld() == 2)).IsTrue();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void WorkersThatAllCarryScrapDeliverItWithARightClickOnTheHq()
    {
        Pile pile = AddPile(20);
        Unit worker = _match.GetUnits(SideId.Cyan)[0];
        _input.Selection.SelectSingleUnit(worker);
        RightClick(pile);
        AssertThat(RunUntil(() => worker.ShownDetail is { CargoAmount: > 0 })).IsTrue();
        _input.IssueMoveOrderForLocalPlayer([worker], worker.GlobalPosition + new Vector3(2f, 0f, 2f));
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(ScrapHeld()).IsEqual(0);

        _input.HandleRightClickTarget(_match.PlayerHq, _match.PlayerHq!.GlobalPosition, addHeld: false);
        AssertThat(RunUntil(() => ScrapHeld() > 0)).IsTrue();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void APileThatRollsGlidesToWhereItLies()
    {
        Pile pile = AddPile(20);
        Vector3 before = pile.GlobalPosition;
        GroundPileView view = _match.LastView!.Piles.Single();

        pile.ShowView(view with { Position = view.Position + System.Numerics.Vector3.UnitX });
        AssertThat(pile.GlobalPosition).IsEqual(before);
        pile._Process(0.05);
        AssertThat(pile.GlobalPosition.X - before.X).IsBetween(0.1f, 0.9f);
        pile._Process(5.0);
        AssertThat(pile.GlobalPosition.X - before.X).IsBetween(0.99f, 1.01f);
    }

    [TestCase]
    public void APileOutOfSightIsNotDrawn()
    {
        Vector3 far = _match.OnGround(_match.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, 8f));
        _match.Simulation!.AddPile(WreckageRules.Scrap, far.ToNumerics(), 10, 120f);
        _match.RunTicks(1);

        AssertThat(_piles.Visuals.Count).IsEqual(0);
    }

    private Pile AddPile(int amount, float away = 9f)
    {
        Vector3 at = _match.OnGround(_match.PlayerHq!.GlobalPosition + new Vector3(away, 0f, 0f));
        EntityId id = _match.Simulation!.AddPile(WreckageRules.Scrap, at.ToNumerics(), amount, 120f + TickRate.TickSeconds);
        _match.RunTicks(1);
        return _piles.Visuals[id];
    }

    private void RightClick(Pile pile, bool shift = false) => _input.HandleRightClickTarget(pile.HitBody, pile.GlobalPosition, shift);

    private int ScrapHeld() => _match.LastView!.SideOf(SideId.Cyan)!.Goods!.Value[WreckageRules.Scrap];

    private string DetailsText()
    {
        _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        return _panel.DetailsLabel.Text;
    }

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 60 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}
