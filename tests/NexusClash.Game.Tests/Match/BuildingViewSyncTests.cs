using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Host and a Guest make, keep and free building nodes from the same <c>MatchView</c> alike: a
/// node for each building the view shows in sight, none for one its Team never saw or only remembers.
/// A starting HQ the viewer saw destroyed dies, and a restore that brings it back, even in the same
/// frame, draws it with a node that stays.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BuildingViewSyncTests
{
    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_root);
        _root = null;
    }

    [TestCase]
    public void TheHostAndAGuestShowTheSameBuildingNodesForTheSameView()
    {
        NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostRoot);
        _root = hostRoot;
        MatchController host = hostNav.Arena!.MatchController;
        host.SetBotEnabled(false);
        host.SetGoods(SideId.Cyan, new GoodAmounts(500, 500));
        host.SetGoods(SideId.Orange, new GoodAmounts(500, 500));
        Vector3 orangeHq = host.Simulation!.GetBuilding(host.Simulation.StartingHqOf(SideId.Orange)).Position.ToGodot();
        Vector3 cyanHq = host.Simulation.GetBuilding(host.Simulation.StartingHqOf(SideId.Cyan)).Position.ToGodot();
        List<byte[]> toGuest = new();
        List<Dictionary<EntityId, (DefinitionId, bool)>> onHost = new();

        // Orange starts a site Cyan's scout sees, then the scout goes home.
        EntityId remembered = Place(host, SideId.Orange, BuildingIds.MetalFactory, orangeHq + new Vector3(8f, 0f, 0f));
        Robot scout = host.GetRobots(SideId.Cyan)[0];
        Vector3 home = scout.GlobalPosition;
        LanTestHelper.WarpRobot(scout, host.Simulation.GetBuilding(remembered).Position.ToGodot() + new Vector3(-4f, 0f, -4f));
        host.RunTicks(1);
        AssertThat(host.LastView!.Sees(remembered)).IsTrue();
        Checkpoint(host, toGuest, onHost);

        LanTestHelper.WarpRobot(scout, home);
        host.RunTicks(1);
        Checkpoint(host, toGuest, onHost);

        // Unseen, Orange demolishes that site and starts another; Cyan starts one of its own.
        host.Submit(MatchOrder.ForBuilding(MatchOrderKind.Demolish, SideId.Orange, remembered));
        EntityId neverSeen = Place(host, SideId.Orange, BuildingIds.MunitionsFactory, orangeHq + new Vector3(-8f, 0f, 0f));
        EntityId ownSite = Place(host, SideId.Cyan, BuildingIds.MetalFactory, cyanHq + new Vector3(8f, 0f, 0f));
        host.RunTicks(1);
        AssertThat(host.Simulation.TryGetBuilding(remembered, out _)).IsFalse();
        AssertThat(host.LastView!.TryGetBuilding(remembered, out BuildingView memory) && memory.IsRemembered).IsTrue();
        AssertThat(host.LastView!.TryGetBuilding(neverSeen, out _)).IsFalse();
        Checkpoint(host, toGuest, onHost);

        Dictionary<EntityId, (DefinitionId, bool)> last = onHost[^1];
        AssertThat(last.ContainsKey(neverSeen)).IsFalse();
        AssertThat(last.ContainsKey(remembered)).IsFalse();
        AssertThat(last[ownSite]).IsEqual((BuildingIds.MetalFactory, true));
        AssertThat(host.TryGetBuilding(neverSeen, out _)).IsFalse();
        AssertThat(host.GetBuildings(SideId.Orange).Count).IsEqual(0);

        LanTestHelper.CleanupLanAndUi(hostRoot);
        _root = null;

        // A Guest shown the Host's own view after each tick makes the same nodes.
        NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D guestRoot);
        _root = guestRoot;
        MatchController guest = guestNav.Arena!.MatchController;
        for (int i = 0; i < toGuest.Count; i++)
        {
            LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, toGuest[i]);
            AssertThat(ListedBuildings(guest)).IsEqual(onHost[i]);
        }
    }

    [TestCase]
    public void AStartingHqRestoredInTheFrameItDiedIsDrawnByANodeThatStays()
    {
        NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D guestRoot);
        _root = guestRoot;
        MatchController guest = guestNav.Arena!.MatchController;
        Vector3 hqAt = guest.OrangeHq!.GlobalPosition;
        var hq = new EntityId(7);

        guest.ShowGuestSnapshot(HqSnapshot(10, 0, hq, hqAt, showHq: true));
        guest.ShowGuestSnapshot(HqSnapshot(11, 0, hq, hqAt, showHq: false, new EntityDestroyed(11, SideId.Orange, hqAt.ToNumerics(), hq)));

        // A Replay seeking back before the death, in the same frame.
        guest.ShowGuestSnapshot(HqSnapshot(5, 1, hq, hqAt, showHq: true));

        AssertThat(guest.TryGetBuilding(hq, out Building? drawn)).IsTrue();
        AssertThat(drawn!.IsQueuedForDeletion()).IsFalse();
        AssertThat(drawn.IsAlive).IsTrue();
    }

    /// <summary>Orange's view at <paramref name="tick"/>, showing its starting HQ <paramref name="hq"/> or not, with <paramref name="events"/>.</summary>
    private static MatchSnapshot HqSnapshot(long tick, int epoch, EntityId hq, Vector3 at, bool showHq, params TickEvent[] events)
    {
        BuildingView[] buildings = showHq ? [TestViews.Building((int)hq.Value, SideId.Orange, BuildingIds.Hq, at, 500, 500)] : [];
        var view = new MatchView(tick, epoch, Viewer.Of(SideId.Orange), [], [], [.. buildings], [], null, MatchOutcome.Ongoing);
        return new MatchSnapshot(view, [.. events]);
    }

    /// <summary>Places <paramref name="type"/> for <paramref name="side"/> near <paramref name="near"/> through the order path, with no tick run.</summary>
    private static EntityId Place(MatchController host, SideId side, DefinitionId type, Vector3 near)
    {
        Vector3 spot = LanTestHelper.FindValidBuildSpot(host, side, type, near);
        OrderOutcome outcome = LanTestHelper.SubmitAsGuest(host, side, LanTestHelper.PlaceNear(host, side, type, spot));
        AssertThat(outcome.Succeeded).IsTrue();
        return outcome.Created;
    }

    /// <summary>Records the Host's building nodes and the snapshot of its own view a Guest would draw.</summary>
    private static void Checkpoint(MatchController host, List<byte[]> toGuest, List<Dictionary<EntityId, (DefinitionId, bool)>> onHost)
    {
        MatchView view = host.LanSync!.BuildGuestView(SideId.Cyan);
        toGuest.Add(MatchSnapshot.Encode(view, [.. Observer.FilterEvents(host.LastTick!.Events, null, host.Simulation!, view.Viewer)]));
        onHost.Add(ListedBuildings(host));
    }

    /// <summary>Every live building node the match lists by id, with its type and whether it shows a Construction site.</summary>
    private static Dictionary<EntityId, (DefinitionId, bool)> ListedBuildings(MatchController match)
    {
        Dictionary<EntityId, (DefinitionId, bool)> listed = new();
        foreach (SideId side in match.Sides)
        {
            foreach (Building building in match.GetBuildings(side))
            {
                if (GodotObject.IsInstanceValid(building) && building.IsAlive
                    && match.TryGetBuilding(building.Id, out Building? byId) && byId == building)
                {
                    listed[building.Id] = (building.Type, building.IsUnderConstruction);
                }
            }
        }

        return listed;
    }
}
