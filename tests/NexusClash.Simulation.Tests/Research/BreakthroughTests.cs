using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Deeds that make a technology cheaper: when they count, where they can't be done, and what they are worth.</summary>
public sealed class BreakthroughTests
{
    private static readonly DeedRecord _loseTwo = new(DeedKind.LoseUnit, 2);

    [Fact]
    public void ADeedCountsBeforeItsTechnologyIsAvailable()
    {
        Match match = Begin([Technology(First, Granary) with { Tier = LongTiers.Town, Breakthrough = [_loseTwo] }]);
        LoseWorker(match);
        Assert.Equal((Knowledge, 1), (NoteOf(match, First).Price, NoteOf(match, First).Progress));

        List<TickEvent> events = [];
        match.Submit(SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, TestColonies.WorkersOf(match)[0]));
        TestMatches.RunUntil(match, () => false, 0.2f, events);

        Assert.Equal((Knowledge / 2, true), (NoteOf(match, First).Price, NotesOf(match).Broken.Contains(0)));
        Assert.Equal(First, events.OfType<BreakthroughMade>().Single().Technology);
        Assert.Empty(Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Orange))).OfType<BreakthroughMade>());
        Assert.Equal(OrderRejection.NeedsTier, Queue(match, First));
    }

    /// <summary>What is paid stays paid, but whoever loses the notes pays half of all of it.</summary>
    [Fact]
    public void ABreakthroughHalvesWhatIsLeftToPay()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100, Breakthrough = [_loseTwo] }]);
        EntityId hall = CrewedHall(match);
        Study(match, hall, First);
        match.StageKnowledge(hall, 40f);
        LoseWorker(match);
        LoseWorker(match);
        Assert.Equal(70, NoteOf(match, First).Price);

        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, hall));
        Assert.Equal(50, NoteOf(match, First).Price);
    }

    /// <summary>Coal lies only in the Forest World and Gas only on the Mineral Planet, and this match has no Glades. Where neither deed can be done, nobody is told of one.</summary>
    [Theory]
    [InlineData("forest_world", 0)]
    [InlineData("mineral_planet", 1)]
    public void ADeedThatThisWorldHasNotGivesWayToTheNext(string world, int counts)
    {
        DeedRecord coal = new(DeedKind.EmptyDeposit) { Goods = [new("coal")] };
        Match match = TestColonies.BeginWith(
            whole => With(whole.With(modes: [.. whole.Modes.Select(mode => mode with { Glades = null })]), [Technology(First, Granary) with { Breakthrough = [coal, _loseTwo] }, Technology(Second, Shelter) with { Breakthrough = [new(DeedKind.OpenGlade)] }]),
            world: new DefinitionId(world));

        Assert.Equal((counts, (int?)null), (NoteOf(match, First).Deed, NoteOf(match, Second).Deed));
    }

    [Fact]
    public void WhatHasToHappenInOneStormStartsAnewWithTheNext()
    {
        Match match = Begin([Technology(First, Granary) with { Breakthrough = [_loseTwo with { Span = DeedSpan.Storm }] }]);
        LoseWorker(match);
        Assert.Equal(0, NoteOf(match, First).Progress);

        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        LoseWorker(match);
        Assert.Equal(1, NoteOf(match, First).Progress);
        Run(match, 2);
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 5f, number: 2);
        LoseWorker(match);
        Assert.False(NotesOf(match).Broken.Contains(0));
        LoseWorker(match);
        Assert.True(NotesOf(match).Broken.Contains(0));
    }

    /// <summary>"Hit by the Storm and still standing when it ends" is known only at its end.</summary>
    [Fact]
    public void ABuildingThatOutlivesTheStormThatHitItCounts()
    {
        Match match = TestColonies.BeginWith(
            whole => With(whole, [Technology(First, Granary) with { Breakthrough = [new(DeedKind.HaveBuildingHitByStorm) { Span = DeedSpan.StormSurvived }] }]),
            changes: ["environments.forest_world.Storm.Hazards.lightning.Strikes.Reach=200", "environments.forest_world.Storm.Hazards.lightning.Strikes.BuildingHarm=1"]);
        match.AddBuilding(SideId.Cyan, TestPower.Pylon, new Vector3(0f, 0f, 14f));
        match.StageWeather(WeatherPhase.Omen, secondsLeft: 1f);

        Assert.True(TestMatches.RunUntil(match, () => NoteOf(match, First).Progress > 0, 60f), "No strike hit anything.");
        Assert.False(NotesOf(match).Broken.Contains(0));
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 1f);
        Run(match, 2);
        Assert.True(NotesOf(match).Broken.Contains(0));
    }

    /// <summary>To take one's own building down is no way to learn from an enemy.</summary>
    [Fact]
    public void OnlyAnEnemyCountsAsOne()
    {
        Match match = Begin([Technology(First, Granary) with { Breakthrough = [new(DeedKind.LoseBuildingToEnemy)] }]);
        EntityId own = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 14f));
        EntityId attacked = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, -14f));
        Give(match, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, own));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(own, out _), 60f));
        Assert.False(NotesOf(match).Broken.Contains(0));

        match.GetBuilding(attacked).TakeDamage(match.GetBuilding(attacked).Hp - 1, 1f);
        EntityId fighter = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Weapon != null && unit.Gathering == null && unit.Hero == null).Id, new Vector3(4f, 0f, -14f));
        match.Submit(SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [fighter], attacked));
        Assert.True(TestMatches.RunUntil(match, () => NotesOf(match).Broken.Contains(0), 30f));
    }

    /// <summary>Second Seam and Waystations as they ship: a Worker empties a small Deposit, and another carries over more than half of the Map.</summary>
    [Fact]
    public void WorkersDoTheDeedsOfTheFirstTechnologies()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("stone_station"), new Vector3(20f, 0f, 14f));
        match.AddDeposit(TestColonies.Stone, new Vector3(26f, 0f, 14f), 2);
        EntityId worker = TestColonies.WorkerBeside(match, station, new Vector3(4f, 0f, 0f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        Assert.True(TestMatches.RunUntil(match, () => IsBroken("second_seam"), 40f));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, station, StoreRole.OutTray)[TestColonies.Stone] > 0, 40f));
        Assert.False(IsBroken("waystations"));

        Assert.True(TestColonies.Carry(match, [worker], TestColonies.HqOf(match), station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => IsBroken("waystations"), 60f));

        bool IsBroken(string technology) => NotesOf(match).Broken.Contains(NumberOf(match, new DefinitionId(technology)));
    }

    /// <summary>Two Tiers below the HQ is common sense: the same crew learns it in half the time.</summary>
    [Fact]
    public void WhatIsOldIsStudiedFaster()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }, Technology(Second, Shelter) with { Knowledge = 100, Tier = LongTiers.Settlement }], tier: LongTiers.Town);
        EntityId hall = CrewedHall(match);
        Study(match, hall, First);
        Study(match, CrewedHall(match, z: 10f), Second);
        Run(match, 10);

        Assert.InRange(StudyOf(match, First)!.Knowledge / StudyOf(match, Second)!.Knowledge, 1.8f, 2.2f);
    }
}
