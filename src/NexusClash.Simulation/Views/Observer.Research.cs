using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of the research of a Side.</summary>
public static partial class Observer
{
    private static ResearchView? ResearchViewOf(Match match, SideId side, bool mine)
    {
        if (match.ResearchOf(side) is not SideResearch research)
        {
            return null;
        }

        int tiers = match.RightsOf(side).Tiers.Count;
        int[] totals = new int[ResearchView.Branches * tiers];
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            TechnologyRecord technology = research.Tree[number];
            totals[((int)technology.Branch * tiers) + technology.Tier] += research.Known.Contains(number) ? 1 : 0;
        }

        return new ResearchView([.. totals], research.Heard)
        {
            Notes = mine ? new ResearchNotesView(match.ShownTo(side), research.Known, [.. research.Queue], [.. research.Studies.Select(study => StudyViewOf(match, study))]) { HasRushed = match.HasRushed(side) } : null,
        };
    }

    private static StudyView StudyViewOf(Match match, Study study)
    {
        float speed = study.IsOpen && match.TryGetBuilding(study.Building, out BuildingState building) && building.IsStanding
            ? match.WorkSpeedOf(building) * match.Definitions.GetBuilding(building.Definition).Study!.KnowledgePerMinute
            : 0f;
        return new StudyView(study.Technology, study.Knowledge, study.Building, study.IsOpen, speed);
    }

    /// <summary>A rival hears that somebody has finished something, of which branch and Tier, but not where, and what it is only when everybody is to know.</summary>
    private static TechnologyFinished AsRivalsHear(TechnologyFinished finished) =>
        finished with { Position = default, Technology = finished.IsAnnounced ? finished.Technology : null };
}
