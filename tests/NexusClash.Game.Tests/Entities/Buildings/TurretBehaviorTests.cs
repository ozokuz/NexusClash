using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>A Turret's status line reads what the local viewer's view shows of it, and its head turns to what it fires at.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TurretBehaviorTests
{
    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        if (_root != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_root);
        }

        _root = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AnAlliedTurretWithAmmoIsReadyNotOutOfAmmo()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Format = MatchFormat.TwoVsTwo, Seats = MatchSeats.DefaultFor(MatchFormat.TwoVsTwo) });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D root);
        _root = root;
        SceneRoutes.SceneChanger = _ => { };
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.SetGoods(SideId.Orange, ShippedGoods.Of(500, 500, 500, 500, 500));
        Building turret = LanTestHelper.PlaceOperationalBuilding(match, SideId.Orange, BuildingIds.Turret,
            match.GetHq(SideId.Orange)!.GlobalPosition + new Vector3(6f, 0f, 2f));
        match.RunTicks(1);

        // Cyan's view holds no Stockpile for its ally's Turret, which has Ammo to fire.
        AssertThat(turret.Shown!.Detail!.Turret!.StockpileAmmo).IsNull();
        AssertThat(turret.Shown.Detail.Turret.OutOfAmmo).IsFalse();
        AssertThat(StatusText.Turret(turret.Shown.Detail.Turret, ShippedGoods.Ammo)).IsEqual("Ready");
    }

    [TestCase("gorrakai", "boulder_tower", "ore")]
    [TestCase("cinderhoard", "ember_spitter", "embers")]
    [TestCase("blackquill", "hook_tower", "metal")]
    [TestCase("combhold", "sting_post", "honey")]
    public void ATowerOfAFactionTurnsItsHeadToItsTargetAndFiresItsGood(string faction, string building, string good)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [new DefinitionId(faction), new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D root);
        _root = root;
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.SetGoods(SideId.Cyan, match.Simulation!.Definitions.GetBuilding(new DefinitionId(building)).Cost);
        Building tower = LanTestHelper.PlaceOperationalBuilding(match, SideId.Cyan, new DefinitionId(building), match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
        match.SetGoods(SideId.Cyan, [new GoodAmount(new DefinitionId(good), 10)]);
        Node3D head = tower.GetNode<Node3D>("OperationalVisuals/Model/Head");

        Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.Worker, tower.GlobalPosition + new Vector3(4f, 0f, -4f));
        match.RunTicks(3 * TickRate.TicksPerSecond);

        // The head's front is +Z, as on every other tower.
        Vector3 way = (enemy.GlobalPosition - tower.GlobalPosition) with { Y = 0f };
        AssertThat(head.GlobalBasis.Z.Normalized().Dot(way.Normalized())).IsGreater(0.99f);
        AssertThat(match.Goods.Available(SideId.Cyan, GoodsContext.SideWide)[new DefinitionId(good)]).IsLess(10);
        AssertThat(enemy.Shown!.Hp).IsLess(enemy.MaxHp);
    }
}
