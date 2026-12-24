using GdUnit4;
using Godot;
using NexusClash.Entities.Units;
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
        AssertThat(config.DefaultFaction.UnitCap).IsEqual(24);
        AssertThat(config.DefaultFaction.OpeningGoods.Wood).IsEqual(40);
        AssertThat(config.DefaultFaction.OpeningGoods.Ore).IsEqual(20);
        AssertThat(config.DefaultFaction.OpeningGoods.Crystal).IsEqual(8);
        AssertThat(config.DefaultFaction.OpeningGoods.Metal).IsEqual(0);
        AssertThat(config.DefaultFaction.OpeningGoods.Ammo).IsEqual(24);
        AssertThat(config.MovingAvoidancePriority).IsEqual(40);
        AssertThat(config.IdleAvoidancePriority).IsEqual(60);
        AssertThat(config.GroupDestinationSpacing).IsEqual(1.6f);
    }

    [TestCase]
    public void SideStateTracksStockpileAndUnitCap()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], ShippedGoods.Records, [ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, metal: 4, ammo: 24), ShippedGoods.Of()]);
        SideState side = new(SideId.Cyan);
        AssertThat(side.Side).IsEqual(SideId.Cyan);
        AssertThat(goods.Available(side.Side, GoodsContext.SideWide).Wood).IsEqual(40);
        AssertThat(side.UsedUnitCap).IsEqual(0);

        // Without a match (a LAN Guest) the reserved slots are the Host's replicated ones.
        side.SetReplicatedReservedUnitSlots(2);
        AssertThat(side.ReservedUnitSlots).IsEqual(2);
        AssertThat(side.UsedUnitCap).IsEqual(2);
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
            AssertThat(navA.PlacementController).IsNotNull();
            AssertThat(navA.PlayerInput).IsNotNull();

            hostA.AddChild(navA);
            hostB.AddChild(navB);

            AssertThat(navA.MatchController.IsInGroup(MatchController.GroupName)).IsTrue();
            AssertThat(navA.FogOfWar.IsInGroup(FogOfWarSystem.GroupName)).IsTrue();
            AssertThat(navB.MatchController.IsInGroup(MatchController.GroupName)).IsTrue();
            AssertThat(navB.FogOfWar.IsInGroup(FogOfWarSystem.GroupName)).IsTrue();

            Unit workerA = navA.MatchController.GetUnits(SideId.Cyan)[0];
            Unit workerB = navB.MatchController.GetUnits(SideId.Cyan)[0];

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
