using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>
/// A sixth Good, Alloy, added to the test match by its records alone: a match starts with it, spends,
/// produces and refunds it, restores it from a keyframe, sends it to a Guest and fires it from weapons.
/// </summary>
public sealed class AddedGoodTests
{
    private const int StartingAlloy = 60;

    private static readonly DefinitionId _alloy = new("alloy");
    private static readonly DefinitionId _foundry = new("test_foundry");
    private static readonly DefinitionId _alloyTurret = new("test_alloy_turret");
    private static readonly DefinitionId _arsenal = new("test_arsenal");
    private static readonly DefinitionId _lancerYard = new("test_lancer_yard");
    private static readonly DefinitionId _lancer = new("test_lancer");
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Fact]
    public void AMatchStartsWithTheAddedGood()
    {
        Match match = MatchWithAlloy();

        Assert.Equal(StartingAlloy, AlloyOf(match, SideId.Cyan));
        Assert.Equal(StartingAlloy, AlloyOf(match, SideId.Orange));
    }

    [Fact]
    public void PlacingABuildingSpendsItAndRemovingTheSiteRefundsIt()
    {
        Match match = MatchWithAlloy();

        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, _foundry, _open);
        Assert.True(placed.Succeeded);
        Assert.Equal(StartingAlloy - 24, AlloyOf(match, SideId.Cyan));

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, placed.Created).Succeeded);
        Assert.Equal(StartingAlloy, AlloyOf(match, SideId.Cyan));
    }

    [Fact]
    public void RemovingAFinishedBuildingRefundsHalfOfIt()
    {
        Match match = MatchWithAlloy();
        EntityId turret = match.AddBuilding(SideId.Cyan, _alloyTurret, _open);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, turret).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(turret, out _), 10f));
        Assert.Equal(StartingAlloy + 5, AlloyOf(match, SideId.Cyan));
    }

    [Fact]
    public void ABuildingItCannotPayForIsRefused()
    {
        Match match = MatchWithAlloy();
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_alloy, 23), new GoodAmount(ShippedGoods.Wood, 500)]);

        Assert.Equal(OrderRejection.NotAffordable, TestMatches.Place(match, SideId.Cyan, _foundry, _open).Rejection);
        Assert.Equal(23, AlloyOf(match, SideId.Cyan));
    }

    [Fact]
    public void AFactoryProducesItAndAProductionBuildingSpendsIt()
    {
        Match match = MatchWithAlloy();
        match.AddBuilding(SideId.Cyan, _foundry, _open);
        EntityId lancerYard = match.AddBuilding(SideId.Cyan, _lancerYard, new Vector3(-6f, 0f, -6f));

        Assert.True(TestMatches.RunUntil(match, () => AlloyOf(match, SideId.Cyan) > StartingAlloy, 5f));
        Assert.Equal(StartingAlloy + 3, AlloyOf(match, SideId.Cyan));

        Assert.True(TestOrders.Enqueue(match, SideId.Cyan, lancerYard, _lancer).Succeeded);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(StartingAlloy + 3 - 7, AlloyOf(match, SideId.Cyan));
    }

    [Fact]
    public void AKeyframeRestoresIt()
    {
        Match match = MatchWithAlloy();
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, _alloy, 9);
        ulong hash = match.ComputeStateHash();
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        Match restored = MatchWithAlloy();
        Assert.NotEqual(hash, restored.ComputeStateHash());
        restored.RestoreKeyframe(keyframe);

        Assert.Equal(hash, restored.ComputeStateHash());
        Assert.Equal(StartingAlloy + 9, AlloyOf(restored, SideId.Cyan));
        Assert.Equal(StartingAlloy, AlloyOf(restored, SideId.Orange));
    }

    [Fact]
    public void AGuestReceivesIt()
    {
        Match match = MatchWithAlloy();
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, _alloy, 9);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Orange));

        MatchView received = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;

        GoodAmounts goods = received.Sides.Single(side => side.Side == SideId.Orange).Goods!.Value;
        Assert.Equal(StartingAlloy + 9, goods[_alloy]);
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Orange), goods);
    }

    [Fact]
    public void ATurretThatFiresItSpendsItAndLeavesTheAmmo()
    {
        Match match = MatchWithAlloy();
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_alloy, 2), new GoodAmount(ShippedGoods.Ammo, 50)]);
        EntityId turret = match.AddBuilding(SideId.Cyan, _alloyTurret, Vector3.Zero);
        match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(4f, 0f, 0f));

        List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 6 * TickRate.TicksPerSecond);

        Assert.Equal(2, CombatTestMatches.ShotsBy(events, turret));
        Assert.Equal(0, AlloyOf(match, SideId.Cyan));
        Assert.Equal(50, CombatTestMatches.AmmoOf(match, SideId.Cyan));
    }

    [Fact]
    public void AUnitThatFiresItRearmsWithItAtTheBuildingThatHandsItOut()
    {
        Match match = MatchWithAlloy();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 50);
        EntityId munitions = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 5f));
        match.AddBuilding(SideId.Cyan, _arsenal, new Vector3(0f, 0f, -9f));
        EntityId lancer = match.SpawnUnit(SideId.Cyan, _lancer, new Vector3(0f, 0f, 1f));

        Assert.False(TestOrders.For(match, MatchOrderKind.Rearm, [lancer], munitions).Succeeded);
        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [lancer]).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(lancer).Weapon!.IsMagazineFull, 15f));

        Assert.Equal(StartingAlloy - 8, AlloyOf(match, SideId.Cyan));
        Assert.Equal(50, CombatTestMatches.AmmoOf(match, SideId.Cyan));
    }

    [Fact]
    public void UnitsThatFireDifferentGoodsEachRearmAtTheBuildingThatHandsOutTheirs()
    {
        Match match = MatchWithAlloy();
        CombatTestMatches.AddAmmo(match, SideId.Cyan, 50);
        EntityId munitions = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(0f, 0f, 8f));
        EntityId arsenal = match.AddBuilding(SideId.Cyan, _arsenal, new Vector3(0f, 0f, -8f));

        // Each stands beside the other's building.
        EntityId lancer = match.SpawnUnit(SideId.Cyan, _lancer, new Vector3(0f, 0f, 5f));
        EntityId robot = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(0f, 0f, -5f));

        Assert.Equal(2, TestOrders.For(match, MatchOrderKind.Rearm, [lancer, robot]).Accepted);
        Assert.Equal(arsenal, match.GetUnit(lancer).Weapon!.RearmStation);
        Assert.Equal(munitions, match.GetUnit(robot).Weapon!.RearmStation);
        Assert.True(TestMatches.RunUntil(
            match, () => match.GetUnit(lancer).Weapon!.IsMagazineFull && match.GetUnit(robot).Weapon!.IsMagazineFull, 20f));

        Assert.Equal(StartingAlloy - 8, AlloyOf(match, SideId.Cyan));
        Assert.Equal(50 - match.GetUnit(robot).Weapon!.MagazineCapacity, CombatTestMatches.AmmoOf(match, SideId.Cyan));
    }

    [Fact]
    public void ChecksAndChargesOfGoodsAllocateNothing()
    {
        ILogistics goods = MatchWithAlloy().Goods;
        GoodsContext context = GoodsContext.SideWide;
        GoodAmounts cost = [new GoodAmount(ShippedGoods.Wood, 1), new GoodAmount(_alloy, 1)];
        SpendAndRefund(goods, context, cost);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            SpendAndRefund(goods, context, cost);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void SpendAndRefund(ILogistics goods, GoodsContext context, GoodAmounts cost)
    {
        bool charged = goods.CanAfford(SideId.Cyan, context, cost)
            && goods.TryCharge(SideId.Cyan, context, cost)
            && goods.Available(SideId.Cyan, context, _alloy) > 0
            && goods.TryCharge(SideId.Cyan, context, _alloy, 1);
        if (charged)
        {
            goods.Deposit(SideId.Cyan, context, cost);
            goods.Deposit(SideId.Cyan, context, _alloy, 1);
        }
    }

    private static int AlloyOf(Match match, SideId side) => TestMatches.GoodsOf(match, side)[_alloy];

    /// <summary>
    /// The test match with Alloy: a Foundry (100 Wood + 24 Alloy; 2 Ore → 3 Alloy, 2 s), a Turret firing Alloy
    /// (10 Alloy), an Arsenal that Rearms with it, a Lancer yard that makes only the Lancer, and the Lancer (7 Alloy, a Magazine of 8 Alloy, spawning empty).
    /// </summary>
    private static Match MatchWithAlloy()
    {
        MatchDefinitions shipped = TestMatches.Definitions();
        MatchDefinitions definitions = shipped.With(
            goods: [.. shipped.Goods, new GoodRecord { Id = _alloy }],
            units: [.. shipped.Units, shipped.GetUnit(TestMatches.CombatRobot) with
            {
                Id = _lancer, BuildCost = [new GoodAmount(_alloy, 7)],
                Weapon = shipped.GetUnit(TestMatches.CombatRobot).Weapon! with { Magazine = new MagazineRecord(8, _alloy) },
            }],
            buildings:
            [
                .. shipped.Buildings,
                shipped.GetBuilding(TestMatches.RobotFactory) with { Id = _lancerYard, Produces = [_lancer] },
                shipped.GetBuilding(TestMatches.MetalFactory) with
                {
                    Id = _foundry, Cost = [new GoodAmount(ShippedGoods.Wood, 100), new GoodAmount(_alloy, 24)],
                },
                shipped.GetBuilding(TestMatches.Turret) with { Id = _alloyTurret, Cost = [new GoodAmount(_alloy, 10)], WeaponGood = _alloy },
                shipped.GetBuilding(TestMatches.Shed) with { Id = _arsenal, RearmGood = _alloy },
            ],
            recipes:
            [
                .. shipped.Recipes,
                new FactoryRecipeRecord
                {
                    Factory = _foundry, OutputGood = _alloy, OutputAmount = 3, CycleSeconds = 2f, Inputs = [new GoodAmount(ShippedGoods.Ore, 2)],
                },
            ],
            factions:
            [
                shipped.Factions[0] with
                {
                    Buildings = [.. shipped.Factions[0].Buildings, _foundry, _alloyTurret, _arsenal],
                    OpeningGoods = [.. shipped.Factions[0].OpeningGoods, new GoodAmount(_alloy, StartingAlloy)],
                },
            ]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(32f, 32f) };
        return new Match(settings, definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
    }
}
