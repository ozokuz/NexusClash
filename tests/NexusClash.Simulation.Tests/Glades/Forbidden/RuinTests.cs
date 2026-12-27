using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>Ruins: what each changes where it stands, for whom, and what it takes for that.</summary>
public sealed class RuinTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _stone = new("stone");

    /// <summary>No Storm comes near the Nail, for whoever stands there, but every Storm is longer; and when it falls, all of them hit those who stand there.</summary>
    [Fact]
    public void TheNailTurnsStormsAwayAndMakesThemLonger()
    {
        Match match = TestPerils.Closed("nail");
        EntityId nail = match.AddBuilding(Cyan, new("nail"), new Vector3(-10f, 0f, 24f));
        match.StageWeather(WeatherPhase.Omen, 1f, number: 3);
        UnitState near = Worker(match, new Vector3(-12f, 0f, 16f));
        UnitState far = Worker(match, new Vector3(-12f, 0f, -24f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsStormOn, 5f));
        Assert.True(match.SecondsToStormOrEnd > match.Mode.Weather!.StormSeconds + 50f);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Equal(near.MaxHp, near.Hp);
        Assert.True(far.Hp < far.MaxHp);

        int left = far.Hp;
        match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, nail));
        TestMatches.RunTicks(match, 1);
        Assert.True(near.Hp < near.MaxHp);
        Assert.Equal(left, far.Hp);
    }

    /// <summary>Where the Nail turns the Storm away the roads stay dry: a Cart there goes as fast as in the Calm, on a road and on a Track.</summary>
    [Theory]
    [InlineData(RoadKind.Dirt)]
    [InlineData(RoadKind.Track)]
    public void NoMudHoldsACartUpRoundTheNail(RoadKind kind)
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TestCarts.TwoDepots();
        if (kind == RoadKind.Track)
        {
            Vector3 from = new(-7.5f, 0f, 14.5f);
            Vector3 to = new(15.5f, 0f, 14.5f);
            match.StageRoad(RoadKind.None, TestRoads.CellOf(match, from), TestRoads.CellOf(match, to));
            match.StageTechnologies(Cyan, [new("rough_tracks")]);
            TestRoads.Lay(match, kind, from, to);
        }

        match.AddGlade(new Vector3(0f, 0f, -20f), new("nail"), TestGlades.Thicket);
        match.AddBuilding(Cyan, new("nail"), new Vector3(4f, 0f, 22f));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart is { IsOnRoad: true, Load: not null } && cart.Position.X > -4f, 60f), TestCarts.Describe(cart));
        float dry = InASecond();
        match.StageWeather(WeatherPhase.Storm, 5f);
        TestMatches.RunTicks(match, 1);
        Assert.NotNull(match.MudNow);
        Assert.Equal(dry, InASecond(), 0.1f);

        float InASecond()
        {
            float before = cart.Position.X;
            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            return cart.Position.X - before;
        }
    }

    /// <summary>The Mould makes its Good from Raw resources, and the same Good stops coming from anywhere else of its Side, but not from a rival's.</summary>
    [Fact]
    public void TheMouldIsTheOnlyPlaceThatMakesItsGood()
    {
        Match match = TestPerils.Closed("mould");
        BuildingState mould = match.GetBuilding(match.AddBuilding(Cyan, new("mould_clothes"), new Vector3(-10f, 0f, 24f)));
        BuildingState ours = match.GetBuilding(match.AddBuilding(Cyan, new("weaver"), new Vector3(-20f, 0f, 24f)));
        BuildingState theirs = match.GetBuilding(match.AddBuilding(Orange, new("weaver"), new Vector3(20f, 0f, 24f)));
        foreach (BuildingState weaver in new[] { ours, theirs })
        {
            Assert.True(TestMatches.Order(match, weaver.Side, MatchOrder.SwitchRecipe(weaver.Side, weaver.Id, new("weaver_clothes"))).Succeeded);
        }

        TestGlades.Bring(match, mould.Id, new("fibre"), 3);
        TestGlades.Bring(match, mould.Id, new("herbs"), 1);
        TestMatches.RunTicks(match, 8 * TickRate.TicksPerSecond);
        Assert.Equal(1, TestColonies.In(match, mould.Id, StoreRole.OutTray)[new DefinitionId("clothes")]);
        Assert.True(TestMatches.RunUntil(match, () => ours.AutomaticFactory is { IsSwitching: false, Block: not ProductionBlock.Switching } && !theirs.AutomaticFactory!.IsSwitching, 90f), "They never changed over.");
        TestMatches.RunTicks(match, 2);
        Assert.Equal(ProductionBlock.MadeInMould, ours.AutomaticFactory!.Block);
        Assert.NotEqual(ProductionBlock.MadeInMould, theirs.AutomaticFactory!.Block);
    }

    /// <summary>What a rival's Station has ready feeds our workshop beside it, what nobody lacks goes down, and after a Storm a share of that is gone. No Goods appear or vanish otherwise.</summary>
    [Fact]
    public void TheDeepCellarSharesWithEverybodyInItsCircle()
    {
        Match match = TestPerils.Closed("deep_cellar");
        EntityId cellar = match.AddBuilding(Cyan, new("deep_cellar"), new Vector3(-10f, 0f, 24f));
        EntityId mill = match.AddBuilding(Cyan, new("sawmill"), new Vector3(-20f, 0f, 24f));
        EntityId far = match.AddBuilding(Cyan, new("sawmill"), new Vector3(-10f, 0f, -24f));
        EntityId theirs = match.AddBuilding(Orange, new("weaver"), new Vector3(0f, 0f, 24f));
        match.StageGoods(theirs, StoreRole.OutTray, [new GoodAmount(ShippedGoods.Wood, 60)]);
        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.True(TestColonies.In(match, mill, StoreRole.InTray)[ShippedGoods.Wood] > 0);
        Assert.Equal(0, TestColonies.In(match, far, StoreRole.InTray)[ShippedGoods.Wood]);
        Assert.Equal(0, TestColonies.In(match, theirs, StoreRole.OutTray).Total);

        match.StageGoods(cellar, StoreRole.Depot, [new GoodAmount(_stone, 50)]);
        match.StageWeather(WeatherPhase.Storm, 1f);
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 5f));
        int gone = 50 * Assert.IsType<ShareGoods>(match.Definitions.GetBuilding(new("deep_cellar")).Ruin).GonePerMille / 1000;
        Assert.True(gone > 0);
        Assert.Equal(50 - gone, TestColonies.In(match, cellar, StoreRole.Depot)[_stone]);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Between two lamps that burn a rival walks faster than beside them, as much as they say; once one of them is out, no faster. They need no power, not even those of a Faction whose machines do.</summary>
    [Fact]
    public void BurningLampsHurryEverybodyAlong()
    {
        Match match = TestGlades.BeginWith(new("lamp_road"), faction: new DefinitionId("clankers"));
        EntityId[] lamps = [.. new[] { -20f, -11f, -2f }.Select(x => match.AddBuilding(Cyan, new("road_lamp"), new Vector3(x, 0f, 24f)))];
        foreach (EntityId lamp in lamps)
        {
            TestGlades.Bring(match, lamp, TestPerils.Coal, lamp == lamps[2] ? 0 : 1);
        }

        TestMatches.RunTicks(match, 3);
        Assert.Equal(new LitWayView(match.GetBuilding(lamps[0]).Position, match.GetBuilding(lamps[1]).Position), Assert.Single(TestDeals.Seen(match, Orange).Glades!.LitWays));
        float pace = Assert.IsType<LightWay>(match.Definitions.GetBuilding(new("road_lamp")).Ruin).PacePerMille / 1000f;
        Assert.True(pace > 1f);
        Assert.Equal(pace, match.PaceOf(Worker(match, new Vector3(-15f, 0f, 24f))) / match.PaceOf(Worker(match, new Vector3(-15f, 0f, 20f))), 2);

        TestMatches.RunTicks(match, 62 * TickRate.TicksPerSecond);
        Assert.Empty(match.LitWays);
    }

    /// <summary>The whole row stands at once, in line with the HQ of whoever raised it.</summary>
    [Fact]
    public void ARowOfLampsIsRaisedAcrossTheMap()
    {
        Match match = TestPerils.Closed("lamp_road");
        TestGlades.Answer(match, new("raise"));
        float[] at = [.. match.Buildings.Where(building => building.Definition == new DefinitionId("road_lamp")).Select(building => building.Position.X).Order()];
        Assert.True(at.Length >= 4, "Only few lamps stand.");
        Assert.All(at.Zip(at.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 1f, 13f));
    }

    private static UnitState Worker(Match match, Vector3 at, SideId side = Orange) => match.GetUnit(match.SpawnUnit(side, TestColonies.WorkerOf(match), at));
}
