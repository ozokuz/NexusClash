using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Fog;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>What a Storm on the Mineral Planet is: two Flares and then Dust, each with the answer to it.</summary>
public sealed class FlareAndDustTests
{
    private const int Flare = 2;
    private const int Dust = 3;
    private static readonly Vector3 _place = new(0f, 0f, 0f);

    [Fact]
    public void AFlareBurnsWhoeverIsInTheOpenAndDustBurnsNobody()
    {
        Assert.True(HpAfter(Flare) < 1f);
        Assert.Equal(1f, HpAfter(Dust));

        static float HpAfter(int storm)
        {
            Match match = TestColonies.Begin(world: TestColonies.MineralPlanet);
            match.StageWeather(WeatherPhase.Storm, number: storm);
            EntityId[] workers = TestColonies.WorkersOf(match);
            TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
            return workers.Select(id => TestInfirmaries.Anywhere(match, id)).Average(unit => (float)unit.Hp / unit.MaxHp);
        }
    }

    /// <summary>The shade needs no Cliff: whoever stands behind a building of the player's own is safe, and whoever stands on its sunny side isn't.</summary>
    [Fact]
    public void ABuildingGivesShadeInAFlare()
    {
        Match match = TestColonies.Begin(world: TestColonies.MineralPlanet);
        match.AddBuilding(SideId.Cyan, TestColonies.Depot, _place);
        var away = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(match.Environment.Covers.Single(kind => kind.Id == new DefinitionId("shade")).Yaw, 0f, 0f));
        EntityId behind = match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), _place + (away * 4f));
        EntityId before = match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), _place - (away * 4f));

        match.StageWeather(WeatherPhase.Storm, number: Flare);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        Assert.False(match.GetUnit(behind).IsDamaged);
        Assert.True(match.GetUnit(before).IsDamaged);
    }

    /// <summary>A Settlement wants a Storm that somebody could have been left out in. Dust says nothing about that, whoever stands in it.</summary>
    [Theory]
    [InlineData(Flare, 1)]
    [InlineData(Dust, 0)]
    public void OnlyAStormThatCouldHurtSomebodyCountsAsSafe(int storm, int safe)
    {
        Match match = TestColonies.Begin(world: TestColonies.MineralPlanet);
        match.StageWeather(WeatherPhase.Omen, number: storm);
        TestWeather.RingAndWait(match);
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 2f, number: storm);
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 5f));

        Assert.Equal(safe, match.StandingOn(SideId.Cyan, new TierNeedRecord(TierNeedKind.StormsWithNobodyOutside, 1))?.Have);
    }

    /// <summary>A Flare burns out the weakest part of a network that runs. A Side that switches its power off has none meanwhile, and all of it after the Flare.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFlareBurnsOutANetworkUnlessItsSideSwitchesThePowerOff(bool isOff)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, world: TestColonies.MineralPlanet);
        EntityId generator = TestPower.Add(match, TestPower.Generator, 8f, 0f);
        FactoryRecipeRecord recipe = match.Definitions.RecipesOf(TestPower.Generator).First(recipe => recipe.MainGood == new DefinitionId("sulphur"));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, generator, recipe.Id));
        match.StageGoods(generator, StoreRole.InTray, recipe.Inputs.Times(20));
        EntityId pylon = TestPower.Add(match, TestPower.Pylon, 14f, 0f);
        EntityId charger = TestPower.Add(match, new DefinitionId("charging_station"), 20f, 0f);
        TestMatches.RunTicks(match, 5);
        EntityId user = TestPower.ShareOf(match, charger) > 0 ? charger : EntityId.None;
        Assert.NotEqual(EntityId.None, user);

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 60f, number: Flare);
        Assert.Equal(OrderRejection.None, Switch(match, isOff));
        TestMatches.RunTicks(match, 5);
        Assert.Equal(!isOff, TestPower.ShareOf(match, user) > 0);
        TestMatches.RunTicks(match, 58 * TickRate.TicksPerSecond);
        match.StageWeather(WeatherPhase.Calm);
        Assert.Equal(OrderRejection.None, Switch(match, isOff: false));
        TestMatches.RunTicks(match, 5);

        Assert.Equal(isOff, TestPower.ShareOf(match, user) > 0);
        Assert.Equal(isOff, new[] { pylon, generator }.All(id => !match.GetBuilding(id).IsDamaged));

        static OrderRejection Switch(Match match, bool isOff) =>
            TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchPower(SideId.Cyan, !isOff)).Rejection is var answer && answer == OrderRejection.AlreadySet ? OrderRejection.None : answer;
    }

    /// <summary>In Dust nobody sees far, a Guest's own fog says the same, and a Watchtower sees through it with its lamp lit.</summary>
    [Fact]
    public void DustHidesTheLandFromEverybodyButAWatchtowerWithItsLampLit()
    {
        Match match = TestColonies.Begin(fogOfWar: true, world: TestColonies.MineralPlanet);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, _place);
        TestWatches.Man(match, tower);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestWatches.FighterOf(match), new Vector3(-30f, 0f, 30f));
        EntityId near = TestWatches.Enemy(match, new Vector3(-26f, 0f, 30f));
        EntityId far = TestWatches.Enemy(match, _place + new Vector3(25f, 0f, 0f));
        ViewFog guest = ViewFogTests.ForGuest(match, SideId.Cyan);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, near) && match.Fog.IsVisibleTo(SideId.Cyan, far));
        ViewFogTests.AssertSameFog(match, guest, SideId.Cyan);

        match.StageWeather(WeatherPhase.Storm, number: Dust);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, near) || match.Fog.IsVisibleTo(SideId.Cyan, far));
        ViewFogTests.AssertSameFog(match, guest, SideId.Cyan);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.LightLamp(SideId.Cyan, tower, lit: true)).Succeeded);
        TestMatches.RunTicks(match, 1);
        Assert.True(match.Fog.IsVisibleTo(SideId.Cyan, far));
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, near));
        Assert.True(match.GetUnit(scout).IsAlive);
    }
}
