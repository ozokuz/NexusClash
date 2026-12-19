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
/// </summary>
internal sealed class LanSnapshotSync
{
    private readonly List<TickEvent> _pendingEvents = new();
    private readonly Dictionary<int, MatchView> _lastViewByViewer = new();
    private readonly Dictionary<int, byte[]> _payloadByViewer = new();
    private readonly List<int> _lastReceivedEnemyRobotNetIds = new();
    private readonly List<int> _lastReceivedEnemyBuildingNetIds = new();
    private readonly List<int> _lastReceivedDepositNetIds = new();
    private long _lastReceivedTick = -1;

    public int SnapshotsSent { get; private set; }
    public int SnapshotsReceived { get; private set; }
    public int LastSnapshotBytes { get; private set; }
    public int LastReceivedFriendlyRobotCount { get; private set; }
    public int LastReceivedEnemyRobotCount { get; private set; }
    public int LastReceivedEnemyBuildingCount { get; private set; }
    public int LastReceivedDepositCount { get; private set; }
    public IReadOnlyList<int> LastReceivedEnemyRobotNetIds => _lastReceivedEnemyRobotNetIds;
    public IReadOnlyList<int> LastReceivedEnemyBuildingNetIds => _lastReceivedEnemyBuildingNetIds;
    public IReadOnlyList<int> LastReceivedDepositNetIds => _lastReceivedDepositNetIds;
    public GoodAmounts LastReceivedGuestStockpile { get; private set; }
    public MatchSnapshot? LastReceived { get; private set; }

    /// <summary>Whether events or a tick are waiting to go out.</summary>
    public bool HasPending { get; private set; }

    public void Reset()
    {
        _pendingEvents.Clear();
        _lastViewByViewer.Clear();
        _lastReceivedTick = -1;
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
    /// Guest's peer) is taken and encoded once, with the pending events it saw.
    /// </summary>
    public void SendSnapshotsToGuests(MatchController? match, LanSession? session, Func<ulong, SideId?> viewerOf)
    {
        SimulationMatch? simulation = match?.Simulation;
        if (simulation == null || session == null || session.Mode != NetworkRole.LanHost || !session.HasGuest)
        {
            return;
        }

        _payloadByViewer.Clear();
        foreach (ulong guest in session.GuestPeerIds)
        {
            SideId? viewer = viewerOf(guest);
            int key = viewer is SideId side ? (int)side : -1;
            if (!_payloadByViewer.TryGetValue(key, out byte[]? payload))
            {
                MatchView view = ViewFor(simulation, viewer);
                _lastViewByViewer.TryGetValue(key, out MatchView? before);
                IReadOnlyList<TickEvent> seen = Observer.FilterEvents(_pendingEvents, before, simulation, view.Viewer);
                payload = MatchSnapshot.Encode(view, [.. seen]);
                _lastViewByViewer[key] = view;
                _payloadByViewer[key] = payload;
                LastSnapshotBytes = payload.Length;
            }

            using LanPacketWriter writer = new(payload.Length);
            writer.WriteRaw(payload);
            session.SendMessageToGuest(guest, LanMessages.StateSnapshot, writer);
            SnapshotsSent++;
        }

        _pendingEvents.Clear();
        HasPending = false;
    }

    /// <summary>On a Guest: reads a snapshot from the Host and has the match draw it; an older tick than the last is dropped.</summary>
    public void HandleStateSnapshotReceived(MatchController? match, LanSession? session, LanPacketReader reader)
    {
        if (match == null || session == null || session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        MatchSnapshot snapshot;
        try
        {
            snapshot = MatchSnapshot.Decode(reader.ReadBytes(reader.Remaining));
        }
        catch (System.IO.InvalidDataException e)
        {
            Godot.GD.PushWarning($"Dropped a bad snapshot from the Host: {e.Message}");
            return;
        }

        if (snapshot.Tick < _lastReceivedTick)
        {
            return;
        }

        _lastReceivedTick = snapshot.Tick;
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
        _lastReceivedEnemyRobotNetIds.Clear();
        foreach (RobotView robot in view.Robots)
        {
            if (own == null || match.AreAllies(robot.Side, own.Value))
            {
                friendly++;
            }
            else
            {
                _lastReceivedEnemyRobotNetIds.Add(robot.Id.Value);
            }
        }

        _lastReceivedEnemyBuildingNetIds.Clear();
        foreach (BuildingView building in view.Buildings)
        {
            if (own is SideId viewer && !building.IsRemembered && !match.AreAllies(building.Side, viewer))
            {
                _lastReceivedEnemyBuildingNetIds.Add(building.Id.Value);
            }
        }

        _lastReceivedDepositNetIds.Clear();
        foreach (DepositView deposit in view.Deposits)
        {
            _lastReceivedDepositNetIds.Add(deposit.Id.Value);
        }

        LastReceivedFriendlyRobotCount = friendly;
        LastReceivedEnemyRobotCount = _lastReceivedEnemyRobotNetIds.Count;
        LastReceivedEnemyBuildingCount = _lastReceivedEnemyBuildingNetIds.Count;
        LastReceivedDepositCount = view.Deposits.Count;
        match.ShowGuestSnapshot(snapshot);
    }
}
