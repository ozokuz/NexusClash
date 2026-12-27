using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Keep in the Weather: a few dry places in a Storm, and a toll for the only Team inside when the sky clears.</summary>
public sealed class KeepTests
{
    private static readonly HoldKeep _keep = new(Radius: 4f, Places: 2, HoldRenown: 2, Toll: [new(TestLongEvents.Planks, 3)], TollSeconds: 10, TestLongEvents.Hired, Bandits: 2, RobRadius: 14f, Crate: 2, BanditReach: 6f, BanditChase: 14f);

    [Fact]
    public void ItKeepsSoManyDryAndPaysWhoeverIsAloneInsideAtBothEndsOfTheStorm()
    {
        Match match = TestLongEvents.Open(Event);
        EntityId[] army = TestLongEvents.Units(match, SideId.Cyan, 3, TestLongEvents.Middle, TestLongEvents.Guard);
        Pass(match, WeatherPhase.Omen);
        Assert.Equal((WeatherPhase.Storm, 2), (match.Weather!.Phase, Seen(match).Parts[0].Count));
        TestLongEvents.Run(match, 15f);
        Assert.Equal([true, true, false], army.Select(id => match.Units.Single(unit => unit.Id == id) is var unit && unit.Hp == unit.MaxHp));

        Pass(match, WeatherPhase.Storm);
        Assert.Equal(2, match.RenownOf(SideId.Cyan));
        TestLongEvents.Run(match, 11f);
        Assert.Equal(3, TestLongEvents.OnGround(match)[TestLongEvents.Planks]);

        match.StageWeather(WeatherPhase.Omen, 1f, match.Weather.Number);
        TestLongEvents.Run(match, 2f);
        Assert.Null(match.LeftOpenEvent);
    }

    [Fact]
    public void WithARivalInsideNobodyHasHeldIt()
    {
        Match match = TestLongEvents.Open(Event);
        TestLongEvents.Units(match, SideId.Cyan, 1, TestLongEvents.Middle);
        Pass(match, WeatherPhase.Omen);
        TestLongEvents.Units(match, SideId.Orange, 1, TestLongEvents.Middle + new Vector3(1f, 0f, 0f));
        Pass(match, WeatherPhase.Storm);
        Assert.Equal((0, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.Null(match.LeftOpenEvent);
    }

    [Fact]
    public void BanditsInAnEmptyKeepRobEveryCartUntilSomebodyThrowsThemOut()
    {
        Match match = TestLongEvents.Begin(TestLongEvents.With(Event));
        EntityId from = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(-20f, 0f, 14f), new GoodAmount(TestColonies.Stone, 100));
        EntityId to = TestLongEvents.Depot(match, SideId.Cyan, new Vector3(18f, 0f, 14f));
        TestLongEvents.Run(match, 0.1f);
        Assert.True(match.BuildGrid.TryCellAt(new Vector3(-17.5f, 0f, 11.5f), out int x, out int z));
        match.StageRoad(RoadKind.Dirt, (x, z), (x + 33, z));
        TestLongEvents.Call(match);
        Pass(match, WeatherPhase.Omen);
        Pass(match, WeatherPhase.Storm);
        Assert.Equal(2, match.Units.Count(unit => unit.Definition == TestLongEvents.Hired));

        match.AddCart(SideId.Cyan, from);
        TestColonies.WorkerBeside(match, from, new Vector3(0f, 0f, 3f));
        TestCarts.Draw(match, from, to, TestColonies.Stone);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Parts[0].Count > 0, 60f), "No Cart was robbed.");
        Assert.Null(match.FindGoodsError());
        Assert.Equal(2, Seen(match).Parts[0].Count);

        EntityId bandit = match.Units.First(unit => unit.Definition == TestLongEvents.Hired).Id;
        EntityId[] army = TestLongEvents.Units(match, SideId.Orange, 8, TestLongEvents.Middle, TestLongEvents.Guard);
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Attack, army, bandit).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.LeftOpenEvent == null, 60f), "They are still there.");
        Assert.True(TestLongEvents.OnGround(match)[TestColonies.Stone] >= 2);
        Assert.Null(match.FindGoodsError());
    }

    private static MapEventRecord Event => TestLongEvents.Of(_keep, 10_000) with { Opens = WeatherPhase.Omen, Ends = EventEnding.WithStorm, StaysOpen = true };

    /// <summary>Lets <paramref name="phase"/> end.</summary>
    private static void Pass(Match match, WeatherPhase phase)
    {
        match.StageWeather(phase, 1f, match.Weather!.Number);
        TestLongEvents.Run(match, 1.2f);
    }

    private static FieldView Seen(Match match) => TestLongEvents.Seen<FieldView>(match, null);
}
