using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>What Rain and Lightning do, each with the answer to it.</summary>
public sealed class HazardTests
{
    [Fact]
    public void CartsWaitTheStormOutWhereTheyAreAndGoOnAfterIt()
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TestCarts.TwoDepots();
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart.IsOnRoad && cart.Position.X > -2f, 60f), TestCarts.Describe(cart));
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 10f);
        TestMatches.RunTicks(match, 2);
        Vector3 stood = cart.Position;
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal(stood, cart.Position);
        Assert.Equal(CartActivity.WaitsOutStorm, cart.Activity);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) > 0, 60f), TestCarts.Describe(cart));
    }

    [Theory]
    [InlineData(RoadKind.Dirt, true)]
    [InlineData(RoadKind.Paved, false)]
    public void RainMakesCartsSlowOnDirtRoadsUntilTheyDryButNotOnPavedOnes(RoadKind kind, bool isSlow)
    {
        float dry = MetresDriven(kind, rained: false);
        float wet = MetresDriven(kind, rained: true);

        Assert.True(dry > 5f, $"The Cart only came {dry} m.");
        if (isSlow)
        {
            Assert.InRange(wet, dry * 0.4f, dry * 0.65f);
        }
        else
        {
            Assert.Equal(dry, wet, 0.5f);
        }
    }

    [Fact]
    public void LightningCutsAPylonUntilItIsWholeAgain()
    {
        Match match = BeginUnderStrikes(out EntityId pylon, out EntityId factory);
        LightningStruck strike = NextStrike(match);

        Assert.Equal((pylon, false), (strike.Target, strike.IsGrounded));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(0, TestPower.ShareOf(match, factory));
        match.StageWeather(WeatherPhase.Calm);
        match.StageGoods(pylon, StoreRole.InTray, [new GoodAmount(new DefinitionId("planks"), 2)]);
        Assert.True(TestMatches.RunUntil(match, () => TestPower.ShareOf(match, factory) > 0, 120f), "The Pylon never came back.");
    }

    [Fact]
    public void ALightningRodCloseByTakesTheStrikeAndNoHarm()
    {
        Match match = BeginUnderStrikes(out EntityId pylon, out EntityId factory);
        Vector3 beside = match.GetBuilding(pylon).Position + new Vector3(0f, 0f, -5f);
        EntityId rod = match.AddBuilding(SideId.Cyan, TestWeather.Rod, beside);
        StrikeMarkView mark = Observer.Observe(match, Viewer.Of(SideId.Cyan)).Weather!.Strikes[0];
        LightningStruck strike = NextStrike(match);
        TestMatches.RunTicks(match, 2);

        Assert.Equal((rod, true), (mark.Target, mark.IsGrounded));
        Assert.Equal((rod, true), (strike.Target, strike.IsGrounded));
        Assert.Equal(match.GetBuilding(rod).MaxHp, match.GetBuilding(rod).Hp);
        Assert.True(TestPower.ShareOf(match, factory) > 0);
    }

    [Fact]
    public void AStrikeBurnsALoneTree()
    {
        Match match = TestColonies.BeginWith(_ => OpenCountry.Definitions, changes: "environments.forest_world.Storm.Hazards.lightning.Strikes.Reach=200");
        EntityId tree = match.AddDeposit(TestCarts.Wood, new Vector3(10f, 0f, 10f), 100);
        match.StageWeather(WeatherPhase.Storm);

        Assert.Equal(tree, NextStrike(match).Target);
        Assert.True(match.GetDeposit(tree).RemainingYield < 100);
    }

    [Fact]
    public void AStrikeBurnsATreeAndTheFireGoesFromEachToThoseBesideIt()
    {
        const string strikes = "environments.forest_world.Storm.Hazards.lightning.Strikes.";
        Match match = TestColonies.BeginWith(_ => OpenCountry.Definitions, changes: [strikes + "Reach=200", strikes + "FirePercent=100"]);
        EntityId[] trees = [.. new[] { 10f, 12f, 14f, 30f }.Select(x => match.AddDeposit(TestCarts.Wood, new Vector3(x, 0f, 10f), 100))];
        EntityId ore = match.AddDeposit(TestCarts.Ore, new Vector3(12f, 0f, 12f), 100);
        match.StageWeather(WeatherPhase.Storm);

        EntityId hit = NextStrike(match).Target;
        Assert.Contains(hit, trees);
        Assert.Equal(hit == trees[3] ? [hit] : trees[..3], trees.Where(tree => match.GetDeposit(tree).RemainingYield < 100));
        Assert.Equal(100, match.GetDeposit(ore).RemainingYield);
    }

    /// <summary>
    /// The Omen over a Metal Factory that a Generator feeds through one Pylon. Every strike of the Storm finds that Pylon, wherever it comes down: it
    /// is the tallest metal there is.
    /// </summary>
    private static Match BeginUnderStrikes(out EntityId pylon, out EntityId factory)
    {
        Match match = TestPower.Begin("environments.forest_world.Storm.Hazards.lightning.Strikes.Reach=200");
        TestPower.AddGenerator(match, 8f, 0f);
        pylon = TestPower.Add(match, TestPower.Pylon, 14f, 0f);
        factory = TestPower.AddFactory(match, 20f, 0f);
        TestMatches.RunTicks(match, 5);
        Assert.True(TestPower.ShareOf(match, factory) > 0, "The factory has no power to lose.");
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 1f);
        return match;
    }

    private static LightningStruck NextStrike(Match match)
    {
        for (int i = 0; i < 20 * TickRate.TicksPerSecond; i++)
        {
            if (match.Step().Events.OfType<LightningStruck>().FirstOrDefault() is LightningStruck strike)
            {
                return strike;
            }
        }

        throw new Xunit.Sdk.XunitException("No strike came down.");
    }

    /// <summary>How far a Cart comes in four seconds on a road of <paramref name="kind"/> right after a Storm, or in a dry Calm.</summary>
    private static float MetresDriven(RoadKind kind, bool rained)
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TestCarts.TwoDepots();
        if (kind != RoadKind.Dirt)
        {
            TestRoads.Lay(match, kind, new Vector3(-7.5f, 0f, 14.5f), new Vector3(15.5f, 0f, 14.5f));
        }

        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart.IsOnRoad && cart.Position.X > -4f, 60f), TestCarts.Describe(cart));
        if (rained)
        {
            match.StageWeather(WeatherPhase.Storm, secondsLeft: 0.1f);
            Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 1f));
        }

        float from = cart.Position.X;
        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        return cart.Position.X - from;
    }
}
