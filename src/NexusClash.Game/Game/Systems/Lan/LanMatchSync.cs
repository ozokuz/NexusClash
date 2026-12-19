using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Hud;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Host-authoritative state replication and Guest-to-Host command router for LAN matches: the
/// Host sends each Guest its match view and the events it saw after each tick (LanSnapshotSync).
/// Attached to MatchController during LAN matches. Enforces ADR 0001 (Host runs simulation)
/// and ADR 0005 (raw ENet packets; a seated Guest receives only its own Stockpile, enemy entities
/// only in its Team's Current sight, and discovered Deposits). Each Guest's orders apply to the Side
/// of the Seat it holds; Spectators and Defeated players give none (LanMatchSync.Guests.cs).
/// </summary>
public sealed partial class LanMatchSync : Node
{
    private MatchController? _match;
    private LanSession? _session;

    private readonly LanSnapshotSync _snapshots = new();

    // Observable diagnostics for automated verification.
    public int SnapshotsSent => _snapshots.SnapshotsSent;
    public int SnapshotsReceived => _snapshots.SnapshotsReceived;
    public int LastSnapshotBytes => _snapshots.LastSnapshotBytes;
    public MatchSnapshot? LastReceivedSnapshot => _snapshots.LastReceived;
    public int LastReceivedFriendlyRobotCount => _snapshots.LastReceivedFriendlyRobotCount;
    public int LastReceivedEnemyRobotCount => _snapshots.LastReceivedEnemyRobotCount;
    public int LastReceivedEnemyBuildingCount => _snapshots.LastReceivedEnemyBuildingCount;
    public int LastReceivedDepositCount => _snapshots.LastReceivedDepositCount;
    public IReadOnlyList<int> LastReceivedEnemyRobotIds => _snapshots.LastReceivedEnemyRobotIds;
    public IReadOnlyList<int> LastReceivedEnemyBuildingIds => _snapshots.LastReceivedEnemyBuildingIds;
    public IReadOnlyList<int> LastReceivedDepositIds => _snapshots.LastReceivedDepositIds;
    public GoodAmounts LastReceivedGuestStockpile => _snapshots.LastReceivedGuestStockpile;
    public string LastFeedbackMessage { get; private set; } = string.Empty;
    public int CombatShotsSentToGuest { get; private set; }
    public Vector3 LastSentShotStart { get; private set; }
    public Vector3 LastSentShotEnd { get; private set; }
    public bool LastSentShotMissed { get; private set; }
    public int CombatShotsReceived { get; private set; }
    public Vector3 LastReceivedShotStart { get; private set; }
    public Vector3 LastReceivedShotEnd { get; private set; }
    public SideId LastReceivedShotSide { get; private set; }
    public bool LastReceivedShotMissed { get; private set; }

    public void Initialize(MatchController? controller, LanSession? lanSession)
    {
        DetachMatchEvents();
        _match = controller;
        _session = lanSession;
        _snapshots.Reset();

        if (_session == null)
        {
            return;
        }

        UnsubscribeSessionEvents(_session);
        SubscribeSessionEvents(_session);
        if (_session.Mode == NetworkRole.LanHost && _match != null)
        {
            _match.CombatRobotStoppedWithNote += HandleHostCombatRobotStoppedWithNote;
            _match.ViewUpdated += HandleHostViewUpdated;
            SurrenderSeatsLeftDuringMatch();
        }
        else if (_session.Mode == NetworkRole.LanGuest && _match != null)
        {
            _match.OrderRefused += HandleGuestOrderRefused;
        }
    }

    public override void _ExitTree()
    {
        DetachMatchEvents();
        if (_session != null)
        {
            UnsubscribeSessionEvents(_session);
        }
    }

    private void DetachMatchEvents()
    {
        if (_match == null)
        {
            return;
        }

        _match.CombatRobotStoppedWithNote -= HandleHostCombatRobotStoppedWithNote;
        _match.ViewUpdated -= HandleHostViewUpdated;
        _match.OrderRefused -= HandleGuestOrderRefused;
    }

    /// <summary>On the Host: the match moved on (a tick, or an order between ticks), so the Guests are due its view.</summary>
    private void HandleHostViewUpdated(MatchView view) => _snapshots.MarkTickEnded();

    public override void _Process(double delta)
    {
        if (_match == null || _session == null || !_session.IsLanMatch)
        {
            return;
        }

        if (_session.Mode == NetworkRole.LanHost)
        {
            // Snapshots go out on tick boundaries: once a frame, after the frame's ticks ran.
            if (_session.Phase == LanSessionPhase.Playing && _session.HasGuest && _snapshots.HasPending)
            {
                SendSnapshotToGuest();
            }
        }
        else if (_session.Mode == NetworkRole.LanGuest)
        {
            _match.InterpolateGuestViews();
        }
    }

    private void SubscribeSessionEvents(LanSession s)
    {
        s.MatchStarted += HandleMatchStarted;
        s.StateSnapshotReceived += HandleStateSnapshotReceived;
        s.OrderReceived += HandleOrderReceived;
        s.OrderOutcomeReceived += HandleOrderOutcomeReceived;
        s.MatchResultReceived += HandleMatchResultReceived;
        s.CommandFeedbackReceived += HandleCommandFeedbackReceived;
        s.SeatedGuestLeftMatch += ApplySurrenderFromGuest;
        s.SidesDefeatedReceived += HandleSidesDefeatedReceived;
    }

    private void UnsubscribeSessionEvents(LanSession s)
    {
        s.MatchStarted -= HandleMatchStarted;
        s.StateSnapshotReceived -= HandleStateSnapshotReceived;
        s.OrderReceived -= HandleOrderReceived;
        s.OrderOutcomeReceived -= HandleOrderOutcomeReceived;
        s.MatchResultReceived -= HandleMatchResultReceived;
        s.CommandFeedbackReceived -= HandleCommandFeedbackReceived;
        s.SeatedGuestLeftMatch -= ApplySurrenderFromGuest;
        s.SidesDefeatedReceived -= HandleSidesDefeatedReceived;
    }

    private void HandleMatchStarted()
    {
        if (_session != null && _session.Mode == NetworkRole.LanHost)
        {
            SendSnapshotToGuest();
        }
    }

    /// <summary>The view the first Guest Seat's Guest receives.</summary>
    public MatchView BuildGuestView() => BuildGuestView(GuestSeats.GuestSide);

    /// <summary>The Seats the LAN session set this match up with.</summary>
    private MatchSeats GuestSeats => _session?.HostMatchSettings.Seats ?? MatchSeats.HostVsGuest;

    /// <summary>The view the Guest holding <paramref name="viewer"/>'s Seat receives; null gives a Spectator's.</summary>
    public MatchView BuildGuestView(SideId? viewer)
    {
        // Outside a tick the views may have moved (tests and staging): the fog catches up first.
        _match!.FogOfWar?.RefreshVisibility();
        return LanSnapshotSync.ViewFor(_match.Simulation!, viewer);
    }

    public void SendSnapshotToGuest() => _snapshots.SendSnapshotsToGuests(_match, _session, ViewerOf);

    /// <summary>On a Guest: draws <paramref name="snapshot"/> as if the Host had just sent it.</summary>
    public void ApplyGuestSnapshot(MatchSnapshot snapshot)
    {
        _snapshots.ShowSnapshot(_match!, snapshot);
        CountReceivedShots(snapshot);
    }

    /// <summary>On the Host: keeps the tick's raw events for the Guests' next snapshots.</summary>
    public void CollectHostTickEvents(IReadOnlyList<TickEvent> events)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost || _match?.Simulation is not SimulationMatch simulation)
        {
            return;
        }

        _snapshots.CollectEvents(events);

        // Diagnostics count the shots any Guest Seat's view shows, each shot once.
        HashSet<TickEvent> counted = new(ReferenceEqualityComparer.Instance);
        foreach (SideId guestSide in GuestSeats.GuestSides)
        {
            foreach (TickEvent tickEvent in Observer.FilterEvents(events, null, simulation, Viewer.Of(guestSide)))
            {
                if (tickEvent is ShotFired shot && counted.Add(Original(events, shot)))
                {
                    CombatShotsSentToGuest++;
                    LastSentShotStart = shot.Position.ToGodot();
                    LastSentShotEnd = shot.TargetPoint.ToGodot();
                    LastSentShotMissed = !shot.Hit;
                }
            }
        }
    }

    /// <summary>The raw event a filtered shot came from (a shot into the fog is a masked copy), so allies' views count it once.</summary>
    private static TickEvent Original(IReadOnlyList<TickEvent> events, ShotFired shot)
    {
        foreach (TickEvent raw in events)
        {
            if (raw is ShotFired original && original.Tick == shot.Tick && original.Shooter == shot.Shooter)
            {
                return original;
            }
        }

        return shot;
    }

    private void HandleStateSnapshotReceived(ulong senderClientId, PacketReader reader)
    {
        int before = _snapshots.SnapshotsReceived;
        _snapshots.HandleStateSnapshotReceived(_match, _session, reader);
        if (_snapshots.SnapshotsReceived != before && _snapshots.LastReceived is MatchSnapshot snapshot)
        {
            CountReceivedShots(snapshot);
        }
    }

    private void CountReceivedShots(MatchSnapshot snapshot)
    {
        foreach (TickEvent tickEvent in snapshot.Events)
        {
            if (tickEvent is ShotFired shot)
            {
                CombatShotsReceived++;
                LastReceivedShotStart = shot.Position.ToGodot();
                LastReceivedShotEnd = shot.TargetPoint.ToGodot();
                LastReceivedShotSide = shot.Side;
                LastReceivedShotMissed = !shot.Hit;
                if (shot.Hit)
                {
                    NexusClashAudio.PlayCue(this, AudioCue.Hit);
                }
            }
        }
    }

    private void HandleHostCombatRobotStoppedWithNote(CombatRobotLogic combat, string note)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost || combat == null || string.IsNullOrEmpty(note))
        {
            return;
        }

        if (combat.GetParent() is not Robot robot)
        {
            return;
        }

        foreach (ulong guest in _session.GuestPeerIds)
        {
            if (_session.SeatOf(guest) != robot.Side)
            {
                continue;
            }

            using PacketWriter writer = new(256);
            LanMessages.WriteCommandFeedback(writer, LanFeedbackChannel.Notice, note);
            _session.SendMessageToGuest(guest, LanMessages.CommandFeedback, writer);
        }
    }

    private void HandleCommandFeedbackReceived(ulong senderClientId, PacketReader reader)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest)
        {
            return;
        }

        LanMessages.ReadCommandFeedback(reader, out LanFeedbackChannel channel, out string message);
        LastFeedbackMessage = message ?? string.Empty;

        ArenaHudController? hud = FindNodeInContext<ArenaHudController>();
        if (hud != null && !string.IsNullOrEmpty(message))
        {
            if (channel == LanFeedbackChannel.Notice)
            {
                hud.RefuseWithNotice(message);
            }
            else
            {
                hud.RefuseAtCursor(message, Vector2.Zero);
            }
        }
    }

    private T? FindNodeInContext<T>() where T : Node
    {
        Node? searchRoot = _match?.GetParent() ?? GetParent();
        T? found = FindRecursive<T>(searchRoot);
        if (found != null)
        {
            return found;
        }

        Node? scene = GetTree()?.CurrentScene;
        return scene != null && scene != searchRoot ? FindRecursive<T>(scene) : null;
    }

    private static T? FindRecursive<T>(Node? root) where T : Node
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return null;
        }

        if (root is T matchNode)
        {
            return matchNode;
        }

        foreach (Node child in root.GetChildren())
        {
            T? found = FindRecursive<T>(child);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
