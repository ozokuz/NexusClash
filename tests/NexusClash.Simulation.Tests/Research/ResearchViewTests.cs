using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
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

    private static ResearchView OverLan(Match match, Viewer viewer) => OverLan(match, viewer, []).View.SideOf(SideId.Cyan)!.Research!;

    private static MatchSnapshot OverLan(Match match, Viewer viewer, IReadOnlyList<TickEvent> events)
    {
        MatchView view = Observer.Observe(match, viewer);
        return MatchSnapshot.Decode(MatchSnapshot.Encode(view, [.. Observer.FilterEvents(events, null, view)]));
    }
}
