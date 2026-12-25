using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest Retrains its Units: the same buttons and right-click as the Host's, and the same view of who is inside.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanRetrainTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = RetrainingRules.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }

    [TestCase]
    public void AGuestOrdersARetrainAndFollowsItsUnitInAndOut()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        EntityId worker = TestUnits.Of(host, SideId.Orange)[0].Id;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        EntityId yard = LanTestHelper.PlaceOperational(
            host, SideId.Orange, RetrainingRules.Yard, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(
            host, SideId.Orange, MatchOrder.Retrain(SideId.Orange, [worker], yard, UnitIds.CombatRobot)).Succeeded).IsTrue();
        AssertThat(RunUntil(host, () => IsInside(host, worker))).IsTrue();
        host.RunTicks(5);
        byte[] inside = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(RunUntil(host, () => !IsInside(host, worker))).IsTrue();
        byte[] after = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(guest.TryGetUnit(worker, out Unit? drawn)).IsTrue();
        AssertThat(guest.TryGetBuilding(yard, out Building? drawnYard)).IsTrue();
        input.Selection.SelectSingleUnit(drawn!);
        input.HandleHotkey(Key.Key1, shiftHeld: false, guest, ctrlHeld: true);

        // The Guest's own click sends the Host the Order.
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        panel.RetrainButtons.Single(button => button.Type == UnitIds.CombatRobot).Button.InvokeClick();
        input.HandleRightClickTarget(drawnYard, drawnYard!.GlobalPosition, shiftHeld: false);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.Retrain);
        AssertThat(received.Target).IsEqual(yard);
        AssertThat(received.Definition!.Value).IsEqual(UnitIds.CombatRobot);
        AssertThat(received.Units.ToArray()).IsEqual(new[] { worker });

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, inside);
        input._Process(0.0);
        AssertThat(guest.TryGetUnit(worker, out _)).IsFalse();
        AssertThat(input.Selection.HasUnitSelection).IsFalse();
        AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, guest)).IsFalse();
        input.Selection.SelectSingleBuilding(drawnYard);
        AssertThat(panel.DetailsLabel.Text).Contains("Inside 1/2");
        SideState side = guest.GetSide(SideId.Orange);
        AssertThat(nav.Hud.StockpileBar.UnitCapTooltip().Body)
            .Contains($"{side.LiveUnitCount + 1} alive (1 inside buildings), 0 being built");
        AssertThat(side.UsedUnitCap).IsEqual(side.LiveUnitCount + 1);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, after);
        AssertThat(guest.TryGetUnit(worker, out Unit? fighter)).IsTrue();
        AssertThat(fighter!.Type).IsEqual(UnitIds.CombatRobot);
        AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, guest)).IsTrue();
        AssertThat(input.Selection.SelectedUnitIds.ToArray()).IsEqual(new[] { worker });
    }

    [TestCase]
    public void AGuestThatMissedTheSnapshotsInsideStillDrawsTheUnitAsItsNewJob()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        EntityId worker = TestUnits.Of(host, SideId.Orange)[0].Id;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        EntityId yard = LanTestHelper.PlaceOperational(
            host, SideId.Orange, RetrainingRules.Yard, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        byte[] before = LanTestHelper.SerializeGuestSnapshot(host.LanSync!);
        LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.Retrain(SideId.Orange, [worker], yard, RetrainingRules.Pikeman));
        AssertThat(RunUntil(host, () => IsInside(host, worker))).IsTrue();
        AssertThat(RunUntil(host, () => !IsInside(host, worker))).IsTrue();
        byte[] after = LanTestHelper.SerializeLastTickForGuest(host);

        MatchController guest = Play(NetworkRole.LanGuest).MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, after);

        AssertThat(guest.TryGetUnit(worker, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.Type).IsEqual(RetrainingRules.Pikeman);
        AssertThat(guest.GetUnits(SideId.Orange).Count(unit => unit.Id == worker)).IsEqual(1);
    }

    private static bool IsInside(MatchController match, EntityId id) => match.Simulation!.UnitsInside.Any(unit => unit.Id == id);

    private static bool RunUntil(MatchController match, Func<bool> condition)
    {
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && !condition(); tick++)
        {
            match.RunTicks(1);
        }

        return condition();
    }
}
