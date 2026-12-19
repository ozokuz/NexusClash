using GdUnit4;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.World.MapGeneration;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Match;

/// <summary>Core match configuration, SideState cap tracking, and multi-match scene isolation tests.</summary>
[TestSuite]
public sealed class CoreMatchTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void MatchConfigDefaultsMatchUnityAsset()
    {
        MatchConfig config = new();

        AssertThat(config.MapSettings).IsEqual(MatchSettings.Default.Map);
        AssertThat(config.StartingWorkers).IsEqual(4);
        AssertThat(config.MaxRobotsPerSide).IsEqual(24);
        AssertThat(config.StartingStockpile.Wood).IsEqual(40);
        AssertThat(config.StartingStockpile.Ore).IsEqual(20);
        AssertThat(config.StartingStockpile.Crystal).IsEqual(8);
        AssertThat(config.StartingStockpile.Metal).IsEqual(0);
        AssertThat(config.StartingStockpile.Ammo).IsEqual(24);
        AssertThat(config.MovingAvoidancePriority).IsEqual(40);
        AssertThat(config.IdleAvoidancePriority).IsEqual(60);
        AssertThat(config.GroupDestinationSpacing).IsEqual(1.6f);
        AssertThat(config.WoodDepositsPerClusterMax).IsEqual(6);
        AssertThat(config.OreDepositsPerClusterMax).IsEqual(3);
    }

    [TestCase]
    public void SideStateTracksStockpileAndRobotCap()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(wood: 40, ore: 20, crystal: 8, metal: 4, ammo: 24));
        SideState side = new(SideId.Cyan);
        AssertThat(side.Side).IsEqual(SideId.Cyan);
        AssertThat(goods.Available(side.Side, GoodsContext.SideWide).Wood).IsEqual(40);
        AssertThat(side.UsedRobotCap).IsEqual(0);

        bool reserved = side.TryReserveRobotProduction(
            goods, GoodsContext.SideWide, new GoodAmounts(wood: 0, ore: 0, crystal: 2, metal: 4), 24, out RobotProductionBlockReason reason);
        AssertThat(reserved).IsTrue();
        AssertThat(reason).IsEqual(RobotProductionBlockReason.None);
        AssertThat(side.ReservedRobotSlots).IsEqual(1);
        AssertThat(goods.Available(side.Side, GoodsContext.SideWide).Metal).IsEqual(0);
        AssertThat(goods.Available(side.Side, GoodsContext.SideWide).Crystal).IsEqual(6);

        side.ReleaseRobotReservation();
        AssertThat(side.ReservedRobotSlots).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NavSceneAuthorsMatchServicesAndIsolatesSimultaneousMatches()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        Node3D hostA = new() { Name = "MatchIsolationHostA" };
        Node3D hostB = new() { Name = "MatchIsolationHostB" };
        tree.Root.AddChild(hostA);
        tree.Root.AddChild(hostB);
        try
        {
            var navA = NavSceneRoot.Instantiate();
            var navB = NavSceneRoot.Instantiate();

            AssertThat(navA.MatchController).IsNotNull();
            AssertThat(navA.FogOfWar).IsNotNull();
            AssertThat(navA.BotController).IsNotNull();
            AssertThat(navA.PlacementController).IsNotNull();
            AssertThat(navA.PlayerInput).IsNotNull();

            hostA.AddChild(navA);
            hostB.AddChild(navB);

            AssertThat(navA.MatchController.IsInGroup(MatchController.GroupName)).IsTrue();
            AssertThat(navA.FogOfWar.IsInGroup(FogOfWarSystem.GroupName)).IsTrue();
            AssertThat(navB.MatchController.IsInGroup(MatchController.GroupName)).IsTrue();
            AssertThat(navB.FogOfWar.IsInGroup(FogOfWarSystem.GroupName)).IsTrue();

            Robot workerA = navA.MatchController.GetRobots(SideId.Cyan)[0];
            Robot workerB = navB.MatchController.GetRobots(SideId.Cyan)[0];

            AssertThat(MatchController.FindFor(workerA)).IsSame(navA.MatchController);
            AssertThat(MatchController.FindFor(workerB)).IsSame(navB.MatchController);
            AssertThat(FogOfWarSystem.FindFor(workerA)).IsSame(navA.FogOfWar);
            AssertThat(FogOfWarSystem.FindFor(workerB)).IsSame(navB.FogOfWar);
            AssertThat(navA.MatchController).IsNotSame(navB.MatchController);
        }
        finally
        {
            hostA.GetParent()?.RemoveChild(hostA);
            hostA.Free();
            hostB.GetParent()?.RemoveChild(hostB);
            hostB.Free();
        }
    }
}
