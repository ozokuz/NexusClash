using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Combhold's buildings does, on the definitions the game ships.</summary>
public sealed class CombholdBuildingTests
{
    [Theory]
    [InlineData("bee_wood_station", "wood")]
    [InlineData("bee_ore_station", "ore")]
    [InlineData("bee_crystal_station", "crystal")]
    public void AStationTakesInWhatItsWorkersGather(string id, string good)
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId station = CombholdStage.Building(match, new DefinitionId(id));
        match.AddDeposit(new DefinitionId(good), new Vector3(0f, 0f, 4f), 50);
        EntityId worker = CombholdStage.Unit(match, ShippedCombhold.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        int load = ShippedDefinitions.Unit(ShippedCombhold.Worker).Gathering!.CarryCapacity;
        CombholdStage.SecondsUntil(match, () => CombholdStage.Goods(match)[new DefinitionId(good)] == load, 25f);
    }

    [Fact]
    public void AHoneyPressTakesInSmallLoadsFromADepositThatLosesNothing()
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId press = CombholdStage.Building(match, ShippedCombhold.HoneyPress);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = CombholdStage.Unit(match, ShippedCombhold.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], press).Succeeded);
        CombholdStage.SecondsUntil(match, () => CombholdStage.Goods(match).Honey > 0, 25f);

        int load = ShippedDefinitions.Building(ShippedCombhold.HoneyPress).StationLoad;
        Assert.InRange(load, 1, ShippedDefinitions.Unit(ShippedCombhold.Worker).Gathering!.CarryCapacity - 1);
        Assert.Equal(load, CombholdStage.Goods(match).Honey);
        Assert.Equal(50, match.GetDeposit(deposit).RemainingYield);
    }

    [Fact]
    public void AFullLoadOfHoneyShowsAsFullWhereverItsCarrierIsSent()
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId press = CombholdStage.Building(match, ShippedCombhold.HoneyPress);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 4f), 50);
        EntityId worker = CombholdStage.Unit(match, ShippedCombhold.Worker, 3f, 2f);
        int own = ShippedDefinitions.Unit(ShippedCombhold.Worker).Gathering!.CarryCapacity;
        int load = ShippedDefinitions.Building(ShippedCombhold.HoneyPress).StationLoad;
        Assert.Equal((0, own), Cargo());

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], press).Succeeded);
        Assert.Equal((0, load), Cargo());
        CombholdStage.SecondsUntil(match, () => match.GetUnit(worker).Gathering!.Phase == GatheringPhase.MovingToStation, 25f);
        Assert.Equal((load, load), Cargo());

        TestOrders.Move(match, [worker], new Vector3(8f, 0f, 8f));
        TestMatches.RunTicks(match, 2);
        Assert.Equal((load, load), Cargo());

        (int Amount, int Capacity) Cargo()
        {
            UnitDetail detail = Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(unit => unit.Id == worker).Detail!;
            return (detail.CargoAmount, detail.CargoCapacity);
        }
    }

    [Theory]
    [InlineData("bee_hq")]
    [InlineData("hex_hive")]
    public void WorkersArriveAtTheHqAndAtAHiveAndSoonerForHoney(string home)
    {
        BuildingRecord building = ShippedDefinitions.Building(new DefinitionId(home));
        ArrivalRecord arrivals = building.Arrivals!;
        float free = arrivals.Seconds;

        Assert.InRange(FirstArrival(honey: 0), free - 0.2f, free + 0.2f);
        Assert.InRange(FirstArrival(arrivals.Price!.Cost.Amount), (free * (1f - arrivals.Price.TimeCut)) - 0.2f, (free * (1f - arrivals.Price.TimeCut)) + 0.2f);

        float FirstArrival(int honey)
        {
            Match match = CombholdStage.OnFlatGround();
            EntityId from = building.IsHq ? match.Buildings[0].Id : CombholdStage.Building(match, building.Id);
            if (building.IsHq)
            {
                Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetPaidArrivals, SideId.Cyan, from, 1).Succeeded);
            }

            TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(honey: honey));

            // Where they come out tells the Hive's from the HQ's.
            return CombholdStage.SecondsUntil(match, () => match.Units.Any(unit => unit.Definition == arrivals.Unit && Vector3.Distance(unit.Position, match.GetBuilding(from).Position) < 8f), free + 5f);
        }
    }

    [Fact]
    public void ARoyalYardTrainsAsManyAsHavePlacesAtOnce()
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard);
        int places = ShippedDefinitions.Building(ShippedCombhold.RoyalYard).Places;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 200, honey: 200));
        EntityId[] workers = [.. Enumerable.Range(0, places + 1).Select(i => CombholdStage.Unit(match, ShippedCombhold.Worker, 4f, i - 2f))];

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, yard, ShippedCombhold.DroneGuard));
        CombholdStage.SecondsUntil(match, () => match.CountInside(yard) == places, 5f);

        CombholdStage.SecondsUntil(match, () => CombholdStage.Count(match, ShippedCombhold.DroneGuard) == places, 30f);
        CombholdStage.SecondsUntil(match, () => CombholdStage.Count(match, ShippedCombhold.DroneGuard) == places + 1, 30f);
    }

    [Fact]
    public void AWaxSmelterMakesMoreMetalWithMoreCrewAndBesideAStation()
    {
        int one = MetalMade(crew: 1);

        Assert.Equal(0, MetalMade(crew: 0));
        Assert.True(MetalMade(crew: 3) > one);
        Assert.True(MetalMade(crew: 1, besideStation: true) > one);
    }

    [Fact]
    public void AStingPostFiresHoneyWhileThereIsAny()
    {
        Match match = CombholdStage.OnFlatGround();
        CombholdStage.Building(match, ShippedCombhold.StingPost);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(honey: 3));
        CombholdStage.Unit(match, TestMatches.Worker, 6f, 4f, SideId.Orange);

        BuildingRecord post = ShippedDefinitions.Building(ShippedCombhold.StingPost);
        EntityDamaged[] hits = [.. CombholdStage.Events(match, 6f * post.ShotInterval).OfType<EntityDamaged>()];

        Assert.Equal(3, hits.Length);
        Assert.All(hits, hit => Assert.Equal(post.WeaponDamage, hit.Amount));
        Assert.Equal(0, CombholdStage.Goods(match).Honey);
    }

    /// <summary>The Metal a Wax Smelter makes in 90 s.</summary>
    private static int MetalMade(int crew, bool besideStation = false)
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId smelter = CombholdStage.Building(match, ShippedCombhold.WaxSmelter);
        if (besideStation)
        {
            CombholdStage.Building(match, ShippedCombhold.OreStation, -3f);
        }

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100));
        EntityId[] workers = [.. Enumerable.Range(0, crew).Select(i => CombholdStage.Unit(match, ShippedCombhold.Worker, 4f, i))];
        if (crew > 0)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, smelter).Succeeded);
            CombholdStage.SecondsUntil(match, () => match.CountInside(smelter) == crew, 5f);
        }

        CombholdStage.Seconds(match, 90f);
        return CombholdStage.Goods(match).Metal;
    }
}
