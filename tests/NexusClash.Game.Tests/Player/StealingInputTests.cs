using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>A right-click sends the Units that steal to rob an enemy building, and the victim gets a notice that leads to it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StealingInputTests
{
    private IDisposable _rules = null!;
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        _rules = StealingRules.Install();
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _match.SetBotEnabled(false);
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _rules.Dispose();
    }

    [TestCase]
    public void AThiefRobsTheClickedBuildingWithASackOnItsBackWhileAFighterAttacksIt()
    {
        Building hq = _match.OrangeHq!;
        Unit thief = Spawn(SideId.Cyan, StealingRules.Magpie, hq, new Vector3(-4f, 0f, 0f));
        Unit fighter = Spawn(SideId.Cyan, UnitIds.CombatRobot, hq, new Vector3(-5f, 0f, 2f));
        MatchStaging.SetAmmo(fighter, 5);
        _input.Selection.ReplaceWithUnits([thief, fighter]);
        AssertThat(_input.StealHintFor(hq)).IsEqual($"Right-click to steal from the {hq.DisplayName}");

        _input.HandleRightClickTarget(hq, hq.GlobalPosition, shiftHeld: false);
        _match.RunTicks(1);
        AssertThat(_match.Simulation!.GetUnit(fighter.Id).Weapon!.Order).IsEqual(CombatOrder.Attacking);
        AssertThat(thief.IsSackShown).IsFalse();
        AssertThat(RunUntil(() => _match.Simulation.GetUnit(thief.Id).Stolen != null)).IsTrue();
        AssertThat(thief.IsSackShown).IsTrue();

        // With another Order it keeps the Goods until it is sent home with them.
        _input.Selection.SelectSingleUnit(thief);
        _input.IssueMoveOrderForLocalPlayer([thief], thief.GlobalPosition + new Vector3(-3f, 0f, 0f));
        _match.RunTicks(5);
        _input.HandleRightClickTarget(_match.PlayerHq, _match.PlayerHq!.GlobalPosition, shiftHeld: false);
        _match.RunTicks(1);
        AssertThat(DetailsText()).Contains("Carrying stolen ");
        AssertThat(RunUntil(() => _match.Simulation.GetUnit(thief.Id).Stolen == null)).IsTrue();
        AssertThat(thief.IsSackShown).IsFalse();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void TheVictimsNoticeAddsUpAndAClickOnItTakesTheCameraToTheBuilding()
    {
        Building hq = _match.PlayerHq!;
        MatchStaging.SetGoods(_match, SideId.Cyan, ShippedGoods.Of(0, 300, 0, 0));
        Unit thief = Spawn(SideId.Orange, StealingRules.Magpie, hq, new Vector3(5f, 0f, 0f));
        Unit second = Spawn(SideId.Orange, StealingRules.Magpie, hq, new Vector3(5f, 0f, 2f));
        TheftNotice notice = _nav.Hud!.TheftNotice;
        AssertThat(notice.IsVisible).IsFalse();

        _match.Simulation!.Submit(SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Orange, [thief.Id, second.Id], hq.Id));
        AssertThat(RunUntil(() => _match.Simulation.GetUnit(thief.Id).Stolen != null && _match.Simulation.GetUnit(second.Id).Stolen != null)).IsTrue();

        AssertThat(notice.IsVisible).IsTrue();
        AssertThat(notice.Button.Text).IsEqual($"16 Ore stolen from your {hq.DisplayName}");
        var camera = (RtsCameraController)notice.GetViewport().GetCamera3D();
        camera.CenterOn(Vector3.Zero);
        notice.Button.InvokeClick();
        AssertThat(new Vector2(camera.FocusPoint.X, camera.FocusPoint.Z).DistanceTo(new Vector2(hq.GlobalPosition.X, hq.GlobalPosition.Z))).IsLess(0.5f);

        notice._Process(TheftNotice.DurationSeconds + 1f);
        AssertThat(notice.IsVisible).IsFalse();
    }

    private Unit Spawn(SideId side, Simulation.Definitions.DefinitionId type, Building near, Vector3 offset)
    {
        EntityId id = MatchStaging.SpawnUnit(_match, side, type, _match.OnGround(near.GlobalPosition + offset));
        _match.RunTicks(1);
        AssertThat(_match.TryGetUnit(id, out Unit? unit)).IsTrue();
        return unit!;
    }

    private string DetailsText()
    {
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.DetailsLabel.Text;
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
