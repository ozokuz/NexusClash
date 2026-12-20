using NexusClash.Simulation.Matches;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Systems.Replays;
using NexusClash.Simulation.Orders;
using NexusClash.World;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Replays;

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
    public void SetUp()
    {
        SceneRoutes.SceneChanger = _ => { };
        foreach (ReplayEntry entry in new ReplayLibrary(GuestReplays).List())
        {
            ReplayLibrary.Delete(entry.Path);
        }
    }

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
    public async Task AReplayRecordedInALanMatchPlaysOnTheGuestsMachine()
    {
        Host.UpdateMatchSettings(_hostVsGuest);
        AssertThat(Host.StartHost(Port)).IsTrue();
        _guest = LanTestHelper.CreateStandInSession(out _guestRoot);
        _guest.ReceivedReplays = new ReplayLibrary(GuestReplays);
        List<ReplayEntry> received = new();
        _guest.ReplayReceived += received.Add;
        AssertThat(_guest.StartGuest($"127.0.0.1:{Port}")).IsTrue();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.InMatchSetup && _guest.LocalGuestNumber > 0)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, _guest, SideId.Orange)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => _guest.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        match.SimulationSpeed = 0f;
        AssertThat(nav.ReplayRecorder!.IsRecording).IsTrue();

        // No tick counts while the Guest still loads, so the Replay starts where the match does.
        match.RunTicks(10);
        AssertThat(match.CurrentTick).IsEqual(0);
        _guest.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && _guest.Phase == LanSessionPhase.Playing)).IsTrue();

        // The Host orders a Worker, then the Guest orders one over LAN.
        match.RunTicks(20);
        Robot cyanWorker = match.GetRobots(SideId.Cyan)[0];
        AssertThat(RobotCommandService.IssueMoveOrder(cyanWorker, cyanWorker.GlobalPosition + new Vector3(4f, 0f, 3f)).AnyAccepted).IsTrue();
        match.RunTicks(25);
        // The Host plays Cyan and need not see the Guest's Worker, so it has no node: the match holds where it stands.
        EntityId orangeWorker = TestRobots.Of(match, SideId.Orange)[0].Id;
        Vector3 before = TestRobots.PositionOf(match, orangeWorker);
        LanTestHelper.SendOrder(_guest, MatchOrder.GroupMove(
            MatchOrderKind.Move, SideId.Orange, [orangeWorker], (before + new Vector3(-3f, 0f, 4f)).ToNumerics(), 1f, 0.5f));
        AssertThat(Pump(() =>
        {
            match.RunTicks(1);
            return TestRobots.State(match, orangeWorker).Mover.HasActivePath;
        })).IsTrue();
        match.RunTicks(120);
        AssertThat(TestRobots.PositionOf(match, orangeWorker).DistanceTo(before)).IsGreater(0.5f);

        // The Guest surrenders: the match ends, and its Replay reaches the Guest.
        LanTestHelper.SendOrder(_guest, MatchOrder.Surrender(SideId.Orange), tag: 2);
        AssertThat(Pump(() => match.HasMatchEnded && received.Count == 1)).IsTrue();
        ReplayEntry hostCopy = nav.ReplayRecorder.Saved!;
        AssertThat(received[0].Header.Winner).IsEqual(SideId.Cyan);
        AssertThat(received[0].Header.EndReason).IsEqual(MatchEndReason.Surrendered);
        AssertThat(received[0].Header.Finished).IsTrue();
        AssertThat(received[0].Header.MatchSettings().Seats).IsEqual(MatchSeats.HostVsGuest);
        AssertThat(received[0].Header.LengthTicks).IsEqual(match.CurrentTick);
        AssertThat(new ReplayLibrary(GuestReplays).List().Count).IsEqual(1);
        ReplayLibrary.Delete(hostCopy.Path);

        // The match and the LAN session are over; the Guest plays the Replay it saved.
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        LanTestHelper.FreeStandInSession(_guest, _guestRoot);
        _guest = null;
        Replay replay = ReplayLibrary.Load(received[0].Path);
        AssertThat(replay.Orders.Count).IsEqual(3);
        AssertThat(replay.Orders[1].Order.Side).IsEqual(SideId.Orange);

        ReplayTestMatches.Outcome outcome = await ReplayTestMatches.PlayToOutcomeAsync(replay);

        AssertThat(outcome.OutOfSyncTick).IsNull();
        AssertThat(outcome.VerifiedHashes).IsEqual(replay.Hashes.Count);
        AssertThat(replay.Hashes.Count).IsGreater(4);
    }
}
