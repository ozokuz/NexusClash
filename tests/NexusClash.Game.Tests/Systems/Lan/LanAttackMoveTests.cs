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
using NexusClash.Tests.Shared;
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
    public void SetUp() => SceneRoutes.SetLoaderForTesting(_ => { });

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
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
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

        Robot orangeWorker = match.GetRobots(SideId.Orange)[0];
        Robot orangeCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, orangeWorker.GlobalPosition + new Vector3(1.5f, 0f, 0f));
        Robot cyanWorker = match.GetRobots(SideId.Cyan)[0];
        List<MatchOrder> recorded = new();
        match.OrderRecorded += order => recorded.Add(order.Order);

        // A Guest can't Attack-move the Host's Robots.
        using (PacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [cyanWorker.Id.Value], cyanWorker.GlobalPosition + new Vector3(3f, 0f, 3f));
            _guest.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
        }

        Vector3 point = orangeCombat.GlobalPosition + new Vector3(-4f, 0f, 4f);
        using (PacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [orangeCombat.Id.Value], point);
            _guest.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
        }

        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return orangeCombat.Combat!.State == CombatRobotState.AttackMoving;
        })).IsTrue();
        AssertThat(cyanWorker.Mover!.IsMoving).IsFalse();
        MatchOrder attackMove = recorded.Find(order => order.Kind == MatchOrderKind.AttackMove)!;
        AssertThat(attackMove).IsNotNull();
        AssertThat(attackMove.Side).IsEqual(SideId.Orange);
        AssertThat(attackMove.Robots).ContainsExactly(orangeCombat.Id.Value);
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

        string? feedback = null;
        _guest.CommandFeedbackReceived += (sender, reader) =>
        {
            LanMessages.ReadCommandFeedback(reader, out LanFeedbackChannel _, out string message);
            feedback = message;
        };
        match.Surrender(SideId.Cyan);
        AssertThat(match.HasMatchEnded).IsTrue();

        Robot orangeWorker = match.GetRobots(SideId.Orange)[0];
        using (PacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [orangeWorker.Id.Value], orangeWorker.GlobalPosition + new Vector3(3f, 0f, 3f));
            _guest.SendMessageToHost(LanMessages.CmdMoveOrder, writer);
        }

        // The match refuses it (Match has ended) and the Guest hears so.
        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return feedback != null;
        })).IsTrue();
        AssertThat(feedback).IsEqual("Match has ended");
    }
}
