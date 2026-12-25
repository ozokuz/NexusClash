using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What each of the Gorrakai's buildings costs and does, on the definitions the game ships.</summary>
public sealed class GorrakaiBuildingTests
{
    [Theory]
    [InlineData("orc_wood_station", 20, 10, 0, 6f, 160)]
    [InlineData("orc_ore_station", 20, 10, 0, 6f, 160)]
    [InlineData("hide_tent", 35, 0, 0, 10f, 150)]
    [InlineData("fighting_ring", 45, 25, 0, 14f, 260)]
    [InlineData("forge", 40, 25, 0, 12f, 240)]
    [InlineData("moot_stone", 30, 40, 0, 12f, 300)]
    [InlineData("boulder_tower", 35, 25, 4, 10f, 220)]
    [InlineData("orc_hq", 120, 80, 0, 40f, 800)]
    public void AWorkerBuildsItForItsCostInItsTime(string id, int wood, int ore, int metal, float seconds, int hp)
    {
        DefinitionId building = new(id);
        Match match = GorrakaiStage.OnFlatGround();
        if (match.Definitions.GetBuilding(building).StationGood is DefinitionId good)
        {
            match.AddDeposit(good, new Vector3(0f, 0f, 5f), 100);
        }

        EntityId worker = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3.5f);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: wood, ore: ore, metal: metal));

        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, building, Vector3.Zero);
        Assert.True(placed.Succeeded, $"{placed.Rejection}");
        Assert.True(GorrakaiStage.Goods(match).IsEmpty);
        EntityId site = match.Buildings.Single(each => each.Side == SideId.Cyan && each.Definition == building && !each.IsOperational).Id;
        TestOrders.For(match, MatchOrderKind.Build, [worker], site);

        float taken = GorrakaiStage.SecondsUntil(match, () => match.GetBuilding(site).IsOperational, seconds + 5f);
        Assert.InRange(taken, seconds - 0.2f, seconds + 3f);
        Assert.Equal(hp, match.GetBuilding(site).MaxHp);
    }

    [Fact]
    public void TheHqHousesEightAndBringsAWorkerEveryFiftySeconds()
    {
        Match match = GorrakaiStage.OnFlatGround();
        Assert.Equal(8, match.UnitCapOf(SideId.Cyan));

        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Worker) == 1, 60f), 49.8f, 50.2f);
        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Worker) == 2, 60f), 49.8f, 50.2f);
    }

    [Fact]
    public void AHideTentHousesFourMoreAndBringsAWorkerEveryMinuteUpToThirtyTwo()
    {
        Match match = GorrakaiStage.OnFlatGround();
        GorrakaiStage.Building(match, ShippedGorrakai.HideTent, -8f);
        Assert.Equal(12, match.UnitCapOf(SideId.Cyan));

        // The HQ's first Worker comes after 50 s, the Tent's 10 s later.
        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Worker) == 1, 60f), 49.8f, 50.2f);
        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Worker) == 2, 60f), 9.8f, 10.2f);

        for (int i = 1; i < 8; i++)
        {
            GorrakaiStage.Building(match, ShippedGorrakai.HideTent, -8f + (i % 4 * 5f), i / 4 * 5f);
        }

        Assert.Equal(32, match.UnitCapOf(SideId.Cyan));
    }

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

        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Goods(match)[new DefinitionId(good)] == 10, 20f);
    }

    [Fact]
    public void AFightingRingTrainsFourAtOnce()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing);
        EntityId[] workers = [.. Enumerable.Range(0, 5).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 3f, i - 2f))];

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, workers, ring, ShippedGorrakai.Cleaver));
        GorrakaiStage.SecondsUntil(match, () => match.CountInside(ring) == 4, 5f);

        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Cleaver) == 4, 18f);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.Cleaver) == 5, 18f);
    }

    [Fact]
    public void AMootStoneTrainsTwoElitesAtOnceAndASideHasOne()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId stone = GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
        EntityId[] cleavers = [.. Enumerable.Range(0, 3).Select(i => GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 3f, i - 1f))];
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100, ore: 100, glory: 18));
        Assert.Equal(OrderRejection.BuildingLimitReached, TestMatches.Place(match, SideId.Cyan, ShippedGorrakai.MootStone, new Vector3(-12f, 0f, 0f)).Rejection);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, cleavers, stone, ShippedGorrakai.EliteCleaver));
        GorrakaiStage.SecondsUntil(match, () => match.CountInside(stone) == 2, 5f);

        Assert.InRange(GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.EliteCleaver) == 2, 9f), 7f, 8.2f);
        GorrakaiStage.SecondsUntil(match, () => GorrakaiStage.Count(match, ShippedGorrakai.EliteCleaver) == 3, 10f);
        Assert.Equal(0, GorrakaiStage.Goods(match).Glory);
    }

    [Theory]
    [InlineData("tear_it_down", 1, 120, 20)]
    [InlineData("first_blood", 3, 90, 15)]
    [InlineData("nobody_falls", 1, 60, 12)]
    [InlineData("hold_the_ground", 4, 120, 15)]
    [InlineData("call_to_arms", 4, 90, 8)]
    [InlineData("raise_the_hall", 2, 120, 8)]
    public void AMootStoneOffersEveryOathOfTheSheetInTime(string oath, int count, int seconds, int glory)
    {
        OathsRecord rule = ShippedDefinitions.For(ShippedGorrakai.Id).GetFaction(ShippedGorrakai.Id).Oaths!;
        OathRecord record = rule.OathOf(new DefinitionId(oath))!;
        Assert.Equal((count, seconds, glory), (record.Count, (int)record.Seconds, record.Reward));

        Assert.Contains(Enumerable.Range(1, 20), seed =>
        {
            Match match = GorrakaiStage.OnFlatGround(seed);
            GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
            match.Step();
            Assert.Equal(3, match.OathsOf(SideId.Cyan)!.Offers.Count);
            return match.OathsOf(SideId.Cyan)!.Offers.Contains(record.Id);
        });
    }

    [Fact]
    public void AKeptOathPaysGloryAndABrokenOneWeakensEveryOrc()
    {
        Match kept = Sworn(ShippedGorrakai.RaiseTheHall);
        foreach (float x in new[] { -20f, -10f })
        {
            EntityId tent = kept.AddBuilding(SideId.Cyan, ShippedGorrakai.HideTent, new Vector3(x, 0f, 10f), underConstruction: true);
            TestOrders.For(kept, MatchOrderKind.Build, [GorrakaiStage.Unit(kept, ShippedGorrakai.Worker, x + 3f, 10f)], tent);
        }

        GorrakaiStage.SecondsUntil(kept, () => GorrakaiStage.Goods(kept).Glory > 0, 20f);
        Assert.Equal(8, GorrakaiStage.Goods(kept).Glory);

        Match broken = Sworn(ShippedGorrakai.TearItDown);
        GorrakaiStage.Seconds(broken, 120f);
        Assert.Equal(0, GorrakaiStage.Goods(broken).Glory);
        EntityId cleaver = GorrakaiStage.Unit(broken, ShippedGorrakai.Cleaver, 10f);
        EntityId enemy = GorrakaiStage.Building(broken, ShippedGorrakai.HideTent, 13f, side: SideId.Orange);
        TestOrders.For(broken, MatchOrderKind.Attack, [cleaver], enemy);
        GorrakaiStage.SecondsUntil(broken, () => broken.GetBuilding(enemy).Hp < 150, 5f);
        Assert.Equal(150 - 10, broken.GetBuilding(enemy).Hp); // 80% of 12.
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 4)]
    [InlineData(3, 12)]
    public void AForgeTurnsWoodAndOreIntoMetalAsFastAsItsCrew(int crew, int metal)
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

        // One orc works at half speed: 2 Metal every 12 s. Three make 2 every 4 s.
        GorrakaiStage.Seconds(match, 25f);

        Assert.Equal(metal, GorrakaiStage.Goods(match).Metal);
    }

    [Fact]
    public void ABoulderTowerThrowsOreForTwentyFourEveryTwoPointTwoSeconds()
    {
        Match match = GorrakaiStage.OnFlatGround();
        GorrakaiStage.Building(match, ShippedGorrakai.BoulderTower);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 4));
        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.EliteDrummer, 8.5f, side: SideId.Orange);

        EntityDamaged[] hits = [.. GorrakaiStage.Events(match, 7.5f).OfType<EntityDamaged>().Where(hit => hit.Target == enemy)];

        Assert.All(hits, hit => Assert.Equal(24, hit.Amount));
        Assert.Equal(4, hits.Length);
        Assert.Equal(0, GorrakaiStage.Goods(match).Ore);
    }

    /// <summary>A match in which Cyan has sworn <paramref name="oath"/>, on the first Map seed that offers it.</summary>
    private static Match Sworn(DefinitionId oath)
    {
        for (int seed = 1; ; seed++)
        {
            Match match = GorrakaiStage.OnFlatGround(seed);
            GorrakaiStage.Building(match, ShippedGorrakai.MootStone);
            match.Step();
            if (TestMatches.Order(match, SideId.Cyan, MatchOrder.Choose(SideId.Cyan, oath)).Succeeded)
            {
                return match;
            }
        }
    }
}
