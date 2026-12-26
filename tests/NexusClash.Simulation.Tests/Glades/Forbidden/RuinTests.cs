using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>Ruins: what each changes where it stands, for whom, and what it takes for that.</summary>
public sealed class RuinTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _salt = new("salt");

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

    /// <summary>What a rival's Station has ready feeds our workshop beside it, what nobody lacks goes down, and after a Storm one in ten of that is gone. No Goods appear or vanish otherwise.</summary>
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

        match.StageGoods(cellar, StoreRole.Depot, [new GoodAmount(_salt, 50)]);
        match.StageWeather(WeatherPhase.Storm, 1f);
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 5f));
        Assert.Equal(45, TestColonies.In(match, cellar, StoreRole.Depot)[_salt]);
        Assert.Null(match.FindGoodsError());
    }

    private static UnitState Worker(Match match, Vector3 at, SideId side = Orange) => match.GetUnit(match.SpawnUnit(side, TestColonies.WorkerOf(match), at));
}
