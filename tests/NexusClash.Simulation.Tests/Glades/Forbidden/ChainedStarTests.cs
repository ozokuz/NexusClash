using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Chained Star: what it burns once it is loose, whom its spark warms, and whose it is in Short Economy.</summary>
public sealed class ChainedStarTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>It goes to the tallest building and burns what lies on its way, and then it is gone. It never burns down an HQ, not even one that hardly stands.</summary>
    [Fact]
    public void ALooseStarBurnsItsWayToTheTallestBuilding()
    {
        Match match = TestPerils.Opened("chained_star");
        match.Glades[0].ClockEndsAt -= 700 * TickRate.TicksPerSecond;
        BuildingState hq = match.Buildings.First(building => building.Side == Orange);
        UnitState below = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(17f, 0f, 0f)));
        UnitState beside = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), new Vector3(17f, 0f, 12f)));
        TestPerils.WaitForClock(match);
        Assert.Equal(StarKind.Adrift, Assert.Single(match.StarsInSight()).Kind);

        Assert.True(TestMatches.RunUntil(match, () => below.Hp < below.MaxHp, 60f), "It burned nobody below it.");
        hq.TakeDamage(hq.Hp - 2, 0f);
        Assert.True(TestMatches.RunUntil(match, () => !match.StarsInSight().Any(), 180f), "It never burned out.");
        Assert.Equal(beside.MaxHp, beside.Hp);
        Assert.True(hq.IsAlive);
    }

    /// <summary>The spark keeps the Storm off whoever carries it, burns where its carrier dies, and gives power where it lies. Everybody sees it all the time.</summary>
    [Fact]
    public void ThePocketStarWarmsBurnsAndPowers()
    {
        Match match = TestPerils.Closed("chained_star", fogOfWar: true);
        TestGlades.Answer(match, new("put_out"));
        long before = match.PowerOf(Cyan).Made;
        BuildingState hq = match.Buildings.First(building => building.Side == Cyan);
        Assert.Null(FeederBeside(match, hq));
        UnitState carrier = Carry(match);
        Assert.True(TestMatches.RunUntil(match, () => carrier.Position.X < -4f, 60f), "It never came out of the lee of the Cover.");
        UnitState cold = match.GetUnit(match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), new Vector3(-14f, 0f, 22f)));
        match.StageWeather(WeatherPhase.Storm, number: 3);
        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond);
        Assert.Equal(carrier.MaxHp, carrier.Hp);
        Assert.True(cold.Hp < cold.MaxHp);
        Assert.Equal(StarKind.Lantern, Assert.Single(TestDeals.Seen(match, Orange).Glades!.Stars).Kind);

        UnitState near = match.GetUnit(match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), carrier.Position + new Vector3(1f, 0f, 0f)));
        match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, carrier.Id));
        Assert.True(TestMatches.RunUntil(match, () => near.Hp < near.MaxHp, 3f), "The lantern burned nobody.");

        TestMatches.RunTicks(match, 6 * TickRate.TicksPerSecond);
        match.StageWeather(WeatherPhase.Calm);
        Carry(match);
        Assert.True(TestMatches.RunUntil(match, () => match.Burdens[0].IsThere, 120f), "It never came home.");
        TestMatches.RunTicks(match, 1);
        Assert.True(match.PowerOf(Cyan).Made > before);
        Assert.Equal(hq.Id, FeederBeside(match, hq));
    }

    /// <summary>What the picture of the wires says feeds a small building seven cells beside <paramref name="hq"/>.</summary>
    private static EntityId? FeederBeside(Match match, BuildingState hq)
    {
        PowerForecast forecast = new(Observer.Observe(match, Viewer.Of(Cyan)), Cyan, match.FactionOf(Cyan), match.Definitions, match.Mode.Glades, withSites: false);
        return forecast.PylonFor(hq.Position + new Vector3((hq.Footprint.X * 0.5f) + (7.5f * BuildGrid.CellSize), 0f, 0f), new Vector2(BuildGrid.CellSize))?.Id;
    }

    /// <summary>Whoever has it sells it to the next for less, and the last one pays for the damage.</summary>
    [Fact]
    public void InShortEconomyTheStarGoesRound()
    {
        Match match = TestGlades.BeginShort(new("chained_star"));
        TestGlades.AnswerShort(match, Cyan, new("take"));
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 3 * 181f, events);
        ForbiddenNews[] told = [.. events.OfType<ForbiddenNews>()];
        Assert.Equal([(ForbiddenNewsKind.StarPassed, Orange), (ForbiddenNewsKind.StarPassed, Cyan), (ForbiddenNewsKind.StarPaid, Cyan)], told.Select(news => (news.Kind, news.Side)));
        Assert.True(told[1].Amount < told[0].Amount);
    }

    private static UnitState Carry(Match match)
    {
        EntityId worker = TestGlades.Workers(match, Cyan, 1)[0];
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [worker], match.Burdens[0].Id)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Burdens[0].IsHeld, 60f), "Nobody ever picked it up.");
        return match.GetUnit(worker);
    }
}
