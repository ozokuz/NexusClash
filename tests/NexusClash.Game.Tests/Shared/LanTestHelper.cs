using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Ui.World;
using NexusClash.Simulation.Victory;

namespace NexusClash.Tests.Shared;

internal static class LanTestHelper
{
    public static NavSceneRoot CreateLanMatchScene(NetworkRole mode, out Node3D host, LanSessionPhase phase = LanSessionPhase.Playing)
    {
        LanSession session = LanSession.From(null)!;
        session.ConfigureModeForTesting(mode, phase);
        return UiTestHelper.CreateMatchScene(out host);
    }

    /// <summary>A LAN match scene for <paramref name="settings"/>; a faked Guest holds <paramref name="guestSeat"/> (null: spectates).</summary>
    public static NavSceneRoot CreateLanMatchScene(NetworkRole mode, out Node3D host, MatchSettings settings, SideId? guestSeat)
    {
        LanSession session = LanSession.From(null)!;
        session.ConfigureModeForTesting(mode, LanSessionPhase.Playing, guestSeat);
        SceneRoutes.UseMatchSettings(settings);
        return UiTestHelper.CreateMatchScene(out host);
    }

    public static void CleanupLanAndUi(Node? host)
    {
        var session = LanSession.From(host);
        if (session != null && GodotObject.IsInstanceValid(session))
        {
            session.ShutdownSession(silent: true);
        }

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

            OS.DelayMsec(5);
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

    /// <summary>The ids of <paramref name="robots"/>, as an order names them.</summary>
    public static EntityId[] Ids(params Robot[] robots)
    {
        var ids = new EntityId[robots.Length];
        for (int i = 0; i < robots.Length; i++)
        {
            ids[i] = robots[i].Id;
        }

        return ids;
    }

    public static void WarpRobot(Robot robot, Vector3 position)
    {
        if (robot == null)
        {
            return;
        }

        if (robot.IsBound && !robot.IsRemoteView)
        {
            MatchStaging.PlaceRobot(robot, position);
        }
        else if (robot.IsInsideTree())
        {
            robot.GlobalPosition = position;
        }
        else
        {
            robot.Position = position;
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

    public static Vector3 FindValidBuildSpot(MatchController match, SideId side, BuildingType type, Vector3 preferredOrigin)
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
        BuildingType type,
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

    public static Building PlaceOperationalBuilding(MatchController match, SideId side, BuildingType type, Vector3 preferredOrigin)
    {
        Vector3 spot = FindValidBuildSpot(match, side, type, preferredOrigin);
        if (!match.TryPlaceBuilding(side, type, spot, out Building? building, out PlacementValidationResult val))
        {
            throw new InvalidOperationException($"Failed to place {side} {type}: {val.Reason} {val.Message}");
        }

        MatchStaging.FinishConstruction(building);
        return building;
    }

    /// <summary>The newest building of <paramref name="type"/> <paramref name="side"/> has, or null.</summary>
    public static Building? LastBuildingOf(MatchController match, SideId side, BuildingType type)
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
