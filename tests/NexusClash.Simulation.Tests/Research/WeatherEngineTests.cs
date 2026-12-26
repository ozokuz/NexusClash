using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Weather Engines (<see cref="WeatherEngineRecord"/>): one Side changes the next Storm for everybody, and nobody is hit without an Omen.</summary>
public sealed class WeatherEngineTests
{
    private static readonly DefinitionId _engine = new("weather_engine");

    [Fact]
    public void AStormThatIsBroughtOnStillHasAllOfItsOmenForEverybody()
    {
        Match match = Begin(out EntityId engine);
        match.StageWeather(WeatherPhase.Calm, 300f);
        TickEvent pulled = PullAndHear(match, engine, WeatherLever.Now).Single(news => news is LeverPulled);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            WeatherView weather = Observer.Observe(match, Viewer.Of(side)).Weather!;
            Assert.Equal((WeatherPhase.Omen, 1), (weather.Phase, weather.Number));
            Assert.Equal(match.Mode.Weather!.OmenSeconds, weather.SecondsLeft, 0.1f);
            Assert.Equal(pulled.Position, Assert.Single(Observer.FilterEvents([pulled], null, match, Viewer.Of(side))).Position);
        }

        // One lever for each Storm, whichever it is, until that one is over.
        Assert.Equal(OrderRejection.LeverPulled, Pull(match, engine, WeatherLever.Back));
        match.StageWeather(WeatherPhase.Storm, 1f);
        TestMatches.RunTicks(match, (2 * TickRate.TicksPerSecond) + 1);
        Assert.Equal(OrderRejection.None, Pull(match, engine, WeatherLever.Now));
    }

    /// <summary>Out of an Omen it is Calm again first, so nobody sits inside for all that time. No second machine holds the same Storm back.</summary>
    [Fact]
    public void AStormIsHeldBackOnceAndThenItsOmenBeginsAnew()
    {
        Match match = Begin(out EntityId engine);
        EntityId rival = match.AddBuilding(SideId.Orange, _engine, new Vector3(24f, 0f, 20f));
        AddPower(match, SideId.Orange, 20f, 20f);
        match.StageWeather(WeatherPhase.Omen, 60f);
        TestWeather.RingAndWait(match);
        float left = match.SecondsToStormOrEnd;
        Assert.Equal(OrderRejection.OnlyInTheCalm, Pull(match, engine, WeatherLever.Now));

        Assert.Equal(OrderRejection.None, Pull(match, engine, WeatherLever.Back));
        Assert.Equal(left + match.Definitions.GetBuilding(_engine).KnowHow!.Engine!.DelaySeconds, match.SecondsToStormOrEnd, 0.2f);
        Assert.Equal(WeatherPhase.Calm, match.Weather!.Phase);
        Assert.False(match.IsBellOn(SideId.Cyan));
        Assert.DoesNotContain(match.UnitsInside, unit => unit.Refuge != null);
        Assert.Equal(OrderRejection.HeldBackAlready, TestMatches.Order(match, SideId.Orange, MatchOrder.PullLever(SideId.Orange, rival, WeatherLever.Back)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Weather.Phase == WeatherPhase.Omen, match.SecondsToStormOrEnd));
        Assert.Equal(match.Mode.Weather!.OmenSeconds, match.SecondsToStormOrEnd, 0.1f);
    }

    /// <summary>With a Weather Vane a Side rings its bell while it is still Calm for the others. When that Storm is held back, its people come out as well.</summary>
    [Fact]
    public void WhoeverWasWarnedEarlyComesOutWhenTheStormIsHeldBack()
    {
        Match match = TestColonies.Begin();
        EntityId engine = match.AddBuilding(SideId.Cyan, _engine, new Vector3(14f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, TestPower.Pylon, new Vector3(18f, 0f, 6f));
        match.GetBuilding(match.AddBuilding(SideId.Cyan, new DefinitionId("accumulator"), new Vector3(18f, 0f, 9f))).Power.Charge = 1_000_000;
        EntityId vane = match.AddBuilding(SideId.Cyan, TestWeather.Vane, new Vector3(-10f, 0f, 14f));
        EntityId watcher = TestColonies.WorkersOf(match)[0];
        TestOrders.For(match, MatchOrderKind.Crew, [watcher], vane);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, vane, [watcher]), 20f));
        match.StageWeather(WeatherPhase.Calm, match.Definitions.GetBuilding(TestWeather.Vane).ForecastSeconds - 1);
        Assert.True(TestWeather.Ring(match).Succeeded);
        Assert.Equal(OrderRejection.None, Pull(match, engine, WeatherLever.Back));
        Assert.Equal((WeatherPhase.Calm, false), (match.PhaseFor(SideId.Cyan), match.IsBellOn(SideId.Cyan)));
    }

    [Fact]
    public void AStormMadeWorseHarmsMoreInThatHalfOnly()
    {
        Match match = Begin(out EntityId engine);
        UnitState north = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0f, 0f, -20f)));
        UnitState south = match.GetUnit(match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0f, 0f, 20f)));
        match.StageWeather(WeatherPhase.Omen, 1f);
        Assert.Equal(OrderRejection.None, Pull(match, engine, WeatherLever.WorseNorth));
        TestMatches.RunTicks(match, 60 * TickRate.TicksPerSecond);
        Assert.Equal(OrderRejection.StormIsOn, Pull(match, engine, WeatherLever.WorseSouth));
        float harm = (north.MaxHp - north.Hp) / (float)(south.MaxHp - south.Hp);
        Assert.InRange(harm, 1.3f, 1.7f);

        // The next one is as it would have been.
        match.StageWeather(WeatherPhase.Storm, 1f);
        TestMatches.RunTicks(match, (2 * TickRate.TicksPerSecond) + 1);
        Assert.Equal(MapHalves.None, Observer.Observe(match, Viewer.Of(SideId.Orange)).Weather!.WorseHalves);
    }

    [Fact]
    public void WithoutAllItsPowerNoLeverMoves()
    {
        Match match = TestPower.Begin();
        EntityId engine = TestPower.Add(match, _engine, 14f, 0f);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(OrderRejection.LacksPower, Pull(match, engine, WeatherLever.Now));
    }

    [Fact]
    public void WhatWasDoneToAStormIsInAKeyframe()
    {
        Match match = Begin(out EntityId engine);
        match.StageWeather(WeatherPhase.Calm, 5f);
        Assert.Equal(OrderRejection.None, Pull(match, engine, WeatherLever.WorseNorth));
        EntityId rival = match.AddBuilding(SideId.Orange, _engine, new Vector3(24f, 0f, 20f));
        AddPower(match, SideId.Orange, 20f, 20f);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.PullLever(SideId.Orange, rival, WeatherLever.Back)).Rejection);

        Match resumed = Begin(out _);
        resumed.RestoreKeyframe(match.CaptureKeyframe());
        Assert.Equal(OrderRejection.LeverPulled, Pull(resumed, engine, WeatherLever.Now));
        Pull(match, engine, WeatherLever.Now);
        Assert.Equal((MapHalves.North, true), (resumed.Weather!.WorseHalves, resumed.Weather.IsHeldBack));
        TestMatches.RunTicks(match, 60);
        TestMatches.RunTicks(resumed, 60);
        Assert.Equal(match.ComputeStateHash(), resumed.ComputeStateHash());
    }

    private static Match Begin(out EntityId engine)
    {
        Match match = TestPower.Begin();
        engine = TestPower.Add(match, _engine, 14f, 0f);
        AddPower(match, SideId.Cyan, 18f, 4f);
        TestMatches.RunTicks(match, 2);
        return match;
    }

    /// <summary>Accumulators that hold enough for a while.</summary>
    private static void AddPower(Match match, SideId side, float x, float z)
    {
        match.AddBuilding(side, TestPower.Pylon, new Vector3(x, 0f, z + 2f));
        EntityId store = match.AddBuilding(side, TestPower.Accumulator, new Vector3(x, 0f, z + 5f));
        match.GetBuilding(store).Power.Charge = 1_000_000;
        TestMatches.RunTicks(match, 2);
    }

    private static OrderRejection Pull(Match match, EntityId engine, WeatherLever lever) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.PullLever(SideId.Cyan, engine, lever)).Rejection;

    private static List<TickEvent> PullAndHear(Match match, EntityId engine, WeatherLever lever)
    {
        match.Submit(SideId.Cyan, MatchOrder.PullLever(SideId.Cyan, engine, lever));
        return [.. match.Step().Events];
    }
}
