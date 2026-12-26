using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>What a Side, its rivals and a Spectator learn of its research, also over LAN.</summary>
public sealed class ResearchViewTests
{
    private static readonly DefinitionId _great = new("great");

    [Fact]
    public void RivalsKnowBranchesAndTiersButNamesOnlyOfWhatIsAnnounced()
    {
        Match match = Begin([.. Three(), Technology(_great, TestColonies.Sawmill) with { Tier = LongTiers.Capital, Branch = ResearchBranch.Statecraft }], tier: LongTiers.Capital, fogOfWar: true);
        match.StageTechnologies(SideId.Cyan, First);
        EntityId hall = CrewedHall(match);
        Study(match, hall, Second);
        Queue(match, _great);

        List<TickEvent> events = [];
        Run(match, 1);
        TestMatches.RunUntil(match, () => false, Knowledge + 3f, events);
        IReadOnlyList<TickEvent> own = OverLan(match, Viewer.Of(SideId.Cyan), events).Events;
        IReadOnlyList<TickEvent> rival = OverLan(match, Viewer.Of(SideId.Orange), events).Events;

        TechnologyFinished heard = rival.OfType<TechnologyFinished>().Single();
        Assert.Equal((null, ResearchBranch.Industry, 0, Vector3.Zero), (heard.Technology, heard.Branch, heard.Tier, heard.Position));
        Assert.Equal(Second, own.OfType<TechnologyFinished>().Single().Technology);
        Assert.Equal((_great, Vector3.Zero), (rival.OfType<StudyBegan>().Single().Technology, rival.OfType<StudyBegan>().Single().Position));

        ResearchView seen = OverLan(match, Viewer.Of(SideId.Orange));
        Assert.Null(seen.Notes);
        Assert.Equal((2, 0), (seen.TotalOf(ResearchBranch.Industry, 0), seen.TotalOf(ResearchBranch.Statecraft, LongTiers.Capital)));
        Assert.Equal(default(TechnologySet).With(NumberOf(match, _great)), seen.Heard);
        Assert.Equal(match.ProgressOf(SideId.Cyan).Known, OverLan(match, Viewer.Of(SideId.Cyan)).Notes!.Known);
        Assert.Equal(NotesOf(match).Studies, OverLan(match, Viewer.Spectator).Notes!.Studies);
    }

    [Fact]
    public void ARivalKnowsATechnologyByNameFromOneGlanceAtWhatItOpensAndForGood()
    {
        Match match = Begin(Three(), fogOfWar: true);
        match.StageTechnologies(SideId.Cyan, First, Second);
        match.AddBuilding(SideId.Cyan, Shelter, new Vector3(-24f, 0f, -24f));
        match.AddBuilding(SideId.Cyan, Granary, new Vector3(24f, 0f, 24f));
        Run(match, 2);
        Assert.True(OverLan(match, Viewer.Of(SideId.Orange)).Seen.IsEmpty);

        EntityId scout = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(20f, 0f, 24f));
        Run(match, 2);
        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, scout));
        Run(match, 2);

        Assert.Equal(default(TechnologySet).With(NumberOf(match, First)), OverLan(match, Viewer.Of(SideId.Orange)).Seen);
        TestKeyframes.AssertPlaysOn(match, () => Begin(Three(), fogOfWar: true), each => Run(each, 1));
    }

    [Fact]
    public void EverybodySeesADomeOpenButOnlyItsTeamHowMuchItsCrewHasWatched()
    {
        Match match = Begin(Three(), fogOfWar: true);
        EntityId observatory = match.AddBuilding(SideId.Cyan, Observatory, new Vector3(-11f, 0f, 10f));
        TestColonies.Crew(match, observatory);
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(-16f, 0f, 14f));
        Give(match, MatchOrder.SetDome(SideId.Cyan, observatory, true));
        match.StageWeather(WeatherPhase.Omen);
        Run(match, 3);

        BuildingView own = OverLan(match, Viewer.Of(SideId.Cyan), []).View.Buildings.Single(building => building.Id == observatory);
        BuildingView rival = OverLan(match, Viewer.Of(SideId.Orange), []).View.Buildings.Single(building => building.Id == observatory);

        Assert.Equal((new LearningView(true, false), new LearningView(true, false)), (own.Learning, rival.Learning));
        Assert.True(own.Detail!.Learning!.WatchedPercent > 0);
        Assert.Null(rival.Detail);
    }

    /// <summary>Drives, pits, shared crews, convoys, a rush, masters, hoists, balloons and pipes, as the largest stage has them all at once.</summary>
    [Fact]
    public void AGuestSeesHowEveryBuildingAndCartWorks()
    {
        StagedMatch staged = LargeLongMatch.Declare(MatchFormat.FreeForAllFour, StageScenarios.DefaultSeed, new LargeLongMatchSize { HasPower = true, HasResearch = true }).Build();
        staged.RunFor(2f);
        MatchView host = Observer.Observe(staged.Match, Viewer.Spectator);
        MatchView guest = OverLan(staged.Match, Viewer.Spectator, []).View;

        Assert.Equal(host.Buildings.Select(building => building.KnowHow), guest.Buildings.Select(building => building.KnowHow));
        Assert.Equal(host.Carts!.Carts.Select(cart => cart.IsInConvoy), guest.Carts!.Carts.Select(cart => cart.IsInConvoy));
        Assert.Contains(guest.Carts.Carts, cart => cart.IsInConvoy);
        Assert.Contains(guest.Buildings, building => building.KnowHow is { RushSeconds: not null });
        Assert.Contains(guest.Buildings, building => building.KnowHow is { Pressure: not null });
        Assert.Contains(guest.Buildings, building => building.KnowHow is { IsTied: true, Partner.IsNone: false });
        Assert.Contains(guest.Buildings, building => building.KnowHow is { MasterPercent: not null });
        Assert.Equal(host.Links, guest.Links);
        Assert.Equal([LinkKind.Hoist, LinkKind.Balloon, LinkKind.Pipe], guest.Links.Select(link => link.Kind).Distinct().Order());
        Assert.True(guest.SideOf(SideId.Cyan)!.Research!.Notes!.HasRushed);
    }

    private static ResearchView OverLan(Match match, Viewer viewer) => OverLan(match, viewer, []).View.SideOf(SideId.Cyan)!.Research!;

    private static MatchSnapshot OverLan(Match match, Viewer viewer, IReadOnlyList<TickEvent> events)
    {
        MatchView view = Observer.Observe(match, viewer);
        return MatchSnapshot.Decode(MatchSnapshot.Encode(view, [.. Observer.FilterEvents(events, null, view)]));
    }
}
