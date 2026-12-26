using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>What a Side learns by watching what others have.</summary>
public sealed class HearsayTests
{
    /// <summary>It has to be in sight all the time: a look now and then teaches nothing. Each Side teaches a technology once.</summary>
    [Fact]
    public void WatchingARivalsNewBuildingLongEnoughMakesItsTechnologyCheaper()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }], fogOfWar: true);
        match.AddBuilding(SideId.Orange, Granary, new Vector3(24f, 0f, 24f));
        Run(match, 6);
        Assert.Equal(0, NoteOf(match, First).SecondsWatched);

        EntityId scout = Scout(match);
        Run(match, 3);
        Assert.InRange(NoteOf(match, First).SecondsWatched, 2, 3);
        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, scout));
        Run(match, 1);
        Assert.Equal((0, 100), (NoteOf(match, First).SecondsWatched, NoteOf(match, First).Price));

        Scout(match);
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 10f, events);
        Assert.Equal((75, 1), (NoteOf(match, First).Price, NoteOf(match, First).HeardFrom));
        Assert.Equal((First, SideId.Orange), (events.OfType<HearsayGained>().Single().Technology, events.OfType<HearsayGained>().Single().From));
    }

    /// <summary>However much is paid already, a quarter of the first price comes off, up to what is paid.</summary>
    [Theory]
    [InlineData(40f, 75)]
    [InlineData(90f, 90)]
    public void WhatIsPaidMakesHearsayWorthNoLessUntilNothingIsLeft(float paid, int price)
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }], fogOfWar: true);
        EntityId hall = match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f));
        Study(match, hall, First);
        match.StageKnowledge(hall, paid);
        match.AddBuilding(SideId.Orange, Granary, new Vector3(24f, 0f, 24f));
        Scout(match);
        Run(match, 6);
        Assert.Equal((price, 1), (NoteOf(match, First).Price, NoteOf(match, First).HeardFrom));
    }

    /// <summary>Two Sides take a quarter of the first price each. An ally's things are always in sight; a third Side teaches nothing new, and nobody a Faction's own.</summary>
    [Fact]
    public void ASecondSideTakesAsMuchOffAndAllyOrRivalIsTheSame()
    {
        TechnologyRecord own = Technology(new("own"), TestColonies.Sawmill) with { Place = FactionPlace.Habit };
        MatchDefinitions whole = With(ShippedDefinitions.Create(), [Technology(First, Granary) with { Knowledge = 100 }], [own]);
        MatchStartSettings settings = new(MatchFormat.TwoVsTwo, 7) { Mode = TestColonies.Mode, Environment = TestColonies.ForestWorld, Factions = [.. Enumerable.Repeat(ShippedElarans.Id, 4)], FogOfWar = true };
        Match match = new(settings, whole, TestMaps.FlatPathfinder(64, 64));
        SideId ally = MatchFormats.Sides(MatchFormat.TwoVsTwo).Single(side => side != SideId.Cyan && match.AreAllies(side, SideId.Cyan));
        SideId[] rivals = [.. MatchFormats.Sides(MatchFormat.TwoVsTwo).Where(side => !match.AreAllies(side, SideId.Cyan))];
        match.AddBuilding(ally, Granary, new Vector3(24f, 0f, 24f));
        match.AddBuilding(ally, TestColonies.Sawmill, new Vector3(24f, 0f, 0f));
        Run(match, 6);
        Assert.Equal((75, 1), (NoteOf(match, First).Price, NoteOf(match, First).HeardFrom));
        Assert.Equal(Knowledge, NoteOf(match, new("own")).Price);

        foreach (SideId rival in rivals)
        {
            match.AddBuilding(rival, Granary, rival == rivals[0] ? new Vector3(24f, 0f, 18f) : new Vector3(18f, 0f, 24f));
        }

        Run(match, 6);
        Assert.Equal((50, 2), (NoteOf(match, First).Price, NoteOf(match, First).HeardFrom));
    }

    /// <summary>A way of working opens no building, so it shows only while somebody works so.</summary>
    [Fact]
    public void ASharedCrewInSightTeachesHowToShareOneAsLongAsItIsShared()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100, Effects = [new ShareCrews(8, 3)] }], fogOfWar: true);
        match.StageTechnologies(SideId.Orange, First);
        EntityId[] mills = [.. new[] { 20f, 26f }.Select(z => match.AddBuilding(SideId.Orange, TestColonies.Sawmill, new Vector3(24f, 0f, z)))];
        Scout(match);
        Run(match, 6);
        Assert.Equal(100, NoteOf(match, First).Price);

        TestMatches.Order(match, SideId.Orange, MatchOrder.ShareCrew(SideId.Orange, mills[0], mills[1]));
        Run(match, 6);
        Assert.Equal(75, NoteOf(match, First).Price);
    }

    private static EntityId Scout(Match match) => match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(20f, 0f, 24f));
}
