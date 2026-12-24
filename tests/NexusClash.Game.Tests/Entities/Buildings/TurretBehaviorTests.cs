using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>A Turret's status line reads what the local viewer's view shows of it.</summary>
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
}
