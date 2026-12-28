using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Sends each LAN Guest its <see cref="MatchView"/> and the events it saw (<see cref="MatchSnapshot"/>)
/// on tick boundaries, and hands the ones a Guest receives to its match to draw. A Guest in a Seat
/// sees as its Team and holds only its own Stockpile (ADR 0005); a Spectator sees everything
/// (ADR 0010). The viewer is the Side whose Team view a snapshot shows, or null for everything.
/// Each snapshot holds only the Deposits that changed since the one before (<see cref="SnapshotOutbox"/>).
/// They travel inside it, on the one reliable and ordered channel, so they are always those of its own
/// tick; a Guest that dropped one all the same asks for everything (<see cref="LanMessages.SnapshotMissed"/>).
/// </summary>
internal sealed class LanSnapshotSync
{
    private readonly List<TickEvent> _pendingEvents = new();
    private readonly Dictionary<int, MatchView> _lastViewByViewer = new();
    private readonly Dictionary<int, (MatchView View, TickEvent[] Events)> _dueByViewer = new();
    private readonly SnapshotOutbox _outbox = new();
    private readonly SnapshotInbox _inbox = new();
    private readonly List<EntityId> _lastReceivedEnemyUnitIds = new();
    private readonly List<EntityId> _lastReceivedEnemyBuildingIds = new();
    private readonly List<EntityId> _lastReceivedDepositIds = new();
    private long _lastReceivedTick = -1;
    private int _lastReceivedEpoch;

    public int SnapshotsSent { get; private set; }
    public int SnapshotsReceived { get; private set; }
    public int LastSnapshotBytes { get; private set; }
    public int LastReceivedFriendlyUnitCount { get; private set; }
    public int LastReceivedEnemyUnitCount { get; private set; }
    public int LastReceivedEnemyBuildingCount { get; private set; }
    public int LastReceivedDepositCount { get; private set; }
    public IReadOnlyList<EntityId> LastReceivedEnemyUnitIds => _lastReceivedEnemyUnitIds;
    public IReadOnlyList<EntityId> LastReceivedEnemyBuildingIds => _lastReceivedEnemyBuildingIds;
    public IReadOnlyList<EntityId> LastReceivedDepositIds => _lastReceivedDepositIds;
    public GoodAmounts LastReceivedGuestStockpile { get; private set; }
    public MatchSnapshot? LastReceived { get; private set; }

    /// <summary>Whether events or a tick are waiting to go out.</summary>
    public bool HasPending { get; private set; }

    public void Reset()
    {
        _pendingEvents.Clear();
        _lastViewByViewer.Clear();
        _lastReceivedTick = -1;
        _outbox.Clear();
        _inbox.Clear();
        HasPending = false;
        LastReceived = null;
    }

    /// <summary>On the Host: keeps the match's raw events for the next snapshots, each Guest getting what it saw of them.</summary>
    public void CollectEvents(IEnumerable<TickEvent> events)
    {
        _pendingEvents.AddRange(events);
        HasPending = true;
    }

    /// <summary>On the Host: a tick ended, so the Guests are due a new view.</summary>
    public void MarkTickEnded() => HasPending = true;

    /// <summary>The view <paramref name="viewer"/>'s Team has of <paramref name="match"/> now; a null viewer sees everything.</summary>
    public static MatchView ViewFor(SimulationMatch match, SideId? viewer) =>
        Observer.Observe(match, viewer is SideId side ? Viewer.Of(side) : Viewer.Spectator);

    /// <summary>
    /// Sends every connected Guest its snapshot: each distinct view (<paramref name="viewerOf"/> a
    /// Guest's peer) is taken once, with the pending events it saw.
    /// </summary>
    public void SendSnapshotsToGuests(MatchController? match, LanSession? session, Func<ulong, SideId?> viewerOf)
    {
        SimulationMatch? simulation = match?.Simulation;
        if (simulation == null || session == null || session.Mode != NetworkRole.LanHost || !session.HasGuest)
        {
            return;
        }

        _dueByViewer.Clear();
        _outbox.Begin(session.GuestPeerIds);
        foreach (ulong guest in session.GuestPeerIds)
        {
            SideId? viewer = viewerOf(guest);
            int key = viewer is SideId side ? (int)side : -1;
            if (!_dueByViewer.TryGetValue(key, out (MatchView View, TickEvent[] Events) due))
            {
                MatchView view = ViewFor(simulation, viewer);
                _lastViewByViewer.TryGetValue(key, out MatchView? before);
                due = (view, [.. Observer.FilterEvents(_pendingEvents, before, simulation, view.Viewer)]);
                _lastViewByViewer[key] = view;
                _dueByViewer[key] = due;
            }

            byte[] payload = _outbox.Next(guest, due.View, due.Events);
            LastSnapshotBytes = payload.Length;

            using PacketWriter writer = new(payload.Length);
            writer.WriteRaw(payload);
            session.SendMessageToGuest(guest, LanMessages.StateSnapshot, writer);
            SnapshotsSent++;
        }

        _pendingEvents.Clear();
        HasPending = false;
    }

    /// <summary>On the Host: <paramref name="guest"/> couldn't read a snapshot, so its next one holds everything.</summary>
    public void SendEverythingNext(ulong guest) => _outbox.Forget(guest);

    /// <summary>
    /// On a Guest: reads a snapshot from the Host and has the match draw it; an older tick than the last is dropped, unless the Host's
    /// match was restored. One that can't be read has the Guest ask for everything.
    /// </summary>
    public void HandleStateSnapshotReceived(MatchController? match, LanSession? session, PacketReader reader)
    {
        if (match == null || session == null || session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        MatchSnapshot snapshot;
        try
        {
            snapshot = _inbox.Read(reader.ReadBytes(reader.Remaining));
        }
        catch (System.IO.InvalidDataException e)
        {
            Godot.GD.PushWarning($"Dropped a bad snapshot from the Host: {e.Message}");
            session.SendMessageToHost(LanMessages.SnapshotMissed, null);
            return;
        }

        if (snapshot.Tick < _lastReceivedTick && snapshot.View.Epoch == _lastReceivedEpoch)
        {
            return;
        }

        _lastReceivedTick = snapshot.Tick;
        _lastReceivedEpoch = snapshot.View.Epoch;
        ShowSnapshot(match, snapshot);
    }

    /// <summary>Has the Guest's match draw <paramref name="snapshot"/> and records what it held.</summary>
    public void ShowSnapshot(MatchController match, MatchSnapshot snapshot)
    {
        SnapshotsReceived++;
        LastReceived = snapshot;
        MatchView view = snapshot.View;
        SideId? own = view.Viewer.Side;
        LastReceivedGuestStockpile = own is SideId side && view.SideOf(side)?.Goods is GoodAmounts goods ? goods : default;

        int friendly = 0;
        _lastReceivedEnemyUnitIds.Clear();
        foreach (UnitView unit in view.Units)
        {
            if (own == null || match.AreAllies(unit.Side, own.Value))
            {
                friendly++;
            }
            else
            {
                _lastReceivedEnemyUnitIds.Add(unit.Id);
            }
        }

        _lastReceivedEnemyBuildingIds.Clear();
        foreach (BuildingView building in view.Buildings)
        {
            if (own is SideId viewer && !building.IsRemembered && !match.AreAllies(building.Side, viewer))
            {
                _lastReceivedEnemyBuildingIds.Add(building.Id);
            }
        }

        _lastReceivedDepositIds.Clear();
        foreach (DepositView deposit in view.Deposits)
        {
            _lastReceivedDepositIds.Add(deposit.Id);
        }

        LastReceivedFriendlyUnitCount = friendly;
        LastReceivedEnemyUnitCount = _lastReceivedEnemyUnitIds.Count;
        LastReceivedEnemyBuildingCount = _lastReceivedEnemyBuildingIds.Count;
        LastReceivedDepositCount = view.Deposits.Count;
        match.ShowGuestSnapshot(snapshot);
    }
}
