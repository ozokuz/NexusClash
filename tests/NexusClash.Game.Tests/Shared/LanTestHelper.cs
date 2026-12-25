using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Linq;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Ui.World;
using NexusClash.Simulation.Victory;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

internal static class LanTestHelper
{
    /// <summary>First port of the loopback range; <see cref="CreateLanMatchScene(NetworkRole, out Node3D, MatchSettings, SideId?)"/> takes the next each time.</summary>
    private const int LoopbackPortBase = 19100;
    private const int LoopbackPortCount = 400;
    private const int HandshakeTimeoutMs = 8000;

    private static readonly int _portBase = ReadPortBase();
    private static int _nextLoopbackPort = System.Environment.ProcessId * 7 % LoopbackPortCount; // so two runs at once rarely try the same port
    private static readonly List<(LanSession Session, Node3D Host)> _partners = new();

    private static int ReadPortBase()
    {
        string? raw = System.Environment.GetEnvironmentVariable("NEXUSCLASH_TEST_PORT_BASE");
        return int.TryParse(raw, out int parsed) && parsed >= 1024 && parsed <= 65000 - LoopbackPortCount
            ? parsed
            : LoopbackPortBase;
    }

    /// <summary>
    /// A LAN match scene for the current Match settings (<see cref="SceneRoutes.CurrentMatchSettings"/>;
    /// the Host against one Guest when they seat no Guest) with the local session (the autoload) in
    /// <paramref name="mode"/>, connected to stand-in sessions over a real loopback connection
    /// (<see cref="ConnectLoopback"/>). As a Guest it holds the first Guest Seat.
    /// </summary>
    public static NavSceneRoot CreateLanMatchScene(NetworkRole mode, out Node3D host, MatchRulesResource? rules = null)
    {
        MatchSettings settings = SceneRoutes.CurrentMatchSettings;
        if (settings.Seats.GuestSides.Count == 0)
        {
            settings = settings with { Seats = MatchSeats.HostVsGuest };
        }

        return CreateLanMatchScene(mode, out host, settings, settings.Seats.GuestSides[0], rules);
    }

    /// <summary>
    /// A LAN match scene for <paramref name="settings"/> with the local session (the autoload) in
    /// <paramref name="mode"/>. As a Guest it holds <paramref name="guestSeat"/> (null: spectates);
    /// stand-in Guests hold every other Guest Seat. The match starts the way the game starts one: the
    /// Host's Start, both arenas loaded, then the match-start handshake.
    /// </summary>
    public static NavSceneRoot CreateLanMatchScene(NetworkRole mode, out Node3D host, MatchSettings settings, SideId? guestSeat, MatchRulesResource? rules = null)
    {
        LanSession local = LanSession.From(null)!;
        List<LanSession> sessions = ConnectLoopback(local, mode, settings, guestSeat);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host, rules);
        StartLoopbackMatch(sessions);
        return nav;
    }

    /// <summary>
    /// Every session of <see cref="ConnectLoopback"/> reports its arena loaded (the stand-ins have
    /// none to build), then the match-start handshake runs until all of them play.
    /// </summary>
    public static void StartLoopbackMatch(List<LanSession> sessions)
    {
        foreach (LanSession session in sessions)
        {
            session.NotifyLocalArenaLoaded();
        }

        Require(PumpUntil(() => sessions.TrueForAll(s => s.Phase == LanSessionPhase.Playing), HandshakeTimeoutMs, [.. sessions]),
            "the match-start handshake");
    }

    /// <summary>
    /// Connects <paramref name="local"/> as <paramref name="mode"/> over 127.0.0.1 to stand-in sessions
    /// (the Host, or the other Guests), seats everyone for <paramref name="settings"/> and has the Host
    /// press Start, so every session is loading the arena. Scene loads are captured, not performed.
    /// Returns every session, the Host first.
    /// </summary>
    public static List<LanSession> ConnectLoopback(LanSession local, NetworkRole mode, MatchSettings settings, SideId? guestSeat)
    {
        FreePartners();
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        LanSession hostSession = mode == NetworkRole.LanHost ? local : CreatePartner();
        ushort port = HostOnFreePort(hostSession);
        hostSession.UpdateMatchSettings(settings);

        List<LanSession> sessions = [hostSession];
        List<(LanSession Guest, SideId? Seat)> guests = new();
        if (mode == NetworkRole.LanGuest)
        {
            guests.Add((local, guestSeat));
        }

        foreach (SideId side in settings.Seats.GuestSides)
        {
            if (mode != NetworkRole.LanGuest || side != guestSeat)
            {
                guests.Add((CreatePartner(), side));
            }
        }

        foreach ((LanSession guest, SideId? seat) in guests)
        {
            int joined = hostSession.GuestCount + 1;
            Require(guest.StartGuest($"127.0.0.1:{port}"), "a loopback Guest");
            Require(PumpUntil(() => guest.Phase == LanSessionPhase.InMatchSetup && hostSession.GuestCount == joined,
                HandshakeTimeoutMs, [.. sessions, guest]), "a Guest joining Match setup");
            sessions.Add(guest);
            Require(TakeSeat(hostSession, guest, seat), $"a Guest taking Seat {seat}");
        }

        Require(hostSession.CanBeginMatch, "the Host's Start");
        hostSession.BeginMatch();
        Require(PumpUntil(() => sessions.TrueForAll(s => s.Phase == LanSessionPhase.LoadingArena), HandshakeTimeoutMs, [.. sessions]),
            "every session loading the arena");
        return sessions;
    }

    /// <summary>The stand-in sessions <see cref="ConnectLoopback"/> made, still open.</summary>
    public static IReadOnlyList<LanSession> Partners => _partners.ConvertAll(p => p.Session);

    /// <summary>Polls the local session and every stand-in partner until <paramref name="condition"/> holds.</summary>
    public static bool PumpLoopback(Func<bool> condition, int timeoutMs = HandshakeTimeoutMs) =>
        PumpUntil(condition, timeoutMs, [LanSession.From(null)!, .. Partners]);

    private static LanSession CreatePartner()
    {
        LanSession partner = CreateStandInSession(out Node3D partnerHost);
        _partners.Add((partner, partnerHost));
        return partner;
    }

    /// <summary>
    /// Starts <paramref name="host"/> on the next loopback port another process (a parallel shard)
    /// is not already using, and returns that port.
    /// </summary>
    public static ushort HostOnFreePort(LanSession host)
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            ushort port = (ushort)(_portBase + (_nextLoopbackPort++ % LoopbackPortCount));
            if (host.StartHost(port))
            {
                return port;
            }
        }

        throw new InvalidOperationException("LAN loopback set-up found no free port for the Host.");
    }

    /// <summary>
    /// The next loopback port no process uses now, for a test that hands a port to a screen or a
    /// session itself. Tests in other shards and worktrees run at the same time, so a fixed port may be taken.
    /// </summary>
    public static ushort FreePort()
    {
        HashSet<int> used = [.. IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Select(l => l.Port)];
        for (int attempt = 0; attempt < LoopbackPortCount; attempt++)
        {
            int port = _portBase + (_nextLoopbackPort++ % LoopbackPortCount);
            if (!used.Contains(port))
            {
                return (ushort)port;
            }
        }

        throw new InvalidOperationException("LAN loopback set-up found no free port.");
    }

    private static void FreePartners()
    {
        foreach ((LanSession partner, Node3D partnerHost) in _partners)
        {
            FreeStandInSession(partner, partnerHost);
        }

        _partners.Clear();
    }

    private static void Require(bool condition, string step)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"LAN loopback set-up failed at {step}.");
        }
    }

    public static void CleanupLanAndUi(Node? host)
    {
        var session = LanSession.From(host);
        if (session != null && GodotObject.IsInstanceValid(session))
        {
            session.ShutdownSession(silent: true);
        }

        FreePartners();
        if (host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    /// <summary>Adds an isolated stand-in LanSession under a fresh host node in the running tree.</summary>
    public static LanSession CreateStandInSession(out Node3D standInHost)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        standInHost = new Node3D { Name = "LanStandInHost" };
        tree.Root.AddChild(standInHost);
        LanSession standIn = new() { Name = "StandInLanSession" };
        standInHost.AddChild(standIn);
        return standIn;
    }

    /// <summary>Shuts down and frees a stand-in session created by <see cref="CreateStandInSession"/>.</summary>
    public static void FreeStandInSession(LanSession? standIn, Node3D? standInHost)
    {
        if (standIn != null && GodotObject.IsInstanceValid(standIn))
        {
            standIn.ShutdownSession(silent: true);
        }

        if (standInHost != null && GodotObject.IsInstanceValid(standInHost))
        {
            standInHost.GetParent()?.RemoveChild(standInHost);
            standInHost.Free();
        }
    }

    /// <summary>
    /// Polls both ends of an in-process ENet connection over 127.0.0.1 until <paramref name="condition"/>
    /// holds, returning false after <paramref name="timeoutMs"/>.
    /// </summary>
    public static bool PumpUntil(Func<bool> condition, int timeoutMs, params LanSession[] sessions)
        => PumpUntil(condition, timeoutMs, 0.005, sessions);

    /// <summary>
    /// As <see cref="PumpUntil(Func{bool}, int, LanSession[])"/>, advancing each session's clock by
    /// <paramref name="stepSeconds"/> per poll so connect timeouts can elapse quickly.
    /// </summary>
    public static bool PumpUntil(Func<bool> condition, int timeoutMs, double stepSeconds, params LanSession[] sessions)
    {
        ulong deadline = Time.GetTicksMsec() + (ulong)timeoutMs;
        while (Time.GetTicksMsec() < deadline)
        {
            foreach (LanSession session in sessions)
            {
                session._Process(stepSeconds);
            }

            if (condition())
            {
                return true;
            }

            OS.DelayMsec(1);
        }

        return condition();
    }

    /// <summary>
    /// Has <paramref name="guest"/> take <paramref name="seat"/> (null: spectate) in the Host's Match
    /// setup, polling both sessions until the Host's roster and the Guest agree.
    /// </summary>
    public static bool TakeSeat(LanSession host, LanSession guest, SideId? seat, int timeoutMs = 4000)
    {
        guest.RequestSeat(seat);
        return PumpUntil(
            () => guest.LocalSeat == seat && (seat is not SideId side || host.GuestNumberIn(side) == guest.LocalGuestNumber),
            timeoutMs, host, guest);
    }

    /// <summary>The snapshot the 1v1 Guest (Orange) would get from <paramref name="hostSync"/> now, with <paramref name="events"/>.</summary>
    public static byte[] SerializeGuestSnapshot(LanMatchSync hostSync, params TickEvent[] events) =>
        MatchSnapshot.Encode(hostSync.BuildGuestView(), events);

    public static MatchSnapshot DeserializeGuestSnapshot(byte[] bytes) => MatchSnapshot.Decode(bytes);

    public static void ApplySerializedSnapshot(LanMatchSync guestSync, byte[] bytes)
    {
        guestSync.ApplyGuestSnapshot(DeserializeGuestSnapshot(bytes));
    }

    /// <summary>
    /// The snapshot the 1v1 Guest (Orange) gets of <paramref name="host"/>'s last tick: its view and
    /// the tick's events it saw (the defeats and the end among them).
    /// </summary>
    public static byte[] SerializeLastTickForGuest(MatchController host)
    {
        MatchView view = host.LanSync!.BuildGuestView();
        return MatchSnapshot.Encode(view, [.. Observer.FilterEvents(host.LastTick!.Events, null, host.Simulation!, view.Viewer)]);
    }

    /// <summary>A snapshot from the Host that shows only <paramref name="outcome"/> to <paramref name="viewer"/>, with <paramref name="events"/>.</summary>
    public static MatchSnapshot OutcomeSnapshot(Viewer viewer, long tick, MatchOutcome outcome, params TickEvent[] events) =>
        new(new MatchView(tick, 0, viewer, [], [], [], [], null, outcome), [.. events]);

    /// <summary>
    /// The Host's half of the one order path: <paramref name="order"/> as the Guest holding
    /// <paramref name="side"/>'s Seat gives it, applied on the next tick; returns the match's outcome.
    /// </summary>
    public static OrderOutcome SubmitAsGuest(MatchController host, SideId side, MatchOrder order)
    {
        host.Submit(side, order);
        return TestTicks.ApplyOrders(host);
    }

    /// <summary>Sends <paramref name="order"/> from <paramref name="guest"/> to the Host the way the game does, in the core order format.</summary>
    public static void SendOrder(LanSession guest, MatchOrder order, uint tag = 1)
    {
        using PacketWriter writer = new(64);
        OrderCodec.Write(writer, new TaggedOrder(new OrderTag(tag), order));
        guest.SendMessageToHost(LanMessages.CmdOrder, writer);
    }

    /// <summary><paramref name="outcome"/> as a Guest reads it off the wire.</summary>
    public static OrderOutcome OverTheWire(OrderOutcome outcome)
    {
        using PacketWriter writer = new(32);
        OrderOutcomeCodec.Write(writer, outcome);
        using PacketReader reader = new(writer.ToArray());
        return OrderOutcomeCodec.Read(reader);
    }

    /// <summary>The ids of <paramref name="units"/>, as an order names them.</summary>
    public static EntityId[] Ids(params Unit[] units)
    {
        var ids = new EntityId[units.Length];
        for (int i = 0; i < units.Length; i++)
        {
            ids[i] = units[i].Id;
        }

        return ids;
    }

    /// <summary>Walks Unit <paramref name="id"/> of the Host's <paramref name="match"/> to <paramref name="position"/>, seen or not.</summary>
    public static void WarpUnit(MatchController match, EntityId id, Vector3 position) => MatchStaging.WalkUnit(match, id, position);

    public static void WarpUnit(Unit unit, Vector3 position)
    {
        if (unit == null)
        {
            return;
        }

        if (unit.IsBound && !unit.IsRemoteView)
        {
            MatchStaging.WalkUnit(unit, position);
        }
        else if (unit.IsInsideTree())
        {
            unit.GlobalPosition = position;
        }
        else
        {
            unit.Position = position;
        }
    }

    public static bool AnyVisualVisible(Node root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return false;
        }

        if (root is Node3D n3 && !n3.Visible)
        {
            return false;
        }

        foreach (Node child in root.GetChildren())
        {
            if (child is WorldHealthBar)
            {
                continue;
            }

            if (child.Name == "SelectionRing" || child.Name == "SelectionOutline")
            {
                continue;
            }

            if (child is VisualInstance3D vis && vis.Visible)
            {
                return true;
            }

            if (AnyVisualVisible(child))
            {
                return true;
            }
        }

        return false;
    }

    public static Deposit? FindDepositOutsideSideSight(MatchController match, FogOfWarSystem fog, SideId side)
    {
        foreach (Deposit d in match.Deposits)
        {
            if (d == null || d.IsDepleted)
            {
                continue;
            }

            Vector3 pos = d.IsInsideTree() ? d.GlobalPosition : d.Position;
            if (!fog.IsDepositVisibleTo(side, d) && !fog.IsPositionVisibleTo(side, pos))
            {
                return d;
            }
        }

        return null;
    }

    public static Vector3 FindValidBuildSpot(MatchController match, SideId side, DefinitionId type, Vector3 preferredOrigin)
    {
        for (int radius = 0; radius <= 16; radius += 2)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * Mathf.Pi / 8f;
                Vector3 candidate = radius == 0
                    ? preferredOrigin
                    : preferredOrigin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                PlacementValidationResult val = BuildingPlacementService.ValidatePlacement(side, type, candidate, match);
                if (val.IsValid)
                {
                    return val.PlacementPosition;
                }
            }
        }

        throw new InvalidOperationException($"Could not find valid build spot for {side} {type} near {preferredOrigin}.");
    }

    public static Vector3 FindSpotWithReason(
        MatchController match,
        SideId side,
        DefinitionId type,
        Vector3 preferredOrigin,
        PlacementRejection expectedReason)
    {
        for (int radius = 0; radius <= 16; radius += 2)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * Mathf.Pi / 8f;
                Vector3 candidate = radius == 0
                    ? preferredOrigin
                    : preferredOrigin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                PlacementValidationResult val = BuildingPlacementService.ValidatePlacement(side, type, candidate, match);
                if (!val.IsValid && val.Reason == expectedReason)
                {
                    return val.PlacementPosition;
                }
            }
        }

        throw new InvalidOperationException($"Could not find spot with reason {expectedReason} for {side} {type}.");
    }

    /// <summary>A finished <paramref name="type"/> of <paramref name="side"/> near <paramref name="preferredOrigin"/>, drawn by the local viewer.</summary>
    public static Building PlaceOperationalBuilding(MatchController match, SideId side, DefinitionId type, Vector3 preferredOrigin)
    {
        EntityId id = PlaceOperational(match, side, type, preferredOrigin);
        if (!match.TryGetBuilding(id, out Building? building))
        {
            throw new InvalidOperationException($"The local viewer does not see {side}'s {type}.");
        }

        return building;
    }

    /// <summary>
    /// <paramref name="side"/>'s order to place <paramref name="type"/> unturned on the Build grid
    /// cells whose footprint centre is nearest <paramref name="near"/>.
    /// </summary>
    public static MatchOrder PlaceNear(MatchController match, SideId side, DefinitionId type, Vector3 near)
    {
        BuildGrid grid = match.Simulation?.BuildGrid ?? BuildGrid.For(match.StartSettings());
        return MatchOrder.PlaceBuilding(side, type, grid.Near(match.Definitions!.GetBuilding(type), near.ToNumerics()));
    }

    /// <summary>
    /// Places a finished <paramref name="type"/> for <paramref name="side"/> near
    /// <paramref name="preferredOrigin"/> through the order path; its id, seen by the local viewer or not.
    /// </summary>
    public static EntityId PlaceOperational(MatchController match, SideId side, DefinitionId type, Vector3 preferredOrigin)
    {
        Vector3 spot = FindValidBuildSpot(match, side, type, preferredOrigin);
        match.Submit(side, PlaceNear(match, side, type, spot));
        OrderOutcome outcome = TestTicks.ApplyOrders(match);
        if (!outcome.Succeeded)
        {
            throw new InvalidOperationException($"Failed to place {side} {type}: {outcome.Rejection}");
        }

        MatchStaging.FinishConstruction(match, outcome.Created);
        return outcome.Created;
    }

    /// <summary>The newest building of <paramref name="type"/> <paramref name="side"/> has, or null.</summary>
    public static Building? LastBuildingOf(MatchController match, SideId side, DefinitionId type)
    {
        Building? last = null;
        foreach (Building building in match.GetBuildings(side))
        {
            if (building.Type == type && (last == null || last.Id.Value < building.Id.Value))
            {
                last = building;
            }
        }

        return last;
    }

    public static bool ContainsId(IReadOnlyList<EntityId> ids, EntityId target)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] == target)
            {
                return true;
            }
        }
        return false;
    }
}
