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
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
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

    private NavSceneRoot Play(NetworkRole role, MatchSettings? settings = null)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        if (settings != null)
        {
            SceneRoutes.UseMatchSettings(settings);
        }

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

    /// <summary>In a mode where Goods lie in stores: a Guest's fighter raids what the Guest only remembers, and the Guest is warned of a raid.</summary>
    [TestCase]
    public void AGuestRaidsInLongCombinedAndIsWarned()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined"));
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        host.SetBotEnabled(false);
        EntityId cyanHq = host.PlayerHq!.Id;
        EntityId orangeHq = host.OrangeHq!.Id;
        EntityId guests = MatchStaging.SpawnUnit(host, SideId.Orange, UnitIds.CombatRobot, host.OnGround(host.PlayerHq.GlobalPosition + new Vector3(5f, 0f, 0f)));
        EntityId hosts = MatchStaging.SpawnUnit(host, SideId.Cyan, UnitIds.CombatRobot, host.OnGround(host.OrangeHq.GlobalPosition + new Vector3(-5f, 0f, 0f)));
        host.Simulation!.Submit(SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [hosts], enabled: false)); // Or it walks home to fill its Pack meanwhile.
        host.RunTicks(1);
        MatchStaging.WalkUnit(host, guests, host.OnGround(host.OrangeHq.GlobalPosition + new Vector3(0f, 0f, 8f)));
        host.RunTicks(2);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        host.Simulation!.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [hosts], orangeHq));
        byte[]? warned = null;
        for (int tick = 0; tick < 20 * TickRate.TicksPerSecond && warned == null; tick++)
        {
            host.RunTicks(1);
            warned = host.Simulation.GetUnit(hosts).Stealing!.Phase == StealingPhase.Robbing ? LanTestHelper.SerializeLastTickForGuest(host) : null;
        }

        AssertThat(warned).IsNotNull();

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(guest.TryGetUnit(guests, out Unit? raider)).IsTrue();
        BuildingView target = guest.LastView!.Buildings.Single(building => building.Id == cyanHq);
        AssertThat(target.IsRemembered).IsTrue();
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        nav.PlayerInput.Selection.SelectSingleUnit(raider!);
        nav.PlayerInput.HandleRightClickTarget(guest, target.Position.ToGodot(), shiftHeld: false, altHeld: true);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.Steal);
        AssertThat(received.Target).IsEqual(cyanHq);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, warned!);
        AssertThat(nav.Hud!.TheftNotice.Button.Text).EndsWith(" is being robbed");
    }
}
