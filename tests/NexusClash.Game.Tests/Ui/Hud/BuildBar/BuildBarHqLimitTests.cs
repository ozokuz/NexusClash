using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Kit;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.BuildBar;

/// <summary>
/// The HQ is on the build bar, and its card is unavailable while the Side already has two HQs or
/// HQ Construction sites.
/// </summary>
[TestSuite]
public sealed class BuildBarHqLimitTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TheHqCardIsUnavailableWhileTheSideHasTwoHqsOrSites()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController hud = nav.Hud!;
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(1000, 1000, 1000, 1000, 1000));
            hud.RefreshBuildMenuVisuals();

            BuildCard hqCard = hud.BuildBar.CardFor(BuildingIds.Hq)!;
            AssertThat(hqCard).IsNotNull();
            AssertThat(hqCard.Badge.Key).IsEqual("8");
            AssertThat(hqCard.IsAvailable).IsTrue();
            AssertThat(hqCard.IsAffordable).IsTrue();

            Vector3 spot = UiTestHelper.FindSpot(match, BuildingIds.Hq, Vector3.Zero);
            Building site = ArenaBuilder.CreateBuildingNode(
                "SecondHqSite", spot, SideId.Cyan, BuildingIds.Hq, match.Config, match.BuildingsContainer!,
                startUnderConstruction: true);
            match.RegisterBuilding(site);
            hud.RefreshBuildMenuVisuals();

            AssertThat(hqCard.IsAvailable).IsFalse();
            TooltipContent tooltip = BuildBarView.TooltipFor(BuildingIds.Hq, match.GoodsOf(SideId.Cyan), hqCard);
            AssertThat(tooltip.Warning).Contains("limit");
            AssertThat(hud.BuildBar.CardFor(BuildingIds.Turret)!.IsAvailable).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
