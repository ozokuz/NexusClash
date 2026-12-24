using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Units;

/// <summary>Units with other mixes of abilities than today's Worker and Combat robot: each takes the Orders its abilities allow, one at a time.</summary>
public sealed class UnitAbilityTests
{
    private const int Magazine = 6;

    /// <summary>Gathers Ore and nothing else, and does nothing else.</summary>
    private static readonly DefinitionId _miner = new("test_miner");

    /// <summary>Only builds.</summary>
    private static readonly DefinitionId _builder = new("test_builder");

    /// <summary>Gathers every Raw resource and shoots, picking targets by itself.</summary>
    private static readonly DefinitionId _ranger = new("test_ranger");

    /// <summary>Units whose weapon fires Ore Rearm at it.</summary>
    private static readonly DefinitionId _oreArsenal = new("test_ore_arsenal");

    private static readonly Vector3 _stationAt = Vector3.Zero;

    [Fact]
    public void AUnitThatGathersOneRawResourceDeliversItAndIsRefusedAtAnotherStation()
    {
        Match match = NewMatch();
        EntityId oreStation = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, _stationAt);
        EntityId woodStation = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(0f, 0f, 8f));
        match.AddDeposit(ShippedGoods.Ore, new Vector3(5f, 0f, 0f), 100);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(5f, 0f, 8f), 100);
        EntityId miner = match.SpawnUnit(SideId.Cyan, _miner, new Vector3(-4f, 0f, 2f));
        int before = TestMatches.GoodsOf(match, SideId.Cyan).Ore;

        Assert.Equal(OrderRejection.CannotGatherGood, TestOrders.For(match, MatchOrderKind.AssignWorker, [miner], woodStation).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [miner], oreStation).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan).Ore == before + 4, 20f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AQueuedAssignToAStationOfAGoodItCannotGatherIsRefused(bool busy)
    {
        Match match = NewMatch();
        EntityId woodStation = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(5f, 0f, 0f), 100);
        EntityId miner = match.SpawnUnit(SideId.Cyan, _miner, new Vector3(-4f, 0f, 2f));
        if (busy)
        {
            Assert.True(TestOrders.Move(match, [miner], new Vector3(-8f, 0f, 8f)).Succeeded);
        }

        OrderOutcome outcome = TestOrders.Queue(match, MatchOrderKind.AssignWorker, [miner], woodStation);

        Assert.Equal((0, 1, OrderRejection.CannotGatherGood), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.Equal(0, match.GetUnit(miner).Queue.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AQueuedRearmAtABuildingWithoutItsWeaponsGoodIsRefused(bool busy)
    {
        Match match = NewMatch();
        EntityId arsenal = match.AddBuilding(SideId.Cyan, _oreArsenal, _stationAt);
        EntityId ranger = match.SpawnUnit(SideId.Cyan, _ranger, new Vector3(-4f, 0f, 2f));
        match.SetAmmo(ranger, 1);
        if (busy)
        {
            Assert.True(TestOrders.Move(match, [ranger], new Vector3(-8f, 0f, 8f)).Succeeded);
        }

        OrderOutcome outcome = TestOrders.Queue(match, MatchOrderKind.Rearm, [ranger], arsenal);

        Assert.Equal((0, 1, OrderRejection.NotAMunitionsFactory), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.Equal(0, match.GetUnit(ranger).Queue.Count);
    }

    [Fact]
    public void AUnitThatOnlyBuildsFinishesAConstructionSite()
    {
        Match match = NewMatch();
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(4f, 0f, 4f), underConstruction: true);
        EntityId builder = match.SpawnUnit(SideId.Cyan, _builder, new Vector3(-2f, 0f, 0f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [builder], site).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 20f));
        Assert.True(match.IsUnitIdle(builder));
    }

    [Theory]
    [InlineData("test_builder", MatchOrderKind.AssignWorker, OrderRejection.CannotGather)]
    [InlineData("test_builder", MatchOrderKind.DeliverCargo, OrderRejection.CannotGather)]
    [InlineData("test_miner", MatchOrderKind.Build, OrderRejection.CannotBuild)]
    [InlineData("test_ranger", MatchOrderKind.Build, OrderRejection.CannotBuild)]
    [InlineData("test_miner", MatchOrderKind.Attack, OrderRejection.CannotAttack)]
    [InlineData("test_builder", MatchOrderKind.Attack, OrderRejection.CannotAttack)]
    [InlineData("test_miner", MatchOrderKind.Rearm, OrderRejection.CannotRearm)]
    [InlineData("worker", MatchOrderKind.Rearm, OrderRejection.CannotRearm)]
    public void AnOrderItHasNoAbilityForIsRefusedNamingTheAbility(string definition, MatchOrderKind kind, OrderRejection expected)
    {
        Match match = NewMatch();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, _stationAt);
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(8f, 0f, 8f), underConstruction: true);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-8f, 0f, -8f));
        EntityId unit = match.SpawnUnit(SideId.Cyan, new DefinitionId(definition), new Vector3(-4f, 0f, 2f));
        EntityId target = kind switch
        {
            MatchOrderKind.Build => site,
            MatchOrderKind.Attack => enemy,
            MatchOrderKind.Rearm => EntityId.None,
            _ => station,
        };

        Assert.Equal(expected, TestOrders.For(match, kind, [unit], target).Rejection);
        Assert.Equal(expected, TestOrders.Queue(match, kind, [unit], target).Rejection);
        Assert.True(match.IsUnitIdle(unit));
    }

    [Fact]
    public void AutoRearmNeedsAMagazine()
    {
        Match match = NewMatch();
        EntityId builder = match.SpawnUnit(SideId.Cyan, _builder, new Vector3(-4f, 0f, 2f));
        EntityId ranger = match.SpawnUnit(SideId.Cyan, _ranger, new Vector3(-4f, 0f, 4f));

        OrderOutcome outcome = TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [builder, ranger], true));

        Assert.Equal((1, 1, OrderRejection.CannotRearm), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.True(match.GetUnit(ranger).Weapon!.AutoRearm);
    }

    [Fact]
    public void AMixedSelectionGivesEachUnitTheOrderItCanCarryOut()
    {
        Match match = NewMatch();
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(4f, 0f, 4f), underConstruction: true);
        EntityId builder = match.SpawnUnit(SideId.Cyan, _builder, new Vector3(-2f, 0f, 0f));
        EntityId miner = match.SpawnUnit(SideId.Cyan, _miner, new Vector3(-2f, 0f, 2f));

        OrderOutcome outcome = TestOrders.For(match, MatchOrderKind.Build, [builder, miner], site);

        Assert.Equal((1, 1, OrderRejection.CannotBuild), (outcome.Accepted, outcome.Refused, outcome.Rejection));
        Assert.Equal(site, match.GetUnit(builder).Builder!.ConstructionSite);
        Assert.True(match.IsUnitIdle(miner));
    }

    [Fact]
    public void AGatheringUnitHoldsItsFireUntilItsGatheringOrderEnds()
    {
        Match match = NewMatch();
        EntityId ranger = GatheringRanger(match);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(5f, 0f, 4f));

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Equal(Magazine, match.GetUnit(ranger).Weapon!.Ammo);

        Assert.True(TestOrders.Move(match, [ranger], match.GetUnit(ranger).Position + new Vector3(0f, 0f, 1f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(enemy).Hp < match.GetUnit(enemy).MaxHp, 5f));
        Assert.False(match.IsUnitIdle(ranger));
    }

    [Fact]
    public void AnAttackOrderReplacesGatheringAndUsesTheMagazine()
    {
        Match match = NewMatch();
        EntityId ranger = GatheringRanger(match);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(ranger).Gathering!.CargoAmount >= 2, 10f));
        int cargo = match.GetUnit(ranger).Gathering!.CargoAmount;
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(5f, 0f, 5f));

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [ranger], enemy).Succeeded);

        UnitState unit = match.GetUnit(ranger);
        Assert.Equal(GatheringPhase.Idle, unit.Gathering!.Phase);
        Assert.True(unit.Gathering.Station.IsNone);
        Assert.Equal(cargo, unit.Gathering.CargoAmount);
        Assert.Equal(CombatOrder.Attacking, unit.Weapon!.Order);
        Assert.Equal(UnitActivityKind.Attacking, ViewOf(match, ranger).Detail!.Activity.Kind);

        // Its shots run the Magazine empty; with Auto-rearm off it then stands, keeping its cargo.
        Assert.True(TestMatches.RunUntil(match, () => unit.Weapon.Ammo == 0, 10f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(CombatStop.MagazineEmpty, unit.Weapon.Stop);
        Assert.Equal(match.GetUnit(enemy).MaxHp - (Magazine * 10), match.GetUnit(enemy).Hp);
        Assert.True(match.IsUnitIdle(ranger));
    }

    [Fact]
    public void AGatheringOrderReplacesAnAttackAndARearmReplacesGathering()
    {
        Match match = NewMatch();
        EntityId ranger = GatheringRanger(match);
        EntityId station = match.GetUnit(ranger).Gathering!.Station;
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(5f, 0f, 5f));
        EntityId munitions = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, new Vector3(-8f, 0f, -8f));
        UnitState unit = match.GetUnit(ranger);

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [ranger], enemy).Succeeded);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [ranger], station).Succeeded);
        Assert.Equal(CombatOrder.Idle, unit.Weapon!.Order);
        Assert.False(unit.Weapon.Target.IsLive);
        Assert.True(unit.IsWorking);

        match.SetAmmo(ranger, 1);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ammo: 20));
        Assert.True(TestOrders.For(match, MatchOrderKind.Rearm, [ranger]).Succeeded);
        Assert.False(unit.IsWorking);
        Assert.Equal(munitions, unit.Weapon.RearmStation);
        Assert.True(TestMatches.RunUntil(match, () => unit.Weapon.IsMagazineFull, 20f));
    }

    [Fact]
    public void OrdersOfDifferentAbilitiesQueueOneAfterAnother()
    {
        Match match = NewMatch();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(5f, 0f, 0f), 100);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(3f, 0f, 6f));
        EntityId ranger = match.SpawnUnit(SideId.Cyan, _ranger, new Vector3(-3f, 0f, 4f));
        match.SetAmmo(ranger, Magazine);

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [ranger], enemy).Succeeded);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.AssignWorker, [ranger], station).Succeeded);
        TestMatches.RunTicks(match, 5);
        Assert.False(match.GetUnit(ranger).IsWorking);

        TestDamage.Destroy(match, enemy);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(ranger).Gathering!.Phase == GatheringPhase.Gathering, 10f));
    }

    [Fact]
    public void EnemiesFireByThemselvesOnlyAtUnitsThatPickTargets()
    {
        Match match = NewMatch();
        EntityId shooter = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(0f, 0f, 0f));
        match.SetAmmo(shooter, 24);
        EntityId builder = match.SpawnUnit(SideId.Cyan, _builder, new Vector3(2f, 0f, 0f));
        EntityId ranger = match.SpawnUnit(SideId.Cyan, _ranger, new Vector3(5f, 0f, 0f));

        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.Equal(match.GetUnit(builder).MaxHp, match.GetUnit(builder).Hp);
        Assert.True(match.GetUnit(ranger).Hp < match.GetUnit(ranger).MaxHp);
    }

    [Fact]
    public void AKeyframeRestoresEveryMixOfAbilitiesAndPlaysOnTheSame()
    {
        Match uninterrupted = Busy();
        TestMatches.RunTicks(uninterrupted, 150);

        Match match = Busy();
        TestMatches.RunTicks(match, 60);
        Match fresh = Busy();
        fresh.RestoreKeyframe(match.CaptureKeyframe());

        Assert.Equal(match.ComputeStateHash(), fresh.ComputeStateHash());
        Assert.Equal(match.Units.Select(Abilities), fresh.Units.Select(Abilities));
        Assert.Contains(fresh.Units, unit => unit.IsWorking && unit.Weapon != null);
        TestMatches.RunTicks(fresh, 90);
        Assert.Equal(uninterrupted.ComputeStateHash(), fresh.ComputeStateHash());

        static (DefinitionId, GatheringPhase?, BuilderPhase?, CombatOrder?, int?) Abilities(UnitState unit) =>
            (unit.Definition, unit.Gathering?.Phase, unit.Builder?.Phase, unit.Weapon?.Order, unit.Weapon?.Ammo);
    }

    [Fact]
    public void TheViewShowsEachAbilityAndCrossesTheWire()
    {
        Match match = Busy();
        TestMatches.RunTicks(match, 30);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));

        MatchView decoded = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;

        Assert.Equal(view.Units, decoded.Units);
        UnitDetail miner = decoded.Units.Single(unit => unit.Definition == _miner).Detail!;
        Assert.True(miner is { Gathering: not null, Building: null, CombatOrder: null, Ammo: null, HasMagazine: false });
        UnitDetail builder = decoded.Units.Single(unit => unit.Definition == _builder).Detail!;
        Assert.True(builder is { Gathering: null, Building: not null, CombatOrder: null });
        UnitDetail ranger = decoded.Units.Single(unit => unit.Definition == _ranger).Detail!;
        Assert.True(ranger is { Gathering: not null, Building: null, CombatOrder: not null, Ammo: Magazine, MagazineCapacity: Magazine });
    }

    private static UnitView ViewOf(Match match, EntityId unit)
    {
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Cyan)).TryGetUnit(unit, out UnitView view));
        return view;
    }

    /// <summary>A Ranger with a full Magazine, gathering Wood.</summary>
    private static EntityId GatheringRanger(Match match)
    {
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _stationAt);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(5f, 0f, 0f), 100);
        EntityId ranger = match.SpawnUnit(SideId.Cyan, _ranger, new Vector3(3f, 0f, 2f));
        match.SetAmmo(ranger, Magazine);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [ranger], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(ranger).Gathering!.Phase == GatheringPhase.Gathering, 10f));
        return ranger;
    }

    /// <summary>A gathering Ranger, a Miner with nothing to do, a Builder at work and a Combat robot shooting at an enemy Worker.</summary>
    private static Match Busy()
    {
        Match match = NewMatch();
        GatheringRanger(match);
        match.SpawnUnit(SideId.Cyan, _miner, new Vector3(-6f, 0f, 2f));
        EntityId site = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-6f, 0f, 8f), underConstruction: true);
        EntityId builder = match.SpawnUnit(SideId.Cyan, _builder, new Vector3(-8f, 0f, 2f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [builder], site).Succeeded);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(-6f, 0f, -8f));
        EntityId shooter = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f, 0f, -8f));
        match.SetAmmo(shooter, 24);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [shooter], enemy).Succeeded);
        return match;
    }

    private static Match NewMatch()
    {
        MatchDefinitions shipped = TestMatches.Definitions();
        UnitRecord body = shipped.GetUnit(TestMatches.Worker) with { Gathering = null, CanBuild = false, Weapon = null };
        GatheringRecord gathering = shipped.GetUnit(TestMatches.Worker).Gathering!;
        List<UnitRecord> added =
        [
            body with { Id = _miner, Gathering = gathering with { Goods = [ShippedGoods.Ore], CarryCapacity = 4, FillSeconds = 2f } },
            body with { Id = _builder, CanBuild = true },
            body with
            {
                Id = _ranger,
                Gathering = gathering,
                Weapon = new WeaponRecord
                {
                    Damage = 10, Interval = 1f, Range = 6f, PicksTargets = true, Magazine = new MagazineRecord(Magazine, ShippedGoods.Ammo),
                },
            },
        ];
        MatchDefinitions definitions = shipped.With(
            units: [.. shipped.Units, .. added],
            buildings: [.. shipped.Buildings, shipped.GetBuilding(TestMatches.Shed) with { Id = _oreArsenal, RearmGood = ShippedGoods.Ore }]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(32f, 32f) };
        return new Match(settings, definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
    }
}
