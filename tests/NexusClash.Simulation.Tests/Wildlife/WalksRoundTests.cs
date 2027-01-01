using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>A herd walks the same long round once in every Weather cycle.</summary>
public sealed class WalksRoundTests
{
    private static readonly DefinitionId _fibre = new("fibre");
    private static readonly Vector3 _home = new(0f, 0f, 20f);
    private static readonly WildlifeRecord _herd = new()
    {
        Unit = TestWildlife.Strong.Id,
        Habit = new WalksRound { Stops = 4, MostHpInWay = 400, ShunRadius = 10f, Reach = 6f },
        Count = 3,
        ClearOfHq = 6f,
    };

    [Fact]
    public void ItGoesRoundOnceInACycleAndComesHome()
    {
        Match match = TestWildlife.Begin(TestWildlife.Shy, _herd);
        match.StageWildlife(_herd.Unit, _home);
        List<Vector3> way = WalkRound(match);

        // West, south and east of the middle.
        Assert.Contains(way, place => place.X < -10f);
        Assert.Contains(way, place => place.Z < -10f);
        Assert.Contains(way, place => place.X > 10f);

        // It rests until the next one.
        TestMatches.RunTicks(match, 400);
        Assert.All(TestWildlife.Animals(match), animal => Assert.True(Vector3.Distance(animal.Position, _home) < 4f));
        match.StageWeather(WeatherPhase.Calm, number: 2);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(TestWildlife.Animals(match)[0].Position, _home) > 10f, 20f), "It stayed.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatStandsInItsWayFallsOnlyToThoseThatCanStrike(bool isStrong)
    {
        Match match = TestWildlife.Begin(isStrong ? TestWildlife.Strong with { Weapon = TestWildlife.Strong.Weapon! with { Damage = 50 } } : TestWildlife.Shy, _herd);
        match.StageWildlife(_herd.Unit, _home);
        TestMatches.RunTicks(match, 20);
        Vector3 corner = match.AnimalGroups[0].Route[0];
        EntityId inWay = match.AddBuilding(SideId.Orange, TestColonies.Depot, Vector3.Lerp(_home, corner, 0.5f));
        WalkRound(match);
        Assert.Equal(isStrong, !match.TryGetBuilding(inWay, out _));
        Assert.True(match.TryGetBuilding(TestColonies.HqOf(match), out _));
    }

    [Fact]
    public void WhereOneWasKilledTheyNeverComeAgain()
    {
        Match match = TestWildlife.Begin(TestWildlife.Shy, _herd);
        match.StageWildlife(_herd.Unit, _home);
        Assert.True(TestMatches.RunUntil(match, () => TestWildlife.Animals(match)[0].Position.Z < -12f, 60f), "It never came south.");
        Vector3 place = TestWildlife.Animals(match)[0].Position;
        TestWildlife.Kill(match, TestWildlife.Animals(match)[0]);
        TestMatches.RunTicks(match, 20 * 25);

        match.StageWeather(WeatherPhase.Calm, number: 2);
        List<Vector3> way = WalkRound(match);
        Assert.Contains(way, at => Vector3.Distance(at, _home) > 12f);
        Assert.DoesNotContain(way, at => Vector3.Distance(at, place) < 8f);
    }

    /// <summary>One Worker beside the herd shears all of it, once in each Weather cycle; where one was killed there is no coat.</summary>
    [Fact]
    public void AWorkerBesideThemShearsEachOnceInACycle()
    {
        WildlifeRecord woolly = _herd with { Habit = new WalksRound { Stops = 4 }, Coat = new CoatRecord([new GoodAmount(_fibre, 4)], 1f, 4f), LeavesSeconds = 600f };
        Match match = TestWildlife.Begin(TestWildlife.Shy with { Speed = 0.01f }, woolly);
        match.StageWildlife(woolly.Unit, _home);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(-20f, 0f, 20f));
        Assert.Equal(0, CountShorn(match, 200));
        TestOrders.Move(match, [worker], _home);
        Assert.Equal(4 * woolly.Count, CountShorn(match, 800));

        TestWildlife.Kill(match, TestWildlife.Animals(match)[0]);
        match.StageWeather(WeatherPhase.Calm, number: 2);
        TestOrders.Move(match, [worker], TestWildlife.Animals(match)[0].Position);
        Assert.Equal(4 * (woolly.Count - 1), CountShorn(match, 800));
    }

    /// <summary>How much Fibre falls to the ground in <paramref name="ticks"/>, though Workers carry it off.</summary>
    private static int CountShorn(Match match, int ticks)
    {
        int shorn = 0;
        for (int i = 0, before = TestWildlife.OnGround(match, _fibre); i < ticks; i++)
        {
            TestMatches.RunTicks(match, 1);
            int now = TestWildlife.OnGround(match, _fibre);
            shorn += System.Math.Max(0, now - before);
            before = now;
        }

        return shorn;
    }

    /// <summary>Where its first animal was each second until it is home again.</summary>
    private static List<Vector3> WalkRound(Match match)
    {
        List<Vector3> way = [];
        for (int i = 0; i < 120; i++)
        {
            TestMatches.RunTicks(match, 20);
            way.Add(TestWildlife.Animals(match)[0].Position);
            if (match.AnimalGroups[0].IsAtRest)
            {
                return way;
            }
        }

        Assert.Fail("It never came home.");
        return way;
    }
}
