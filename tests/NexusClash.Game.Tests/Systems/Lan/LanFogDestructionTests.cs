using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// The Host draws the same filtered view a Guest does: an enemy building destroyed where the
/// viewer cannot see it stays remembered, without dying on screen, until the viewer sees it gone.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanFogDestructionTests
{
    private static readonly MatchSettings _freeForAll = MatchSettings.Default with
    {
        Format = MatchFormat.FreeForAllThree,
        Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot),
    };

    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_root);
        _root = null;
    }

    [TestCase]
    public void AnEnemyBuildingDestroyedInTheFogStaysRememberedOnTheHostAsOnTheGuest()
    {
        // The Host (Cyan) and the Guest (Orange) both find Lime's factory, leave, and Lime loses it unseen.
        NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostRoot, _freeForAll, SideId.Orange);
        _root = hostRoot;
        MatchController host = hostNav.Arena!.MatchController;
        host.SetBotEnabled(false);
        host.SetGoods(SideId.Lime, new GoodAmounts(500, 500));
        EntityId id = LanTestHelper.PlaceOperational(host, SideId.Lime, BuildingIds.MetalFactory,
            host.GetHq(SideId.Lime)!.GlobalPosition + new Vector3(6f, 0f, 2f));
        AssertThat(host.TryGetBuilding(id, out _)).IsFalse();
        int hostDeaths = 0;

        Robot cyanScout = host.GetRobots(SideId.Cyan)[0];
        EntityId orangeScout = TestRobots.Of(host, SideId.Orange)[0].Id;
        Vector3 cyanHome = cyanScout.GlobalPosition;
        Vector3 orangeHome = TestRobots.PositionOf(host, orangeScout);
        Vector3 at = host.Simulation!.GetBuilding(id).Position.ToGodot();
        List<byte[]> toGuest = new();

        LanTestHelper.WarpRobot(cyanScout, at + new Vector3(-4f, 0f, -4f));
        LanTestHelper.WarpRobot(host, orangeScout, at + new Vector3(4f, 0f, -4f));
        host.RunTicks(1);
        AssertThat(host.LastView!.Sees(id)).IsTrue();
        AssertThat(host.TryGetBuilding(id, out Building? factory)).IsTrue();
        factory!.Died += _ => hostDeaths++;
        toGuest.Add(LastTickForOrange(host));

        // Out of sight, the Host keeps no node of it: it only remembers it.
        LanTestHelper.WarpRobot(cyanScout, cyanHome);
        LanTestHelper.WarpRobot(host, orangeScout, orangeHome);
        host.RunTicks(1);
        toGuest.Add(LastTickForOrange(host));
        AssertRemembered(host.LastView!, id);
        AssertThat(host.TryGetBuilding(id, out _)).IsFalse();

        // Lime demolishes it itself, so no Side sees it go.
        host.Submit(MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Lime, id));
        host.RunTicks(1);
        toGuest.Add(LastTickForOrange(host));
        AssertThat(host.Simulation!.TryGetBuilding(id, out _)).IsFalse();

        AssertRemembered(host.LastView!, id);
        AssertThat(hostDeaths).IsEqual(0);
        AssertThat(host.TryGetBuilding(id, out _)).IsFalse();

        // Seen again, the spot is empty: the building goes without dying.
        LanTestHelper.WarpRobot(cyanScout, at + new Vector3(-4f, 0f, -4f));
        host.RunTicks(1);
        AssertThat(host.LastView!.TryGetBuilding(id, out _)).IsFalse();
        AssertThat(hostDeaths).IsEqual(0);

        LanTestHelper.CleanupLanAndUi(hostRoot);
        _root = null;

        // The Guest, shown the same ticks, remembers it the same way.
        NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D guestRoot, _freeForAll, SideId.Orange);
        _root = guestRoot;
        MatchController guest = guestNav.Arena!.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, toGuest[0]);
        AssertThat(guest.LastView!.Sees(id)).IsTrue();
        AssertThat(guest.TryGetBuilding(id, out Building? shown)).IsTrue();
        int guestDeaths = 0;
        shown!.Died += _ => guestDeaths++;

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, toGuest[1]);
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, toGuest[2]);
        AssertRemembered(guest.LastView!, id);
        AssertThat(guest.TryGetBuilding(id, out _)).IsFalse();
        AssertThat(guestDeaths).IsEqual(0);
    }

    /// <summary>What the Host sends the Orange Guest of its last tick: its view and the events it saw.</summary>
    private static byte[] LastTickForOrange(MatchController host)
    {
        MatchView view = host.LanSync!.BuildGuestView(SideId.Orange);
        return MatchSnapshot.Encode(view, [.. Observer.FilterEvents(host.LastTick!.Events, null, host.Simulation!, view.Viewer)]);
    }

    private static void AssertRemembered(MatchView view, EntityId id)
    {
        AssertThat(view.TryGetBuilding(id, out BuildingView remembered)).IsTrue();
        AssertThat(remembered.IsRemembered).IsTrue();
    }
}
