using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Systems.Replays;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// The Host records a LAN match and, when it ends, sends the Replay to every Guest over 127.0.0.1;
/// the Guest saves it and plays it on its own machine, reproducing every hash (ADR 0009).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanReplayTests
{
    private const int TimeoutMs = 6000;
    private const ushort Port = 18561;
    private const string GuestReplays = "user://test_replays_lan_guest/";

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
    public void SetUp()
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        foreach (ReplayEntry entry in new ReplayLibrary(GuestReplays).List())
        {
            ReplayLibrary.Delete(entry.Path);
        }
    }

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
    public async Task AReplayRecordedInALanMatchPlaysOnTheGuestsMachine()
    {
        Host.UpdateMatchSettings(hostVsGuest);
        AssertThat(Host.StartHost(Port)).IsTrue();
        guest = LanTestHelper.CreateStandInSession(out guestRoot);
        guest.ReceivedReplays = new ReplayLibrary(GuestReplays);
        List<ReplayEntry> received = new();
        guest.ReplayReceived += received.Add;
        AssertThat(guest.StartGuest($"127.0.0.1:{Port}")).IsTrue();
        AssertThat(Pump(() => guest.Phase == LanSessionPhase.InMatchSetup && guest.LocalGuestNumber > 0)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, guest, SideId.Orange)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => guest.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        match.SimulationSpeed = 0f;
        AssertThat(nav.ReplayRecorder!.IsRecording).IsTrue();

        // No tick counts while the Guest still loads, so the Replay starts where the match does.
        match.RunTicks(10);
        AssertThat(match.CurrentTick).IsEqual(0);
        guest.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && guest.Phase == LanSessionPhase.Playing)).IsTrue();

        // The Host orders a Worker, then the Guest orders one over LAN.
        match.RunTicks(20);
        Robot cyanWorker = match.GetRobots(SideId.Cyan)[0];
        AssertThat(RobotCommandService.IssueMoveOrder(cyanWorker, cyanWorker.GlobalPosition + new Vector3(4f, 0f, 3f)).AnyAccepted).IsTrue();
        match.RunTicks(25);
        Robot orangeWorker = match.GetRobots(SideId.Orange)[0];
        Vector3 before = orangeWorker.GlobalPosition;
        using (LanPacketWriter writer = new(32))
        {
            LanMessages.WriteMoveOrder(writer, [orangeWorker.NetId], before + new Vector3(-3f, 0f, 4f));
            guest.SendMessageToHost(LanMessages.CmdMoveOrder, writer);
        }
        AssertThat(Pump(() => orangeWorker.Mover!.HasActivePath)).IsTrue();
        match.RunTicks(120);
        AssertThat(orangeWorker.GlobalPosition.DistanceTo(before)).IsGreater(0.5f);

        // The Guest surrenders: the match ends, and its Replay reaches the Guest.
        guest.SendMessageToHost(LanMessages.CmdSurrender, null);
        AssertThat(Pump(() => match.HasMatchEnded && received.Count == 1)).IsTrue();
        ReplayEntry hostCopy = nav.ReplayRecorder.Saved!;
        AssertThat(received[0].Header.Winner).IsEqual(SideId.Cyan);
        AssertThat(received[0].Header.EndReason).IsEqual(MatchEndReason.Surrendered);
        AssertThat(received[0].Header.Finished).IsTrue();
        AssertThat(received[0].Header.Settings.Seats).IsEqual(MatchSeats.HostVsGuest);
        AssertThat(received[0].Header.LengthTicks).IsEqual(match.CurrentTick);
        AssertThat(new ReplayLibrary(GuestReplays).List().Count).IsEqual(1);
        ReplayLibrary.Delete(hostCopy.Path);

        // The match and the LAN session are over; the Guest plays the Replay it saved.
        LanTestHelper.CleanupLanAndUi(sceneHost);
        sceneHost = null;
        LanTestHelper.FreeStandInSession(guest, guestRoot);
        guest = null;
        Replay replay = ReplayLibrary.Load(received[0].Path);
        AssertThat(replay.Orders.Count).IsEqual(3);
        AssertThat(replay.Orders[1].Order.Side).IsEqual(SideId.Orange);

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay);

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(replay.Hashes.Count).IsGreater(4);
    }
}
