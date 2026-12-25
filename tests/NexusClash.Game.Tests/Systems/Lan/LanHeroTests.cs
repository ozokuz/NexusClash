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
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest gives its Hero the same orders as the Host does, and sees its cooldowns, wall and revive cost.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanHeroTests
{
    private Node3D? _sceneHost;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AGuestCastsSeesTheCooldownAndRevives()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500));
        EntityId dock = LanTestHelper.PlaceOperational(host, SideId.Orange, HeroIds.BlastDock, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(2);
        EntityId hero = TestUnits.Of(host, SideId.Orange).Single(unit => unit.Definition == HeroIds.Bulwark).Id;
        host.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, TestUnits.Of(host, SideId.Orange).Single(unit => unit.Id == hero).Position.ToGodot() + new Vector3(3f, 0f, 0f));
        host.RunTicks(1);
        byte[] ready = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.SecondCombat)).Succeeded).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat)).Succeeded).IsTrue();
        host.RunTicks(2);
        byte[] cast = LanTestHelper.SerializeLastTickForGuest(host);
        MatchStaging.Damage(host, hero, 10000);
        host.RunTicks(1);
        byte[] dead = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, ready);
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.HandleHotkey(Key.H, shiftHeld: false, guest);
        AssertThat(input.Selection.SelectedUnits.Single().Id).IsEqual(hero);

        input.HandleHotkey(Key.X, shiftHeld: false, guest);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.CastAbility);
        AssertThat((AbilitySlot)received.Value).IsEqual(AbilitySlot.SecondCombat);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, cast);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat).CooldownText).IsEqual("25");
        AssertThat(guest.TryGetUnit(hero, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.IsWallShown).IsTrue();

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, dead);
        AssertThat(guest.TryGetBuilding(dock, out Building? home)).IsTrue();
        input.Selection.SelectSingleBuilding(home!);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.HeroHomeText).IsEqual("Bulwark comes back in 60 s");
        AssertThat(panel.ReviveCostRow.AmountText(ShippedGoods.Metal)).IsEqual("16");

        received = null;
        panel.ReviveButton.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.ReviveHero);
        AssertThat(received.Target).IsEqual(dock);
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }
}
