using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Gorrakai's buildings does, on the definitions the game ships.</summary>
public sealed class GorrakaiBuildingTests
{
    [Theory]
    [InlineData("orc_wood_station", "wood")]
    [InlineData("orc_ore_station", "ore")]
    public void AStationTakesInWhatItsWorkersGather(string id, string good)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId station = GorrakaiStage.Building(match, new DefinitionId(id));
        match.AddDeposit(new DefinitionId(good), new Vector3(0f, 0f, 4f), 50);
        EntityId worker = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, 2f);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Goods(match)[new DefinitionId(good)] == ShippedDefinitions.Unit(ShippedGorrakai.Worker).Gathering!.CarryCapacity, 20f);
    }

    [Fact]
    public void AFightingRingTrainsAsManyAsHavePlacesAtOnce()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing);
        int places = ShippedDefinitions.Building(ShippedGorrakai.FightingRing).Places;
        EntityId[] workers = [.. Enumerable.Range(0, places + 1).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, i - 2f))];

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, ring, ShippedGorrakai.Cleaver));
        GorrakaiStage.SecondsUntil(match, () => match.CountInside(ring) == places, 5f);

        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Cleaver) == places, 25f);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Cleaver) == places + 1, 25f);
    }

    [Fact]
    public void AMootStoneTrainsAsManyElitesAsHavePlacesAtOnceAndASideHasOne()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
        int places = ShippedDefinitions.Building(ShippedGorrakai.MootStone).Places;
        RetrainRecord training = ShippedDefinitions.Retrain(ShippedGorrakai.MootStone, ShippedGorrakai.Cleaver, ShippedGorrakai.EliteCleaver);
        EntityId[] cleavers = [.. Enumerable.Range(0, places + 1).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 3f, i - 1f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100, glory: training.Cost.Glory * cleavers.Length));
        Assert.Equal(OrderRejection.BuildingLimitReached, TestMatches.Place(match, SideId.Cyan, ShippedGorrakai.MootStone, new Vector3(-12f, 0f, 0f)).Rejection);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, cleavers, stone, ShippedGorrakai.EliteCleaver));
        GorrakaiStage.SecondsUntil(match, () => match.CountInside(stone) == places, 5f);

        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.EliteCleaver) == places, 20f), training.Seconds - 1f, training.Seconds + 0.2f);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.EliteCleaver) == cleavers.Length, 20f);
        Assert.Equal(0, GorrakaiStage.Goods(match).Glory);
    }

    [Fact]
    public void AKeptOathPaysGloryAndABrokenOneWeakensEveryOrc()
    {
        OathsRecord rule = ShippedDefinitions.For(ShippedGorrakai.Id).Factions[0].Oaths!;
        Match kept = GorrakaiStage.Sworn(ShippedGorrakai.RaiseTheHall);
        foreach (float x in new[] { -20f, -10f })
        {
            EntityId tent = kept.AddBuilding(SideId.Cyan, ShippedGorrakai.HideTent, new Vector3(x, 0f, 10f), underConstruction: true);
            TestOrders.For(kept, MatchOrderKind.Build, [GorrakaiStage.Unit(kept, ShippedGorrakai.Worker, x + 3f, 10f)], tent);
        }

        GorrakaiStage.SecondsUntil(kept, () => GorrakaiStage.Goods(kept).Glory > 0, 30f);
        Assert.Equal(rule.OathOf(ShippedGorrakai.RaiseTheHall)!.Reward, GorrakaiStage.Goods(kept).Glory);

        Match broken = GorrakaiStage.Sworn(ShippedGorrakai.TearItDown);
        GorrakaiStage.Seconds(broken, rule.OathOf(ShippedGorrakai.TearItDown)!.Seconds);
        Assert.Equal(0, GorrakaiStage.Goods(broken).Glory);
        EntityId cleaver = GorrakaiStage.Unit(broken, ShippedGorrakai.Cleaver, 10f);
        EntityId enemy = GorrakaiStage.Building(broken, ShippedGorrakai.HideTent, 13f, side: SideId.Orange);
        TestOrders.For(broken, MatchOrderKind.Attack, [cleaver], enemy);
        GorrakaiStage.SecondsUntil(broken, () => broken.GetBuilding(enemy).IsDamaged, 5f);
        float weak = ShippedDefinitions.Unit(ShippedGorrakai.Cleaver).Weapon!.Damage * rule.BrokenDamageFactor;
        Assert.Equal(weak, broken.GetBuilding(enemy).MaxHp - broken.GetBuilding(enemy).Hp, 0.51f);
    }

    [Fact]
    public void AForgeMakesMoreMetalWithMoreCrew()
    {
        int one = MetalMade(crew: 1);

        Assert.Equal(0, MetalMade(crew: 0));
        Assert.True(one > 0);
        Assert.True(MetalMade(crew: 3) > one);
    }

    /// <summary>The Metal a Forge makes in 25 s of a <paramref name="crew"/>'s work.</summary>
    private static int MetalMade(int crew)
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId forge = GorrakaiStage.Building(match, ShippedGorrakai.Forge);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50));
        EntityId[] workers = [.. Enumerable.Range(0, crew).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, i))];
        if (crew > 0)
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, forge).Succeeded);
            GorrakaiStage.SecondsUntil(match, () => match.CountInside(forge) == crew, 5f);
        }

        GorrakaiStage.Seconds(match, 25f);
        return GorrakaiStage.Goods(match).Metal;
    }

    [Fact]
    public void ABoulderTowerThrowsOreWhileThereIsAny()
    {
        Match match = GorrakaiStage.OnFlatGround();
        GorrakaiStage.Building(match, ShippedGorrakai.BoulderTower);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 4));
        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.EliteDrummer, 8.5f, side: SideId.Orange);

        BuildingRecord tower = ShippedDefinitions.Building(ShippedGorrakai.BoulderTower);
        EntityDamaged[] hits = [.. GorrakaiStage.Events(match, 4.5f * tower.ShotInterval).OfType<EntityDamaged>().Where(hit => hit.Target == enemy)];

        Assert.All(hits, hit => Assert.Equal(tower.WeaponDamage, hit.Amount));
        Assert.Equal(4, hits.Length);
        Assert.Equal(0, GorrakaiStage.Goods(match).Ore);
    }
}
