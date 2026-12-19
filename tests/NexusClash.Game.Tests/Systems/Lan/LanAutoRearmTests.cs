using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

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
    public void AGuestsToggleTakesEffectOnTheHostAndIsRecorded()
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
        Robot cyanCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 8f));
        List<MatchOrder> recorded = new();
        match.OrderRecorded += order => recorded.Add(order.Order);

        // A Guest can't toggle the Host's Robots.
        using (LanPacketWriter writer = new(16))
        {
            LanMessages.WriteSetAutoRearm(writer, [cyanCombat.NetId], true);
            guest.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
        }

        using (LanPacketWriter writer = new(16))
        {
            LanMessages.WriteSetAutoRearm(writer, [orangeCombat.NetId], true);
            guest.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
        }

        AssertThat(Pump(() => orangeCombat.Combat!.AutoRearm)).IsTrue();
        AssertThat(cyanCombat.Combat!.AutoRearm).IsFalse();
        MatchOrder toggle = recorded.Find(order => order.Kind == MatchOrderKind.SetAutoRearm)!;
        AssertThat(toggle).IsNotNull();
        AssertThat(toggle.Side).IsEqual(SideId.Orange);
        AssertThat(toggle.Value).IsEqual(1);
        AssertThat(toggle.Robots).ContainsExactly(orangeCombat.NetId);
    }

    [TestCase]
    public void EachRobotsSettingReachesTheGuestInSnapshots()
    {
        Node3D? hostRoot = null;
        Node3D? guestSceneRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(MatchMode.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            Vector3 near = hostMatch.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, 8f);
            Robot on = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot, near);
            Robot off = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot, near + new Vector3(2f, 0f, 0f));

            AutoRearmOrderResult result = hostSync.ExecuteValidatedSetAutoRearmForSide(SideId.Orange, new[] { on.NetId }, true, false);
            AssertThat(result.AllAccepted).IsTrue();
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostSync);
            int onNetId = on.NetId;
            int offNetId = off.NetId;
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(MatchMode.LanGuest, out guestSceneRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);

            AssertThat(guestMatch.TryGetRobotByNetId(onNetId, out Robot? proxyOn)).IsTrue();
            AssertThat(guestMatch.TryGetRobotByNetId(offNetId, out Robot? proxyOff)).IsTrue();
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
