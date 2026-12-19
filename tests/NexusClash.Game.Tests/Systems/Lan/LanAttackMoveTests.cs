using NexusClash.Simulation.Matches;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>Attack-move from a LAN Guest (#135): the Order crosses 127.0.0.1, the Host validates, applies and records it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanAttackMoveTests
{
    private const int TimeoutMs = 6000;
    private const ushort Port = 18635;

    private static readonly MatchSettings _hostVsGuest = MatchSettings.Default with
    {
        Seats = MatchSeats.HostVsGuest,
        MapSeed = 4129,
    };

    private LanSession? _guest;
    private Node3D? _guestRoot;
    private Node3D? _sceneHost;

    private static LanSession Host => LanSession.From(null)!;

    [BeforeTest]
    public void SetUp() => SceneRoutes.SceneChanger = _ => { };

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(_guest, _guestRoot);
        _guest = null;
        if (_sceneHost != null && GodotObject.IsInstanceValid(_sceneHost))
        {
            LanTestHelper.CleanupLanAndUi(_sceneHost);
        }

        _sceneHost = null;
        Host.ShutdownSession(silent: true);
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    private bool Pump(System.Func<bool> condition) => LanTestHelper.PumpUntil(condition, TimeoutMs, Host, _guest!);

    [TestCase(Timeout = 120000)]
    public void AGuestsAttackMoveTakesEffectOnTheHostAndIsRecorded()
    {
        Host.UpdateMatchSettings(_hostVsGuest);
        AssertThat(Host.StartHost(Port)).IsTrue();
        _guest = LanTestHelper.CreateStandInSession(out _guestRoot);
        AssertThat(_guest.StartGuest($"127.0.0.1:{Port}")).IsTrue();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.InMatchSetup && _guest.LocalGuestNumber > 0)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, _guest, SideId.Orange)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        match.SimulationSpeed = 0f;
        _guest.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && _guest.Phase == LanSessionPhase.Playing)).IsTrue();

        // The Guest's Robots are out of the Host's sight: the Host reaches them by id.
        EntityId orangeWorker = TestRobots.Of(match, SideId.Orange)[0].Id;
        EntityId orangeCombat = MatchStaging.SpawnRobot(match, SideId.Orange, RobotType.CombatRobot, TestRobots.PositionOf(match, orangeWorker) + new Vector3(1.5f, 0f, 0f));
        Robot cyanWorker = match.GetRobots(SideId.Cyan)[0];
        List<MatchOrder> recorded = new();
        match.OrderRecorded += order => recorded.Add(order.Order);

        // A Guest can't Attack-move the Host's Robots.
        LanTestHelper.SendOrder(_guest, MatchOrder.GroupMove(
            MatchOrderKind.AttackMove, SideId.Orange, [cyanWorker.Id], (cyanWorker.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics(), 1f, 0.5f), tag: 1);

        Vector3 point = TestRobots.PositionOf(match, orangeCombat) + new Vector3(-4f, 0f, 4f);
        LanTestHelper.SendOrder(_guest, MatchOrder.GroupMove(
            MatchOrderKind.AttackMove, SideId.Orange, [orangeCombat], point.ToNumerics(), 1f, 0.5f), tag: 2);

        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return TestRobots.State(match, orangeCombat).Combat!.Order == NexusClash.Simulation.Combat.CombatOrder.AttackMoving;
        })).IsTrue();
        AssertThat(cyanWorker.Mover!.IsMoving).IsFalse();
        MatchOrder attackMove = recorded.Find(order => order.Kind == MatchOrderKind.AttackMove)!;
        AssertThat(attackMove).IsNotNull();
        AssertThat(attackMove.Side).IsEqual(SideId.Orange);
        AssertThat(attackMove.Robots).ContainsExactly(orangeCombat);
    }

    [TestCase(Timeout = 120000)]
    public void AnOrderSentAfterTheMatchEndedIsAnsweredNotDropped()
    {
        Host.UpdateMatchSettings(_hostVsGuest);
        AssertThat(Host.StartHost(Port)).IsTrue();
        _guest = LanTestHelper.CreateStandInSession(out _guestRoot);
        AssertThat(_guest.StartGuest($"127.0.0.1:{Port}")).IsTrue();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.InMatchSetup && _guest.LocalGuestNumber > 0)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, _guest, SideId.Orange)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        match.SimulationSpeed = 0f;
        _guest.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && _guest.Phase == LanSessionPhase.Playing)).IsTrue();

        OrderOutcome? answer = null;
        _guest.OrderOutcomeReceived += (sender, reader) => answer = OrderOutcomeCodec.Read(reader);
        match.Surrender(SideId.Cyan);
        AssertThat(match.HasMatchEnded).IsTrue();

        Robot orangeWorker = match.GetRobots(SideId.Orange)[0];
        LanTestHelper.SendOrder(_guest, MatchOrder.GroupMove(
            MatchOrderKind.Move, SideId.Orange, [orangeWorker.Id], (orangeWorker.GlobalPosition + new Vector3(3f, 0f, 3f)).ToNumerics(), 1f, 0.5f), tag: 77);

        // The match refuses it (Match has ended) and the Guest hears so, under its own tag.
        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return answer != null;
        })).IsTrue();
        AssertThat(answer!.Value.Tag).IsEqual(new OrderTag(77));
        AssertThat(answer.Value.Rejection).IsEqual(OrderRejection.MatchEnded);
        AssertThat(OrderRejectionText.Format(answer.Value)).IsEqual("Match has ended");
    }
}
