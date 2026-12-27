using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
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
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest aims at an enemy Unit and makes a choice; the Host gets both as they were given and carries them out.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanCastTests
{
    private Node3D? _sceneHost;
    private IDisposable? _caster;

    [BeforeTest]
    public void SetUp() => _caster = TestCasterHero.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _caster?.Dispose();
    }

    [TestCase]
    public void AGuestCastsOnAnEnemyUnitAndWithAChoice()
    {
        // The Guest's Orders are taken from its wire, then given to the same match on the Host.
        (MatchController before, EntityId hero, EntityId enemy) = StageOnHost();
        byte[] ready = LanTestHelper.SerializeLastTickForGuest(before);
        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, ready);
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.HandleHotkey(Key.H, addHeld: false, guest);

        input.HandleHotkey(GameActions.HeroSecondCombat, addHeld: false, guest);
        AssertThat(guest.TryGetUnit(enemy, out Unit? drawn)).IsTrue();
        input.ConfirmAim(drawn, Vector3.Zero, Vector2.Zero);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        MatchOrder onEnemy = received!;
        AssertThat((onEnemy.Slot, onEnemy.Target)).IsEqual((AbilitySlot.SecondCombat, enemy));

        received = null;
        input.HandleHotkey(GameActions.HeroSupport, addHeld: false, guest);
        input.HandleHotkey(GameActions.OfChoice(2)!, addHeld: false, guest);
        AssertThat(guest.TryGetUnit(hero, out Unit? caster)).IsTrue();
        input.ConfirmAim(null, caster!.GlobalPosition + new Vector3(4f, 0f, 0f), Vector2.Zero);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        MatchOrder withChoice = received!;
        AssertThat((withChoice.Slot, withChoice.Choice)).IsEqual((AbilitySlot.Support, 2));

        (MatchController host, EntityId again, EntityId target) = StageOnHost();
        AssertThat((again, target)).IsEqual((hero, enemy));
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, onEnemy).Succeeded).IsTrue();
        AssertThat(host.LastView!.Units.Single(unit => unit.Id == enemy).Conditions.HasFlag(UnitConditionFlags.Pulled)).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, withChoice).Succeeded).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, withChoice with { Value = (int)AbilitySlot.Support }).Rejection).IsEqual(OrderRejection.AbilityNotReady);
    }

    /// <summary>A Host's match in which the Guest's Hero stands next to an enemy.</summary>
    private (MatchController Host, EntityId Hero, EntityId Enemy) StageOnHost()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500));
        LanTestHelper.PlaceOperational(host, SideId.Orange, HeroIds.SwitchRoom, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(2);
        UnitState hero = TestUnits.Of(host, SideId.Orange).Single(unit => unit.Definition == HeroIds.Foreman);
        EntityId enemy = host.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, hero.Position.ToGodot() + new Vector3(3f, 0f, 0f)).Id;
        host.RunTicks(1);
        return (host, hero.Id, enemy);
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }
}
