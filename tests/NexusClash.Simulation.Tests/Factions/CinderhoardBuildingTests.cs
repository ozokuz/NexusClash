using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Cinderhoard's buildings does, on the definitions the game ships.</summary>
public sealed class CinderhoardBuildingTests
{
    [Theory]
    [InlineData("kobold_wood_station", "wood")]
    [InlineData("kobold_ore_station", "ore")]
    [InlineData("kobold_crystal_station", "crystal")]
    public void AStationTakesInWhatItsWorkersGather(string id, string good)
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId station = CinderhoardStage.Building(match, new DefinitionId(id));
        match.AddDeposit(new DefinitionId(good), new Vector3(0f, 0f, 4f), 50);
        EntityId worker = CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Goods(match)[new DefinitionId(good)] == ShippedDefinitions.Unit(ShippedCinderhoard.Worker).Gathering!.CarryCapacity, 20f);
    }

    [Fact]
    public void AWarrenHoleHousesMoreKoboldsAndSendsNewWorkers()
    {
        BuildingRecord hole = ShippedDefinitions.Building(ShippedCinderhoard.WarrenHole);
        Match match = CinderhoardStage.OnFlatGround();
        int room = match.UnitCapOf(SideId.Cyan);

        CinderhoardStage.Building(match, ShippedCinderhoard.WarrenHole);
        match.Step();
        Assert.Equal(room + hole.Housing, match.UnitCapOf(SideId.Cyan));

        // The HQ sends its own in the meantime.
        float hq = ShippedDefinitions.Building(ShippedCinderhoard.Hq).Arrivals!.Seconds;
        CinderhoardStage.Seconds(match, hole.Arrivals!.Seconds + 1f);
        Assert.Equal((int)((hole.Arrivals.Seconds + 1f) / hq) + 1, CinderhoardStage.Count(match, ShippedCinderhoard.Worker));
    }

    [Fact]
    public void ADrillCaveTrainsAsManyAsHavePlacesAtOnce()
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId cave = CinderhoardStage.Building(match, ShippedCinderhoard.DrillCave);
        int places = ShippedDefinitions.Building(ShippedCinderhoard.DrillCave).Places;
        EntityId[] workers = [.. Enumerable.Range(0, places + 1).Select(i => CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f, i - 2f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, metal: 100));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, cave, ShippedCinderhoard.Spearling));
        CinderhoardStage.SecondsUntil(match, () => match.CountInside(cave) == places, 5f);

        CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Count(match, ShippedCinderhoard.Spearling) == places, 25f);
        CinderhoardStage.SecondsUntil(match, () => CinderhoardStage.Count(match, ShippedCinderhoard.Spearling) == places + 1, 25f);
    }

    [Theory]
    [InlineData("melting_pit", "metal")]
    [InlineData("ember_shrine", "embers")]
    public void AFactoryMakesMoreWithMoreCrew(string factory, string good)
    {
        int one = Made(new DefinitionId(factory), new DefinitionId(good), crew: 1);

        Assert.Equal(0, Made(new DefinitionId(factory), new DefinitionId(good), crew: 0));
        Assert.True(one > 0);
        Assert.True(Made(new DefinitionId(factory), new DefinitionId(good), crew: 3) > one);
    }

    /// <summary>What a factory makes in 25 s of a <paramref name="crew"/>'s work.</summary>
    private static int Made(DefinitionId factory, DefinitionId good, int crew)
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId building = CinderhoardStage.Building(match, factory);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50, crystal: 50));
        EntityId[] workers = [.. Enumerable.Range(0, crew).Select(i => CinderhoardStage.Unit(match, ShippedCinderhoard.Worker, 3f, i))];
        if (crew > 0)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, building).Succeeded);
            CinderhoardStage.SecondsUntil(match, () => match.CountInside(building) == crew, 5f);
        }

        CinderhoardStage.Seconds(match, 25f);
        return CinderhoardStage.Goods(match)[good];
    }

    [Fact]
    public void AnEmberSpitterSpitsWhileThereAreEmbers()
    {
        Match match = CinderhoardStage.OnFlatGround();
        CinderhoardStage.Building(match, ShippedCinderhoard.EmberSpitter);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(embers: 2));
        EntityId enemy = CinderhoardStage.Unit(match, ShippedCinderhoard.EmberPriest, 8.5f, side: SideId.Orange);
        match.SetAmmo(enemy, 0);

        BuildingRecord spitter = ShippedDefinitions.Building(ShippedCinderhoard.EmberSpitter);
        EntityDamaged[] hits = [.. CinderhoardStage.Events(match, 5f * spitter.ShotInterval).OfType<EntityDamaged>().Where(hit => hit.Target == enemy)];

        Assert.All(hits, hit => Assert.Equal(spitter.WeaponDamage, hit.Amount));
        Assert.Equal(2, hits.Length);
        Assert.Equal(0, CinderhoardStage.Goods(match).Embers);
    }
}
