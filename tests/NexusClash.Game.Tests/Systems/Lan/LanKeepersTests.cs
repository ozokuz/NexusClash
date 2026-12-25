using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest gets the neighbours preview from its own view and switches paid arrivals with the same button.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanKeepersTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = KeepersRules.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }

    [TestCase]
    public void AGuestSeesWhatNeighboursGiveAndStopsPayingForArrivals()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        EntityId hq = host.OrangeHq!.Id;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.SetPaidArrivals(SideId.Orange, hq, false)).Succeeded).IsTrue();
        host.RunTicks(1);
        byte[] stopped = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);

        BuildingPlacementController placement = nav.PlacementController;
        placement.BeginPlacement(BuildingIds.Turret);
        KeepersRules.FindTouchingSpot(guest, placement, SideId.Orange);
        AssertThat(placement.NeighbourLabels.Select(label => label.Text).ToArray())
            .IsEqual(new[] { "1 neighbour (1 fits): +16% work speed", "Fits: -16% damage taken" });
        placement.CancelPlacement();

        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        AssertThat(guest.TryGetBuilding(hq, out Building? drawn)).IsTrue();
        input.Selection.SelectSingleBuilding(drawn!);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        panel.PaidArrivalBar.Button.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.SetPaidArrivals);
        AssertThat(received.Target).IsEqual(hq);
        AssertThat(received.Value).IsEqual(0);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, stopped);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.PaidArrivalBar.StatusText).IsEqual("Not paying");
    }
}
