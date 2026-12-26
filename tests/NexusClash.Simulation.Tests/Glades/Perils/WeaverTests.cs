using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The Weaver Overhead: a crew that needs stillness, and a clock whose end moves house with the Storm.</summary>
public sealed class WeaverTests
{
    private const string Weaver = "weaver";

    /// <summary>Three people walk home with a crew nobody disturbed; they are Workers of that Side from then on.</summary>
    [Fact]
    public void WhoCutsQuietlyFreesAllThree()
    {
        Match match = TestPerils.Opened(Weaver);
        TestPerils.Begin(match, "cut", 1);
        int before = TestPerils.PeopleOf(match, SideId.Cyan);
        TestPerils.WaitForAnswer(match, "cut", 130f);
        Assert.Equal(before + 3, TestPerils.PeopleOf(match, SideId.Cyan));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Anybody who walks in meanwhile wakes her, a rival too: the clock is out, the bar empty, and with the next Storm she guards another place, also after a Keyframe.</summary>
    [Fact]
    public void AStrangerWakesHerAndSheMovesWithTheStorm()
    {
        Match match = TestPerils.Opened(Weaver);
        TestPerils.Begin(match, "cut", 1);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.False(TestPerils.Inside(match).HasClockRun);

        EntityId rival = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), TestGlades.Middle + new Vector3(-3f, 0f, -3f));
        TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Move, SideId.Orange, [rival], default) with { Point = TestGlades.Middle + new Vector3(3f, 0f, -3f) });
        Assert.True(TestMatches.RunUntil(match, () => TestPerils.Inside(match).HasClockRun, 5f));
        Assert.Empty(TestPerils.Inside(match).Answers);
        Assert.True(TestGlades.Seen(match).ShutSeconds > 0f);

        UnitState weaver = TestPerils.TheOnly(match, Weaver);
        Vector3 before = weaver.Neutral!.Post;
        match.StageRoad(RoadKind.Dirt, (10, 10), (14, 10));
        match.StageWeather(WeatherPhase.Omen, 1f);
        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestPerils.Closed(Weaver), each => TestMatches.RunTicks(each, 3 * TickRate.TicksPerSecond));
        Assert.NotEqual(before, TestPerils.TheOnly(restored, Weaver).Neutral!.Post);
    }
}
