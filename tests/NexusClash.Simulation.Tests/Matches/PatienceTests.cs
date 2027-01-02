using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>The patience all Sides share (ADR 0059): what changes it and who is seen to have done it, what comes of it at 0 and below 100, and what a Bot does for it.</summary>
public sealed class PatienceTests
{
    private static readonly DefinitionId _grain = new("grain");

    /// <summary>A Worker that digs Ore lowers it and a gift of Grain raises it, and everybody sees which Side did which.</summary>
    [Fact]
    public void EverybodySeesWhoTookAndWhoGave()
    {
        Match match = TestColonies.Begin(world: TestColonies.OldWanderer);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(0f, 0f, 0f));
        match.AddDeposit(ShippedGoods.Ore, new Vector3(0f, 0f, 6f), 5000);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, TestColonies.WorkersOf(match), station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Patience < 100, 120f), "Nobody minded the digging.");

        match.StagePatience(50);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(20f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Orange, [new(_grain, 10)]);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.GivePatience(SideId.Orange, _grain)).Rejection);

        Assert.Equal(52, match.Patience);
        ValueList<PatienceDeedView> deeds = match.PatienceViewOf()!.Deeds;
        Assert.Equal((PatienceDeed.Took, ShippedGoods.Ore), deeds.Where(deed => deed.Side == SideId.Cyan).Select(deed => (deed.Kind, deed.Good!.Value)).Single());
        Assert.Equal(new PatienceDeedView(SideId.Orange, PatienceDeed.Gave, _grain, 10, 2), deeds.Single(deed => deed.Side == SideId.Orange));
        match.StagePatience(100);
        Assert.Equal(OrderRejection.PatienceFull, TestMatches.Order(match, SideId.Orange, MatchOrder.GivePatience(SideId.Orange, _grain)).Rejection);
    }

    /// <summary>At 0 the Storm comes within seconds in the middle of the Calm, and the number starts again at half. That half makes the Storm half as long again.</summary>
    [Fact]
    public void AtZeroItShakesAtOnceAndForLonger()
    {
        Match match = TestColonies.Begin(world: TestColonies.OldWanderer);
        List<TickEvent> news = [];
        match.StagePatience(0);
        TestMatches.RunUntil(match, () => false, 1f, news);

        Assert.Equal(50, match.Patience);
        Assert.Contains(news, told => told is PatienceSank { Mark: 0 });
        Assert.Equal(WeatherPhase.Omen, match.Weather!.Phase);
        Assert.True(TestMatches.RunUntil(match, () => match.IsStormOn, 16f));
        Assert.Equal(match.Mode.Weather!.StormSeconds * 3 / 2, match.Weather.TicksLeft / (float)TickRate.TicksPerSecond, 1f);
    }

    /// <summary>Its Quake breaks what stands near the edge of the Map and nothing further in.</summary>
    [Fact]
    public void AQuakeBreaksBuildingsNearTheEdge()
    {
        Match match = TestColonies.Begin(world: TestColonies.OldWanderer);
        BuildingState edge = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 27f)));
        BuildingState middle = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f)));
        match.StageWeather(WeatherPhase.Storm, number: 6);

        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);

        Assert.InRange(edge.Hp, 1, edge.MaxHp - 1);
        Assert.Equal(middle.MaxHp, middle.Hp);
    }

    /// <summary>Without Storms everybody has a building closed at 0, and the Side that took the most has one more.</summary>
    [Fact]
    public void WithoutStormsTheGreediestLosesOneMore()
    {
        PatienceRecord rules = new() { AfterShake = 50, Takes = [new(ShippedGoods.Ore, 2)], ShakeSeconds = 10, ClosedSeconds = 90 };
        Match match = TestShocks.OnFlatGround(format: MatchFormat.OneVsOne, patience: rules);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-18f, 0f, 12f));
        match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(-18f, 0f, 3f));
        match.AddBuilding(SideId.Orange, TestMatches.OreStation, new Vector3(0f, 0f, 12f));
        match.AddBuilding(SideId.Orange, TestMatches.OreStation, new Vector3(0f, 0f, 3f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-15f, 0f, 15f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.PatienceViewOf()!.Deeds.Count > 0, 30f), "It never dug.");

        match.StagePatience(0);
        TestMatches.RunTicks(match, 1);

        Assert.Equal((2, 1), (ClosedOf(SideId.Cyan), ClosedOf(SideId.Orange)));

        int ClosedOf(SideId side) => match.Buildings.Count(building => building.Side == side && building.Works.IsClosed);
    }

    /// <summary>A Bot that has Grain to spare gives some while patience is low, and none while there is enough.</summary>
    [Fact]
    public void ABotGivesWhatItCanSpare()
    {
        MatchRunner runner = BotMatches.Create(4242, environment: TestColonies.OldWanderer, mode: TestColonies.Mode, factions: [ShippedElarans.Id, ShippedElarans.Id]);
        Match match = runner.Match;
        TestMatches.SetGoods(match, SideId.Cyan, [.. TestMatches.GoodsOf(match, SideId.Cyan), new(_grain, 200)]);
        Run(3);
        Assert.DoesNotContain(match.PatienceViewOf()!.Deeds, deed => deed.Kind == PatienceDeed.Gave);

        match.StagePatience(30);
        Run(3);
        Assert.Contains(match.PatienceViewOf()!.Deeds, deed => deed.Side == SideId.Cyan && deed.Kind == PatienceDeed.Gave);

        void Run(int seconds)
        {
            for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
            {
                runner.Step();
            }
        }
    }
}
