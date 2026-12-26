using System;
using System.Collections.Generic;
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
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>In Long Combined a player sees what is left in a Robot's battery, sends it to charge, helps a flat one, and sees how far stations reach.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BatteryInputTests
{
    private static readonly DefinitionId _station = new("charging_station");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _input = _nav.PlayerInput;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _input.OrderRefusedAtCursor += (reason, _) => _refusals.Add(reason);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheOwnerIsToldBeforeARobotGoesFlatAndThePanelSendsItToCharge()
    {
        Unit robot = Spawn(SideId.Cyan, 9f, 3f);
        _input.Selection.SelectSingleUnit(robot);
        BatteryBar bar = Panel().BatteryBar;
        AssertThat(bar.LeftText).StartsWith("100%");
        AssertThat(robot.BatteryBar).IsNull();

        bar.OnAutoChargePressed();
        MatchStaging.SetBattery(_match, robot.Id, 100);
        TheftNotice notice = _nav.Hud!.TheftNotice;
        AssertThat(RunUntil(() => notice.IsVisible)).IsTrue();
        AssertThat(notice.Button.Text).IsEqual($"Your {robot.DisplayName} goes flat: Auto-charge is off");
        AssertThat(robot.BatteryBar!.IsWarning).IsTrue();
        AssertThat(Panel().BatteryBar.TroubleText).Contains("Auto-charge is off");

        bar.OnChargePressed();
        AssertThat(RunUntil(() => Battery(robot).Phase == ChargePhase.Charging)).IsTrue();
        _match.RunTicks(1);
        AssertThat(Panel().DetailsLabel.Text).Contains("Charging");
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void AClickGivesAFlatFriendSomeChargeAndTwoCarryAFlatEnemyHome()
    {
        Unit friend = Spawn(SideId.Cyan, 9f, 3f);
        Unit enemy = Spawn(SideId.Orange, 9f, 7f);
        Unit first = Spawn(SideId.Cyan, 7f, 3f);
        Unit second = Spawn(SideId.Cyan, 7f, 6f);
        MatchStaging.SetBattery(_match, friend.Id, 0);
        MatchStaging.SetBattery(_match, enemy.Id, 0);
        _match.RunTicks(1);
        AssertThat(enemy.Shown!.Conditions.HasFlag(UnitConditionFlags.Flat)).IsTrue();

        _input.Selection.SelectSingleUnit(first);
        AssertThat(_input.RobotHintFor(friend)).StartsWith("Right-click to give");
        _input.HandleRightClickTarget(friend, friend.GlobalPosition, shiftHeld: false);
        AssertThat(RunUntil(() => !Battery(friend).IsFlat)).IsTrue();

        _input.Selection.ReplaceWithUnits([first, second]);
        AssertThat(_input.RobotHintFor(enemy)).StartsWith("Alt+right-click to carry");
        _input.HandleRightClickTarget(enemy, enemy.GlobalPosition, shiftHeld: false, altHeld: true);
        AssertThat(RunUntil(() => !_match.TryGetUnit(enemy.Id, out _))).IsTrue();
        AssertThat(_refusals).IsEmpty();
    }

    [TestCase]
    public void ThePlacementShowsHowFarEachPlaceToChargeReaches()
    {
        Building hq = _match.PlayerHq!;
        BuildingPlacementController placement = _nav.PlacementController;
        MatchDefinitions definitions = _match.Definitions!;
        float reach = definitions.ChargeReachOf(_match.Config.PlayedFactionOf(SideId.Cyan), definitions.ModeOrDefault(_match.Config.Mode));

        placement.BeginPlacement(new DefinitionId("depot"));
        placement.UpdatePreviewAt(At(9f, 3f), Vector2.Zero);
        AssertThat(placement.ChargeCircles.Count).IsEqual(1);
        AssertThat(placement.ChargeCircles[0].Radius).IsEqual(reach);
        AssertThat(placement.ChargeHint).IsEmpty();
        placement.UpdatePreviewAt(At(reach + 5f, 3f), Vector2.Zero);
        AssertThat(placement.ChargeHint).IsEqual(BatteryText.OutOfReach);

        placement.BeginPlacement(_station);
        placement.UpdatePreviewAt(At(20f, 3f), Vector2.Zero);
        AssertThat(placement.OwnChargeCircle!.Visible).IsTrue();
        placement.CancelPlacement();
        AssertThat(placement.ChargeCircles[0].Visible || placement.OwnChargeCircle.Visible).IsFalse();

        placement.BeginPlacement(new DefinitionId("road_dirt"));
        placement.UpdatePreviewAt(At(9f, 3f), Vector2.Zero);
        AssertThat(placement.ChargeCircles[0].Visible).IsTrue();
        AssertThat(placement.OwnChargeCircle.Visible).IsFalse();
        AssertThat(hq.Shown!.Detail!.Charging).IsNotNull();
    }

    private BatteryState Battery(Unit unit) => _match.Simulation!.GetUnit(unit.Id).Battery!;

    private SelectionPanelView Panel()
    {
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel;
    }

    private Vector3 At(float x, float z)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        return _match.OnGround(hq + new Vector3(hq.X < 0f ? x : -x, 0f, hq.Z < 0f ? z : -z));
    }

    private Unit Spawn(SideId side, float x, float z)
    {
        EntityId id = MatchStaging.SpawnUnit(_match, side, UnitIds.CombatRobot, At(x, z));
        MatchStaging.SetAmmo(_match, id, 0);
        _match.RunTicks(1);
        AssertThat(_match.TryGetUnit(id, out Unit? unit)).IsTrue();
        return unit!;
    }

    private bool RunUntil(Func<bool> condition)
    {
        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            _match.RunTicks(1);
        }

        return condition();
    }
}
