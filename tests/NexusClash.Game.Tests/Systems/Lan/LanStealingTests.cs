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
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest steals with the same click as the Host, and hears of what is stolen from it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanStealingTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = StealingRules.Install();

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
    public void AGuestRobsAndIsRobbed()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        Vector3 cyanHq = host.PlayerHq!.GlobalPosition;
        Vector3 orangeHq = host.OrangeHq!.GlobalPosition;
        EntityId cyanHqId = host.PlayerHq.Id;
        EntityId orangeHqId = host.OrangeHq.Id;
        EntityId guests = MatchStaging.SpawnUnit(host, SideId.Orange, StealingRules.Magpie, host.OnGround(cyanHq + new Vector3(5f, 0f, 0f)));
        EntityId hosts = MatchStaging.SpawnUnit(host, SideId.Cyan, StealingRules.Magpie, host.OnGround(orangeHq + new Vector3(-5f, 0f, 0f)));
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(0, 300, 0, 0));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        host.Simulation!.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [hosts], orangeHqId));
        byte[]? robbed = null;
        for (int tick = 0; tick < 20 * TickRate.TicksPerSecond && robbed == null; tick++)
        {
            host.RunTicks(1);
            robbed = host.Simulation.GetUnit(hosts).Stolen == null ? null : LanTestHelper.SerializeLastTickForGuest(host);
        }

        AssertThat(robbed).IsNotNull();

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(guest.TryGetUnit(guests, out Unit? thief)).IsTrue();
        AssertThat(guest.TryGetBuilding(cyanHqId, out Building? target)).IsTrue();
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.Selection.SelectSingleUnit(thief!);
        input.HandleRightClickTarget(target, target!.GlobalPosition, shiftHeld: false);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.Steal);
        AssertThat(received.Target).IsEqual(cyanHqId);
        AssertThat(received.Units.ToArray()).IsEqual(new[] { guests });

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, robbed!);
        AssertThat(nav.Hud!.TheftNotice.Button.Text).StartsWith("8 Ore stolen from your ");
        AssertThat(guest.TryGetUnit(hosts, out Unit? seen)).IsTrue();
        AssertThat(seen!.IsSackShown).IsTrue();
    }
}
