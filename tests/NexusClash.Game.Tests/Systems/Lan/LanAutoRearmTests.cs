using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The Auto-rearm toggle from a LAN Guest (#136): the Order crosses 127.0.0.1, the Host validates, applies
/// and records it, and each robot's setting reaches the Guest in snapshots for its Info card.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanAutoRearmTests
{
    private const int TimeoutMs = 6000;
    private const ushort Port = 18636;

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
    public void AGuestsToggleTakesEffectOnTheHostAndIsRecorded()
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
        Robot cyanCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 8f));
        List<MatchOrder> recorded = new();
        match.OrderRecorded += order => recorded.Add(order.Order);

        // A Guest can't toggle the Host's Robots.
        using (PacketWriter writer = new(16))
        {
            LanMessages.WriteSetAutoRearm(writer, [cyanCombat.Id.Value], true);
            _guest.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
        }

        using (PacketWriter writer = new(16))
        {
            LanMessages.WriteSetAutoRearm(writer, [orangeCombat.Id.Value], true);
            _guest.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
        }

        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return orangeCombat.Combat!.AutoRearm;
        })).IsTrue();
        AssertThat(cyanCombat.Combat!.AutoRearm).IsFalse();
        MatchOrder toggle = recorded.Find(order => order.Kind == MatchOrderKind.SetAutoRearm)!;
        AssertThat(toggle).IsNotNull();
        AssertThat(toggle.Side).IsEqual(SideId.Orange);
        AssertThat(toggle.Value).IsEqual(1);
        AssertThat(toggle.Robots).ContainsExactly(orangeCombat.Id.Value);
    }

    [TestCase]
    public void EachRobotsSettingReachesTheGuestInSnapshots()
    {
        Node3D? hostRoot = null;
        Node3D? guestSceneRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            Vector3 near = hostMatch.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, 8f);
            Robot on = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot, near);
            Robot off = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot, near + new Vector3(2f, 0f, 0f));

            AutoRearmOrderResult result = hostSync.ExecuteValidatedSetAutoRearmForSide(SideId.Orange, new[] { on.Id.Value }, true, false);
            OrderOutcome resultOutcome = TestTicks.ApplyOrders(hostMatch);
            AssertThat(resultOutcome.Succeeded).IsTrue();
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostSync);
            int onId = on.Id.Value;
            int offId = off.Id.Value;
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestSceneRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);

            AssertThat(guestMatch.TryGetRobot(new EntityId(onId), out Robot? proxyOn)).IsTrue();
            AssertThat(guestMatch.TryGetRobot(new EntityId(offId), out Robot? proxyOff)).IsTrue();
            AssertThat(proxyOn!.Combat!.AutoRearm).IsTrue();
            AssertThat(proxyOff!.Combat!.AutoRearm).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestSceneRoot);
        }
    }
}
