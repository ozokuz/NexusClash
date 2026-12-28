using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using SimulationMatch = NexusClash.Simulation.Matches.Match;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Several Guests over 127.0.0.1 (ADR 0010): up to seven Guests join Match setup as Spectators and
/// take open Seats, the Host moves them, each Guest's snapshot shows its Team's view (a Spectator's
/// shows everything), a seated Guest who drops surrenders while a Spectator who drops changes
/// nothing, and only the Host leaving ends the match for everyone.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanSeatsAndSpectatorsTests
{
    private const int TimeoutMs = 6000;

    private static readonly MatchSettings _twoVsTwo = MatchSettings.Default with
    {
        Format = MatchFormat.TwoVsTwo,
        Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Guest, SeatOccupant.Bot),
        MapSeed = 9182,
    };

    private readonly List<(LanSession Session, Node3D Root)> _guests = new();

    /// <summary>What takes the snapshots of each Guest, from the first one on.</summary>
    private readonly Dictionary<LanSession, System.Action<PacketReader>> _receivers = new();
    private readonly Dictionary<LanSession, SnapshotInbox> _inboxes = new();
    private Node3D? _sceneHost;

    private static LanSession Host => LanSession.From(null)!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.SceneChanger = _ => { };
    }

    [AfterTest]
    public void TearDown()
    {
        foreach ((LanSession session, Node3D root) in _guests)
        {
            LanTestHelper.FreeStandInSession(session, root);
        }

        _guests.Clear();
        _receivers.Clear();
        _inboxes.Clear();
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        Host.ShutdownSession(silent: true);
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    private LanSession[] All()
    {
        List<LanSession> all = [Host];
        foreach ((LanSession session, _) in _guests)
        {
            all.Add(session);
        }

        return [.. all];
    }

    private bool Pump(System.Func<bool> condition) => LanTestHelper.PumpUntil(condition, TimeoutMs, All());

    private LanSession Join(ushort port)
    {
        LanSession guest = LanTestHelper.CreateStandInSession(out Node3D root);
        _guests.Add((guest, root));
        guest.StateSnapshotReceived += (_, reader) => _receivers[guest](reader);
        Capture(guest, _ => { });
        AssertThat(guest.StartGuest($"127.0.0.1:{port}")).IsTrue();
        AssertThat(Pump(() => guest.Phase == LanSessionPhase.InMatchSetup && guest.LocalGuestNumber > 0)).IsTrue();
        return guest;
    }

    [TestCase]
    public void UpToSevenGuestsJoinAsSpectatorsAndAnEighthIsTurnedAway()
    {
        ushort port = LanTestHelper.FreePort();
        Host.UpdateMatchSettings(_twoVsTwo);
        AssertThat(Host.StartHost(port)).IsTrue();

        for (int i = 0; i < LanSession.MaxGuests; i++)
        {
            Join(port);
        }

        AssertThat(Host.GuestCount).IsEqual(7);
        AssertThat(Pump(() => _guests.TrueForAll(g => g.Session.Roster.Count == 7))).IsTrue();
        foreach (LanRosterEntry entry in Host.Roster)
        {
            AssertThat(entry.Seat).IsNull();
        }

        AssertThat(_guests[6].Session.LocalGuestNumber).IsEqual(7);

        LanSession eighth = LanTestHelper.CreateStandInSession(out Node3D root);
        _guests.Add((eighth, root));
        AssertThat(eighth.StartGuest($"127.0.0.1:{port}")).IsTrue();
        AssertThat(LanTestHelper.PumpUntil(() => eighth.Phase == LanSessionPhase.Idle, TimeoutMs, 0.5, All())).IsTrue();
        AssertThat(Host.GuestCount).IsEqual(7);
    }

    [TestCase]
    public void GuestsTakeOpenSeatsAndTheHostMovesThem()
    {
        ushort port = LanTestHelper.FreePort();
        Host.UpdateMatchSettings(_twoVsTwo);
        AssertThat(Host.StartHost(port)).IsTrue();
        LanSession first = Join(port);
        LanSession second = Join(port);

        AssertThat(LanTestHelper.TakeSeat(Host, first, SideId.Orange)).IsTrue();
        AssertThat(Host.CanBeginMatch).IsFalse();

        // A Guest can't take a Seat another Guest holds, nor one that isn't a Guest's.
        second.RequestSeat(SideId.Orange);
        second.RequestSeat(SideId.Magenta);
        LanTestHelper.PumpUntil(() => false, 200, All());
        AssertThat(second.LocalSeat).IsNull();
        AssertThat(Host.GuestNumberIn(SideId.Orange)).IsEqual(first.LocalGuestNumber);

        AssertThat(LanTestHelper.TakeSeat(Host, second, SideId.Lime)).IsTrue();
        AssertThat(Host.CanBeginMatch).IsTrue();

        // The Host moves the first Guest into the second's Seat: the second spectates.
        AssertThat(Host.AssignGuestSeat(first.LocalGuestNumber, SideId.Lime)).IsTrue();
        AssertThat(Pump(() => first.LocalSeat == SideId.Lime && second.LocalSeat == null)).IsTrue();
        AssertThat(Host.CanBeginMatch).IsFalse();

        // Giving a Guest's Seat to a Bot sends its Guest to spectate.
        Host.UpdateMatchSettings(_twoVsTwo with { Seats = _twoVsTwo.Seats.With(SideId.Lime, SeatOccupant.Bot) });
        AssertThat(Pump(() => first.LocalSeat == null)).IsTrue();
    }

    [TestCase]
    public void TwoVsTwoWithThreeHumansFiltersEachViewAndAGuestDroppingSurrenders()
    {
        ushort port = LanTestHelper.FreePort();
        Host.UpdateMatchSettings(_twoVsTwo);
        AssertThat(Host.StartHost(port)).IsTrue();
        LanSession orange = Join(port);
        LanSession lime = Join(port);
        AssertThat(LanTestHelper.TakeSeat(Host, orange, SideId.Orange)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, lime, SideId.Lime)).IsTrue();

        // A Spectator joins while the others already sit.
        LanSession spectator = Join(port);
        AssertThat(spectator.LocalSeat).IsNull();
        AssertThat(Host.CanBeginMatch).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => _guests.TrueForAll(g => g.Session.Phase == LanSessionPhase.LoadingArena))).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        foreach ((LanSession session, _) in _guests)
        {
            session.NotifyLocalArenaLoaded();
        }

        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && _guests.TrueForAll(g => g.Session.Phase == LanSessionPhase.Playing))).IsTrue();

        AssertThat(match.LocalSide).IsEqual(SideId.Cyan);
        AssertThat(match.BotFor(SideId.Magenta)).IsNotNull();
        AssertThat(match.BotFor(SideId.Orange)).IsNull();
        AssertThat(match.BotFor(SideId.Lime)).IsNull();

        MatchView? orangeView = null;
        MatchView? limeView = null;
        MatchView? spectatorView = null;
        Capture(orange, view => orangeView = view);
        Capture(lime, view => limeView = view);
        Capture(spectator, view => spectatorView = view);

        match.FogOfWar!.RefreshVisibility();
        match.LanSync!.SendSnapshotToGuest();
        AssertThat(Pump(() => orangeView != null && limeView != null && spectatorView != null)).IsTrue();

        AssertTeamView(match, orangeView!, SideId.Orange);
        AssertTeamView(match, limeView!, SideId.Lime);
        AssertThat(orangeView!.SideOf(SideId.Orange)!.Goods).IsEqual(match.GoodsOf(SideId.Orange));
        AssertThat(StockpilesIn(orangeView)).IsEqual(1);
        AssertThat(CountUnits(match)).IsEqual(spectatorView!.Units.Count);
        AssertThat(StockpilesIn(spectatorView)).IsEqual(4);

        // The Orange Guest drops mid-match: Orange surrenders, Cyan plays on, and every Guest sees it in its next snapshot.
        orange.ShutdownSession(silent: true);
        AssertThat(Pump(() => match.IsDefeated(SideId.Orange))).IsTrue();
        match.LanSync.SendSnapshotToGuest();
        AssertThat(Pump(() => limeView!.Outcome.IsDefeated(SideId.Orange))).IsTrue();
        AssertThat(match.HasMatchEnded).IsFalse();
        AssertThat(match.EndReason).IsEqual(MatchEndReason.None);
        AssertThat(limeView!.Outcome.DefeatGroups.Count).IsEqual(1);
        AssertThat(Host.Phase).IsEqual(LanSessionPhase.Playing);

        // A Defeated Guest whose ally still plays keeps its Team's view.
        LanTestHelper.SendOrder(lime, MatchOrder.Surrender(SideId.Lime));
        AssertThat(Pump(() => match.IsDefeated(SideId.Lime))).IsTrue();
        AssertThat(match.HasMatchEnded).IsFalse();
        MatchView? seen = limeView;
        match.LanSync.SendSnapshotToGuest();
        AssertThat(Pump(() => !ReferenceEquals(limeView, seen))).IsTrue();
        AssertTeamView(match, limeView!, SideId.Lime);

        // A Spectator dropping changes nothing.
        spectator.ShutdownSession(silent: true);
        AssertThat(Pump(() => Host.GuestCount == 1)).IsTrue();
        AssertThat(match.DefeatedSides).ContainsExactly(SideId.Orange, SideId.Lime);
        AssertThat(match.HasMatchEnded).IsFalse();

        // The Host leaving ends the match for everyone.
        Host.ShutdownSession(silent: true);
        AssertThat(LanTestHelper.PumpUntil(() => lime.Phase == LanSessionPhase.Interrupted, TimeoutMs, lime)).IsTrue();
    }

    [TestCase]
    public void BackToMatchSetupReturnsEveryoneStillSeated()
    {
        ushort port = LanTestHelper.FreePort();
        Host.UpdateMatchSettings(_twoVsTwo);
        AssertThat(Host.StartHost(port)).IsTrue();
        LanSession orange = Join(port);
        LanSession lime = Join(port);
        LanSession spectator = Join(port);
        AssertThat(LanTestHelper.TakeSeat(Host, orange, SideId.Orange)).IsTrue();
        AssertThat(LanTestHelper.TakeSeat(Host, lime, SideId.Lime)).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => _guests.TrueForAll(g => g.Session.Phase == LanSessionPhase.LoadingArena))).IsTrue();
        Host.NotifyLocalArenaLoaded();
        foreach ((LanSession session, _) in _guests)
        {
            session.NotifyLocalArenaLoaded();
        }

        AssertThat(Pump(() => _guests.TrueForAll(g => g.Session.Phase == LanSessionPhase.Playing))).IsTrue();

        Host.NotifyMatchEnded();
        foreach ((LanSession session, _) in _guests)
        {
            session.NotifyMatchEnded();
        }

        Host.ReturnToMatchSetup();

        AssertThat(Pump(() => _guests.TrueForAll(g => g.Session.Phase == LanSessionPhase.InMatchSetup))).IsTrue();
        AssertThat(Host.Phase).IsEqual(LanSessionPhase.InMatchSetup);
        AssertThat(Host.GuestCount).IsEqual(3);
        AssertThat(orange.LocalSeat).IsEqual(SideId.Orange);
        AssertThat(lime.LocalSeat).IsEqual(SideId.Lime);
        AssertThat(spectator.LocalSeat).IsNull();
        AssertThat(Host.CanBeginMatch).IsTrue();
    }

    [TestCase]
    public void BotVsBotWatchedByALanSpectatorRunsOverLan()
    {
        ushort port = LanTestHelper.FreePort();
        MatchSettings botVsBot = MatchSettings.Default with { Seats = MatchSeats.BotVsBot, MapSeed = 9183 };
        Host.UpdateMatchSettings(botVsBot);
        AssertThat(Host.StartHost(port)).IsTrue();
        LanSession spectator = Join(port);
        AssertThat(spectator.LocalSeat).IsNull();
        AssertThat(Host.CanBeginMatch).IsTrue();

        Host.BeginMatch();
        AssertThat(Pump(() => spectator.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _sceneHost = created;
        MatchController match = nav.Arena!.MatchController;
        spectator.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && spectator.Phase == LanSessionPhase.Playing)).IsTrue();

        // Both Seats stay with their Bots and the Host watches too.
        AssertThat(match.BotFor(SideId.Cyan)).IsNotNull();
        AssertThat(match.BotFor(SideId.Orange)).IsNotNull();
        AssertThat(match.HoldsSeat).IsFalse();
        AssertThat(match.IsSpectating).IsTrue();
        // Guests follow the Host's snapshots, so a LAN match plays at normal speed (ADR 0009).
        AssertThat(match.CanChangePlaybackSpeed).IsFalse();

        MatchView? spectatorView = null;
        Capture(spectator, view => spectatorView = view);
        match.FogOfWar!.RefreshVisibility();
        match.LanSync!.SendSnapshotToGuest();
        AssertThat(Pump(() => spectatorView != null)).IsTrue();
        AssertThat(spectatorView!.Units.Count).IsEqual(CountUnits(match));
        AssertThat(StockpilesIn(spectatorView)).IsEqual(2);

        // One that lost its place among the snapshots, each of which holds only changes, asks the Host and gets a whole one.
        LanSnapshotSync lost = new();
        _receivers[spectator] = reader => lost.HandleStateSnapshotReceived(match, spectator, reader);
        LanTestHelper.PumpUntil(() => false, 100, All());
        match.LanSync.SendSnapshotToGuest();
        LanTestHelper.PumpUntil(() => false, 200, All());
        AssertThat(lost.SnapshotsReceived).IsEqual(0);
        _inboxes.Clear();
        spectatorView = null;
        Capture(spectator, view => spectatorView = view);
        match.LanSync.SendSnapshotToGuest();
        AssertThat(Pump(() => spectatorView != null)).IsTrue();
        AssertThat(spectatorView!.Deposits.Count).IsEqual(match.Simulation!.Deposits.Count);

        // A Spectator gives no orders: the Host refuses one under its tag, so the Spectator hears an outcome.
        OrderOutcome? answer = null;
        spectator.OrderOutcomeReceived += (_, reader) => answer = OrderOutcomeCodec.Read(reader);
        LanTestHelper.SendOrder(spectator, MatchOrder.Surrender(SideId.Orange), tag: 7);
        AssertThat(Pump(() => answer != null)).IsTrue();
        AssertThat(answer!.Value.Tag.Value).IsEqual(7u);
        AssertThat(answer.Value.Applied).IsFalse();
        AssertThat(match.IsDefeated(SideId.Orange)).IsFalse();
    }

    [TestCase]
    public void AGuestJoiningMidMatchIsTurnedAwayWithTheReason()
    {
        ushort port = LanTestHelper.FreePort();
        MatchSettings botVsBot = MatchSettings.Default with { Seats = MatchSeats.BotVsBot, MapSeed = 9184 };
        Host.UpdateMatchSettings(botVsBot);
        AssertThat(Host.StartHost(port)).IsTrue();
        LanSession spectator = Join(port);
        Host.BeginMatch();
        AssertThat(Pump(() => spectator.Phase == LanSessionPhase.LoadingArena)).IsTrue();
        Host.NotifyLocalArenaLoaded();
        spectator.NotifyLocalArenaLoaded();
        AssertThat(Pump(() => Host.Phase == LanSessionPhase.Playing && spectator.Phase == LanSessionPhase.Playing)).IsTrue();

        LanSession late = LanTestHelper.CreateStandInSession(out Node3D root);
        _guests.Add((late, root));
        AssertThat(late.StartGuest($"127.0.0.1:{port}")).IsTrue();
        AssertThat(Pump(() => late.Phase == LanSessionPhase.Idle)).IsTrue();

        AssertThat(late.LastError).Contains("already started");
        AssertThat(Host.GuestCount).IsEqual(1);
        AssertThat(Host.Phase).IsEqual(LanSessionPhase.Playing);
        AssertThat(spectator.Phase).IsEqual(LanSessionPhase.Playing);
    }

    /// <summary>Has <paramref name="into"/> take the views <paramref name="guest"/> is sent from now on, in place of whoever took them before.</summary>
    private void Capture(LanSession guest, System.Action<MatchView> into)
    {
        SnapshotInbox inbox = _inboxes.TryGetValue(guest, out SnapshotInbox? known) ? known : _inboxes[guest] = new SnapshotInbox();
        _receivers[guest] = reader => into(inbox.Read(reader.ReadBytes(reader.Remaining)).View);
    }

    /// <summary>How many Sides' Stockpiles <paramref name="view"/> shows.</summary>
    private static int StockpilesIn(MatchView view)
    {
        int count = 0;
        foreach (SideView side in view.Sides)
        {
            if (side.Goods != null)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountUnits(MatchController match)
    {
        int count = 0;
        foreach (SideId side in match.Sides)
        {
            count += TestUnits.Of(match, side).Count;
        }

        return count;
    }

    /// <summary>
    /// <paramref name="view"/> holds every Unit of <paramref name="side"/>'s Team and only those
    /// enemy Units the Team sees on the Host.
    /// </summary>
    private static void AssertTeamView(MatchController match, MatchView view, SideId side)
    {
        SimulationMatch simulation = match.Simulation!;
        HashSet<int> sent = new();
        foreach (UnitView unit in view.Units)
        {
            sent.Add(unit.Id.Value);
        }

        int allies = 0;
        foreach (UnitState unit in simulation.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (match.AreAllies(unit.Side, side))
            {
                allies++;
                AssertThat(sent.Contains(unit.Id.Value)).IsTrue();
            }
            else
            {
                AssertThat(sent.Contains(unit.Id.Value)).IsEqual(simulation.Fog.IsVisibleTo(side, unit.Id));
            }
        }

        AssertThat(allies).IsGreater(0);
    }
}
