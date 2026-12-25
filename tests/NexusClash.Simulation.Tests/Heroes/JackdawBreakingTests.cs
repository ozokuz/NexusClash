using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>Everything Not Nailed Down: Captain Jackdaw Finch breaks an enemy building, what ends that, and what a broken building does.</summary>
public sealed class JackdawBreakingTests
{
    private const AbilitySlot Slot = AbilitySlot.Support;

    private static readonly GutBuilding _gut = ShippedDefinitions.Effect<GutBuilding>(ShippedHeroes.JackdawFinch);

    [Fact]
    public void ABuildingHeFinishesDoesNothingUntilItIsBackAtFullHp()
    {
        (Match match, UnitState hero, BuildingState factory) = With(TestMatches.MetalFactory);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 100, ore: 100, crystal: 100));
        TestHeroes.MustCast(match, hero.Id, Slot, target: factory.Id);
        TestHeroes.RunSeconds(match, _gut.Seconds / 2f);
        Assert.Equal(BuildingConditionFlags.Stripped, ShownToOwner(match, factory));

        TestHeroes.RunSeconds(match, (_gut.Seconds / 2f) + 0.1f);

        Assert.Equal(factory.MaxHp * (1f - _gut.HpShareLost), factory.Hp, 1.5f);
        Assert.Equal(BuildingConditionFlags.Broken, ShownToOwner(match, factory));
        int metal = TestMatches.GoodsOf(match, SideId.Orange).Metal;
        TestHeroes.Kill(match, hero.Id);
        TestHeroes.RunSeconds(match, 10f);
        Assert.Equal(metal, TestMatches.GoodsOf(match, SideId.Orange).Metal);

        Assert.True(TestMatches.RunUntil(match, () => factory.Hp == factory.MaxHp, 300f));
        TestHeroes.RunSeconds(match, 15f);
        Assert.Equal(BuildingConditionFlags.None, ShownToOwner(match, factory));
        Assert.True(TestMatches.GoodsOf(match, SideId.Orange).Metal > metal);
    }

    [Fact]
    public void ABrokenTurretHoldsItsFireAndABrokenStationKeepsItsWorkers()
    {
        (Match match, UnitState hero, BuildingState turret) = With(TestMatches.Turret);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(ammo: 100));
        BuildingState station = match.GetBuilding(match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(20f, 0f, 0f)));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(20f, 0f, 6f), 500);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestHeroes.OrangeWorker, new Vector3(20f, 0f, 4f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station.Id).Succeeded);
        TestHeroes.MustCast(match, hero.Id, Slot, target: turret.Id);
        Assert.True(TestMatches.RunUntil(match, () => turret.Conditions.IsBroken, _gut.Seconds + 1f));
        int hp = hero.Hp;
        TestHeroes.RunSeconds(match, 3f);
        Assert.Equal(hp, hero.Hp);

        station.Conditions.Break();
        station.TakeDamage(50, 0f);
        int wood = TestMatches.GoodsOf(match, SideId.Orange).Wood;
        TestHeroes.RunSeconds(match, 15f);
        Assert.Equal(wood, TestMatches.GoodsOf(match, SideId.Orange).Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Orange).Wood > wood, 120f), "Its Workers left it for good.");
        Assert.False(station.Conditions.IsBroken);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("attack")]
    [InlineData("stun")]
    public void WhatStopsHimLeavesTheBuildingHurtButWorking(string how)
    {
        (Match match, UnitState hero, BuildingState station) = With(TestMatches.Station);
        TestHeroes.MustCast(match, hero.Id, Slot, target: station.Id);
        TestHeroes.RunSeconds(match, _gut.Seconds - 1f);
        Assert.True(station.IsDamaged);

        switch (how)
        {
            case "move":
                Assert.True(TestOrders.Move(match, [hero.Id], hero.Position + new Vector3(0f, 0f, 1f)).Succeeded);
                break;
            case "attack":
                EntityId beside = match.SpawnUnit(SideId.Orange, TestHeroes.OrangeWorker, hero.Position + new Vector3(-1f, 0f, 0f));
                Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], beside).Succeeded);
                break;
            default:
                hero.Conditions.Give(new UnitCondition(UnitConditionKind.Stunned, 0.5f), SideId.Orange);
                break;
        }

        TestHeroes.RunSeconds(match, 0.1f);
        int hp = station.Hp;
        TestHeroes.RunSeconds(match, 2f);
        Assert.True(station.Hp >= hp, "He still takes it apart.");
        Assert.Equal(BuildingConditionFlags.None, ShownToOwner(match, station));
        Assert.True(station.IsOperational);
    }

    [Fact]
    public void AnEnemyBesideHimDoesNotDrawHimAwayFromIt()
    {
        (Match match, UnitState hero, BuildingState station) = With(TestMatches.Station);
        TestHeroes.MustCast(match, hero.Id, Slot, target: station.Id);
        match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, hero.Position + new Vector3(-3f, 0f, 0f));

        TestHeroes.RunSeconds(match, _gut.Seconds + 0.1f);

        Assert.True(station.Conditions.IsBroken);
    }

    [Fact]
    public void ItNeedsAFinishedEnemyBuildingInReachThatIsNoHq()
    {
        (Match match, UnitState hero, BuildingState station) = With(TestMatches.Station);
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, 4f), underConstruction: true);
        EntityId own = match.AddBuilding(SideId.Cyan, ShippedBlackquill.CrowsNest, new Vector3(0f, 0f, -4f));
        EntityId far = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(-8f, 0f, 0f));
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(-8f, 0f, 10f));

        OrderRejection Refused(EntityId target) => TestHeroes.Cast(match, hero.Id, Slot, target: target).Rejection;
        Assert.Equal(OrderRejection.InvalidTarget, Refused(site));
        Assert.Equal(OrderRejection.InvalidTarget, Refused(hq));
        Assert.Equal(OrderRejection.FriendlyTarget, Refused(own));
        Assert.Equal(OrderRejection.OutOfCastRange, Refused(far));
        TestHeroes.MustCast(match, hero.Id, Slot, target: station.Id);
        Assert.Equal(OrderRejection.AbilityNotReady, Refused(station.Id));
    }

    private static (Match Match, UnitState Hero, BuildingState Building) With(DefinitionId building)
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id);
        EntityId target = match.AddBuilding(SideId.Orange, building, new Vector3(4f, 0f, 0f));
        return (match, match.GetUnit(match.SpawnUnit(SideId.Cyan, ShippedHeroes.JackdawFinch, new Vector3(0.5f, 0f, 0f))), match.GetBuilding(target));
    }

    private static BuildingConditionFlags ShownToOwner(Match match, BuildingState building) =>
        Observer.Observe(match, Viewer.Of(building.Side)).Buildings.Single(view => view.Id == building.Id).Conditions;
}
