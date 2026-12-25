using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest crews its buildings with the same clicks as the Host, and sees the same crew.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanCrewTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = RetrainingRules.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    [TestCase]
    public void AGuestSendsACrewInSeesItAndLetsItOut()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        EntityId worker = TestUnits.Of(host, SideId.Orange)[0].Id;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        EntityId bloomery = LanTestHelper.PlaceOperational(
            host, SideId.Orange, RetrainingRules.Bloomery, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Orange, [worker], bloomery)).Succeeded).IsTrue();
        for (int tick = 0; tick < 30 * TickRate.TicksPerSecond && host.Simulation!.UnitsInside.Count == 0; tick++)
        {
            host.RunTicks(1);
        }

        host.RunTicks(1);
        byte[] inside = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(guest.TryGetUnit(worker, out Unit? drawn)).IsTrue();
        AssertThat(guest.TryGetBuilding(bloomery, out Building? building)).IsTrue();
        AssertThat(building!.NoCrewIcon!.Visible).IsTrue();

        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.Selection.SelectSingleUnit(drawn!);
        AssertThat(input.CrewHintFor(building)).Contains("(0/2)");
        input.HandleRightClickTarget(building, building.GlobalPosition, shiftHeld: false);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.Crew);
        AssertThat(received.Target).IsEqual(bloomery);
        AssertThat(received.Units.ToArray()).IsEqual(new[] { worker });

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, inside);
        input._Process(0.0);
        AssertThat(guest.TryGetUnit(worker, out _)).IsFalse();
        AssertThat(building.NoCrewIcon.Visible).IsFalse();
        input.Selection.SelectSingleBuilding(building);
        AssertThat(panel.CrewText).IsEqual("Crew 1/2, speed 50%");

        received = null;
        panel.CrewRows.Single().InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.ReleaseCrew);
        AssertThat(received.Units.ToArray()).IsEqual(new[] { worker });
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }
}
