using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What Sides learn in Glades, and that the panel says beforehand what it will be.</summary>
public sealed class GladeLessonTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>The scholars finish what is studied at home already. Its Goods aren't asked for, and nobody else learns it.</summary>
    [Fact]
    public void ScholarsFinishTheTechnologyThatThePanelNames()
    {
        Match match = TestPerils.Opened("later_clock");
        SideResearch research = match.ResearchOf(Cyan)!;
        TechnologySet shown = match.ShownTo(Cyan);
        int[] open = [.. Enumerable.Range(0, research.Tree.Technologies.Count).Where(number => research.Tree[number].Tier == match.ProgressOf(Cyan).Tier && shown.Contains(number) && research.Tree.OtherWayOf(number) == null)];
        match.StageTechnologies(Cyan, [.. Enumerable.Range(0, research.Tree.Technologies.Count).Where(number => open.Any(each => research.Tree.NeedsOf(each, shown).Contains(number))).Select(number => research.Tree[number].Id)]);
        DefinitionId promised = Lesson(match, "scholars");
        int begun = open.First(number => research.Tree[number].Id != promised);
        research.Studies.Add(new Study { Technology = begun });
        Assert.Equal(research.Tree[begun].Id, Lesson(match, "scholars"));

        TestPerils.Begin(match, "scholars", 4, new DefinitionId("rations"), 30);
        TestPerils.WaitForAnswer(match, "scholars", 60f);
        Assert.True(research.Known.Contains(begun));
        Assert.False(match.ResearchOf(Orange)!.Known.Contains(begun));
        Assert.NotEqual(research.Tree[begun].Id, Lesson(match, "scholars"));
    }

    [Fact]
    public void ADiaryMakesTheTechnologyItIsAboutCheaper()
    {
        Match match = TestPerils.Opened("lost_colony");
        int about = match.ResearchOf(Cyan)!.Tree.NumberOf(Lesson(match, "diary"))!.Value;
        (float mine, float theirs) = (match.KnowledgeFor(Cyan, about), match.KnowledgeFor(Orange, about));
        TestPerils.Begin(match, "diary", 2);
        TestPerils.WaitForAnswer(match, "diary", 160f);
        Assert.True(match.KnowledgeFor(Cyan, about) < mine);
        Assert.Equal(theirs, match.KnowledgeFor(Orange, about));
    }

    /// <summary>Whoever studies strange places finds one at a Glade that somebody opened, outside, where a laboratory can stand.</summary>
    [Fact]
    public void AnOpenedGladeIsAStrangePlace()
    {
        Match match = TestPerils.Opened("star_floor");
        StrangePlace place = Assert.Single(match.StrangePlaces, each => each.Kind == StrangePlaceKind.OpenedGlade);
        Assert.InRange(System.Numerics.Vector3.Distance(place.Position, match.Glades[0].Position), match.Glades[0].Screen.Cells / 2f, match.Glades[0].Screen.Cells);
    }

    /// <summary>Knowledge goes to what is open first, and what is too much for that to what comes next. A Guest reads the same.</summary>
    [Fact]
    public void FoundKnowledgeIsntLostWithoutADesk()
    {
        Match match = TestPerils.Opened("star_floor");
        SideResearch research = match.ResearchOf(Cyan)!;
        Assert.Empty(research.Studies);
        ((IEventHost)match).GiveKnowledge(new ContestResult([new ContestStanding(Cyan, 1, 1)]), 20);
        Study study = Assert.Single(research.Studies);
        Assert.Equal(20f, study.Knowledge);
        study.IsOpen = true;
        ((IEventHost)match).GiveKnowledge(new ContestResult([new ContestStanding(Cyan, 1, 1)]), (int)match.KnowledgeFor(Cyan, study.Technology));
        Assert.Equal(match.KnowledgeFor(Cyan, study.Technology), study.Knowledge);
        Assert.Equal(20f, Assert.Single(research.Studies, each => each != study).Knowledge);
    }

    private static DefinitionId Lesson(Match match, string choice) => TestGlades.Seen(match, Cyan).Content!.Choices.Single(each => each.Id.Value == choice).Lesson!.Value;
}
