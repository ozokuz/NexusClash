using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>Attack-move from a LAN Guest (#135): the Order crosses 127.0.0.1, the Host validates, applies and records it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanAttackMoveTests
{
    private const int TimeoutMs = 6000;
    private const ushort Port = 18635;

    private static readonly MatchSettings hostVsGuest = MatchSettings.Default with
    {
        Seats = MatchSeats.HostVsGuest,
        MapSeed = 4129,
    };

    private LanSession? guest;
    private Node3D? guestRoot;
    private Node3D? sceneHost;

    private static LanSession Host => LanSession.From(null)!;

    [BeforeTest]
    public void SetUp() => SceneRoutes.SetLoaderForTesting(_ => { });

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.FreeStandInSession(guest, guestRoot);
        guest = null;
        if (sceneHost != null && GodotObject.IsInstanceValid(sceneHost))
        {
            LanTestHelper.CleanupLanAndUi(sceneHost);
        }

        sceneHost = null;
        Host.ShutdownSession(silent: true);
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
    }

    private bool Pump(System.Func<bool> condition) => LanTestHelper.PumpUntil(condition, TimeoutMs, Host, guest!);

    [TestCase(Timeout = 120000)]
    public void AGuestsAttackMoveTakesEffectOnTheHostAndIsRecorded()
    {
        Host.UpdateMatchSettings(hostVsGuest);
        AssertThat(Host.StartHost(Port)).IsTrue();
        guest = LanTestHelper.CreateStandInSession(out guestRoot);
        AssertThat(guest.StartGuest($"127.0.0.1:{Port}")).IsTrue();
        AssertThat(Pump(() => guest.Phase == LanSessionPhase.InMatchSetup && guest.LocalGuestNumber > 0)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, guest, SideId.Orange)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => guest.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        match.SimulationSpeed = 0f;
        guest.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && guest.Phase == LanSessionPhase.Playing)).IsTrue();

        Robot orangeWorker = match.GetRobots(SideId.Orange)[0];
        Robot orangeCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, orangeWorker.GlobalPosition + new Vector3(1.5f, 0f, 0f));
        Robot cyanWorker = match.GetRobots(SideId.Cyan)[0];
        List<MatchOrder> recorded = new();
        match.OrderRecorded += order => recorded.Add(order.Order);

        // A Guest can't Attack-move the Host's Robots.
        using (LanPacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [cyanWorker.NetId], cyanWorker.GlobalPosition + new Vector3(3f, 0f, 3f));
            guest.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
        }

        Vector3 point = orangeCombat.GlobalPosition + new Vector3(-4f, 0f, 4f);
        using (LanPacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [orangeCombat.NetId], point);
            guest.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
        }

        AssertThat(Pump(() => orangeCombat.Combat!.State == CombatRobotState.AttackMoving)).IsTrue();
        AssertThat(cyanWorker.Mover!.IsMoving).IsFalse();
        MatchOrder attackMove = recorded.Find(order => order.Kind == MatchOrderKind.AttackMove)!;
        AssertThat(attackMove).IsNotNull();
        AssertThat(attackMove.Side).IsEqual(SideId.Orange);
        AssertThat(attackMove.Robots).ContainsExactly(orangeCombat.NetId);
    }
}
