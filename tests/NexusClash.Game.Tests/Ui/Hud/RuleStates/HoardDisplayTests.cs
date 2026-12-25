using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.RuleStates;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.RuleStates;

/// <summary>A Hoard's level on the HUD, around the HQ and on prices, for its own player and for an enemy over LAN.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HoardDisplayTests
{
    private IDisposable _rules = null!;
    private Node3D? _host;

    [BeforeTest]
    public void SetUp() => _rules = HoardRules.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules.Dispose();
    }

    private NavSceneRoot Start()
    {
        SceneRoutes.UseMatchSettings(HoardRules.Settings());
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        return nav;
    }

    private static void Store(NavSceneRoot nav, GoodAmounts goods)
    {
        MatchStaging.SetGoods(nav.MatchController, SideId.Cyan, goods);
        nav.MatchController.RunTicks(1);
        nav.Hud!.RuleStates.Refresh();
        nav.Hud.RefreshBuildMenuVisuals();
    }

    /// <summary>How many of the HQ's levels show, which must be the first ones.</summary>
    private static int StepsShown(Building hq)
    {
        bool[] shown = [.. Enumerable.Range(1, 6).Select(i => hq.GetNode<Node3D>($"OperationalVisuals/Hoard/Level{i}").Visible)];
        int count = shown.Count(visible => visible);
        AssertThat(shown.Take(count).All(visible => visible)).IsTrue();
        return count;
    }

    [TestCase]
    public void ThePlayerSeesTheLevelWhatIsInItAndItsTreasureRiseAndFall()
    {
        NavSceneRoot nav = Start();
        foreach ((int wood, int level, int next) in new[] { (39, 0, 40), (95, 2, 120), (240, 6, 240), (41, 1, 80) })
        {
            Store(nav, ShippedGoods.Of(wood: wood));

            RuleStateEntry entry = nav.Hud!.RuleStates.Own.Single();
            AssertThat(entry.DetailText).IsEqual($"Level {level} of 6\n{wood}/{next} Hoard");
            AssertThat(StepsShown(nav.MatchController.GetHq(SideId.Cyan)!)).IsEqual(level);
        }

        AssertThat(nav.Hud!.RuleStates.Own[0].Tooltip().Body).IsEqual("For each level its Units deal 5% more damage and take 4% less.");
    }

    [TestCase]
    public void APriceSaysWhatPayingItDoesToTheLevel()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        int wood = match.Config.GetBuildingCost(BuildingIds.WoodStation)[ShippedGoods.Wood];
        int ore = match.Config.GetBuildingCost(BuildingIds.WoodStation)[ShippedGoods.Ore];
        string? Said() => BuildBarView.TooltipFor(BuildingIds.WoodStation, match.LastView!.SideOf(SideId.Cyan)!.Goods, nav.Hud).CostEffect;

        // One more than a level after paying, then one less.
        Store(nav, ShippedGoods.Of(wood: wood + 80, ore: ore));
        int from = Math.Min((wood + ore + 80) / 40, 6);
        AssertThat(Said()).IsEqual(from > 2 ? $"Hoard drops from level {from} to 2" : "Hoard stays at level 2");
        Store(nav, ShippedGoods.Of(wood: wood + 79, ore: ore));
        AssertThat(Said()).IsEqual($"Hoard drops from level {Math.Min((wood + ore + 79) / 40, 6)} to 1");
        Store(nav, ShippedGoods.Of(wood: wood + 300, ore: ore));
        AssertThat(Said()).IsEqual("Hoard stays at level 6");
        Store(nav, ShippedGoods.Of(wood: wood - 1, ore: ore));
        AssertThat(Said()).IsEmpty();

        // A hotkey skips the tooltip, so placing says it as well.
        Store(nav, ShippedGoods.Of(wood: wood + 300, ore: ore));
        nav.Hud!.BuildBar.CardFor(BuildingIds.WoodStation)!.Button.InvokeClick();
        AssertThat(nav.Hud.PlacementHint.ActionText).IsEqual($"{PlacementHintChip.ReadyText} · Hoard stays at level 6");
    }

    [TestCase]
    public void AGuestSeesTheHostsLevelAndTreasureButNotItsGoods()
    {
        MatchSettings settings = HoardRules.Settings() with { Seats = MatchSeats.HostVsGuest };
        NavSceneRoot hostScene = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D host, settings, SideId.Orange);
        _host = host;
        Vector3 beside = hostScene.MatchController.GetHq(SideId.Cyan)!.GlobalPosition + new Vector3(6f, 0f, 0f);
        Store(hostScene, ShippedGoods.Of(wood: 95));
        byte[] unseen = LanTestHelper.SerializeLastTickForGuest(hostScene.MatchController);
        hostScene.MatchController.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, beside);
        hostScene.MatchController.RunTicks(1);
        byte[] seen = LanTestHelper.SerializeLastTickForGuest(hostScene.MatchController);

        LanTestHelper.CleanupLanAndUi(_host);
        NavSceneRoot guest = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D created, settings, SideId.Orange);
        _host = created;
        RuleStatesView view = guest.Hud!.RuleStates;
        LanTestHelper.ApplySerializedSnapshot(guest.MatchController.LanSync!, unseen);
        view.Refresh();
        AssertThat(view.Others.Single().DetailText).IsEqual("Level 2 of 6");
        AssertThat(guest.MatchController.LastView!.SideOf(SideId.Cyan)!.Goods.HasValue).IsFalse();

        LanTestHelper.ApplySerializedSnapshot(guest.MatchController.LanSync!, seen);
        AssertThat(StepsShown(guest.MatchController.GetHq(SideId.Cyan)!)).IsEqual(2);
    }
}
