using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest sees Piles, Cranks and explosions as the Host does, and orders them with the same clicks.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanWreckageTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = WreckageRules.Install();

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
    public void AGuestGathersAPileCranksABuildingAndSeesItExplode()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        EntityId worker = TestUnits.Of(host, SideId.Orange)[0].Id;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        Vector3 hq = host.OrangeHq!.GlobalPosition;
        EntityId turret = LanTestHelper.PlaceOperational(host, SideId.Orange, BuildingIds.Turret, hq + new Vector3(0f, 0f, -12f));
        EntityId pile = host.Simulation!.AddPile(WreckageRules.Scrap, host.OnGround(hq + new Vector3(-9f, 0f, 0f)).ToNumerics(), 12, 120f);
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);

        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.GatherPile, SideId.Orange, [worker], pile)).Succeeded).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.SetCranked(SideId.Orange, turret, true)).Succeeded).IsTrue();
        host.RunTicks(TickRate.TicksPerSecond);
        byte[] cranked = LanTestHelper.SerializeLastTickForGuest(host);
        byte[]? exploded = null;
        for (int tick = 0; tick < 40 * TickRate.TicksPerSecond && exploded == null; tick++)
        {
            host.RunTicks(1);
            exploded = host.Simulation.TryGetBuilding(turret, out _) ? null : LanTestHelper.SerializeLastTickForGuest(host);
        }

        AssertThat(exploded).IsNotNull();
        AssertThat(host.LastView!.SideOf(SideId.Orange)!.Goods).IsNull();
        AssertThat(host.Goods.Available(SideId.Orange, GoodsContext.SideWide)[WreckageRules.Scrap]).IsGreater(0);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        PileViews piles = nav.GetNode<PileViews>("MatchSystems/Piles");
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(piles.Visuals[pile].Amount).IsEqual(12);
        AssertThat(guest.TryGetUnit(worker, out Unit? drawn)).IsTrue();
        AssertThat(guest.TryGetBuilding(turret, out Building? drawnTurret)).IsTrue();

        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.Selection.SelectSingleUnit(drawn!);
        input.HandleRightClickTarget(piles.Visuals[pile].HitBody, piles.Visuals[pile].GlobalPosition, shiftHeld: false);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.GatherPile);
        AssertThat(received.Target).IsEqual(pile);
        AssertThat(received.Units.ToArray()).IsEqual(new[] { worker });

        received = null;
        input.Selection.SelectSingleBuilding(drawnTurret!);
        panel.CrankBar.Button.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.SetCranked);
        AssertThat(received.Target).IsEqual(turret);
        AssertThat(received.Value).IsEqual(1);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, cranked);
        AssertThat(drawnTurret!.ConditionIcon!.Visible).IsTrue();
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.CrankBar.Button.Text).IsEqual("Stop Cranking");
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, exploded!);
        AssertThat(guest.TryGetBuilding(turret, out _)).IsFalse();
        AssertThat(nav.GetNode<Explosions>("MatchSystems/Explosions").Running.Single().Reach).IsEqual(4f);
    }
}
