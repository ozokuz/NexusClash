using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of the research of a Side.</summary>
public static partial class Observer
{
    private static ResearchView? ResearchViewOf(Match match, SideId side, bool mine, SideId? viewer)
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
            Seen = viewer is SideId other && other != side && match.ResearchOf(other) is SideResearch theirs ? theirs.SeenOf(side) : default,
            Notes = mine ? NotesOf(match, side, research) : null,
        };
    }

    private static ResearchNotesView NotesOf(Match match, SideId side, SideResearch research)
    {
        TechnologySet shown = match.ShownTo(side);
        List<TechnologyNoteView> notes = [];
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            int watched = 0;
            foreach (HearsayClock clock in research.Clocks)
            {
                watched = clock.Technology == number ? SimMath.Max(watched, clock.Seconds) : watched;
            }

            TechnologyNoteView note = new(number, research.PriceOf(number), research.Deeds[number], research.CounterOf(number)?.Progress ?? 0, research.HeardFrom(number), watched);
            if (shown.Contains(number) && !research.Known.Contains(number) && note != TechnologyNoteView.Untouched(research.Tree, number))
            {
                notes.Add(note);
            }
        }

        return new ResearchNotesView(shown, research.Known, [.. research.Queue], [.. research.Studies.Select(study => StudyViewOf(match, study))])
        {
            HasRushed = match.HasRushed(side),
            HasLevied = match.HasLevied(side),
            Broken = research.Broken.And(shown),
            OutOfReach = match.OutOfReachOf(side),
            Notes = [.. notes],
            Rations = match.RationStepOf(side),
            Written = research.Written,
            Readable = match.ReadableBy(side, research),
            Kept = KeptIn(research),
            Banked = (int)research.Banked,
            BankRoom = (int)match.BankOf(side),
        };
    }

    private static TechnologySet KeptIn(SideResearch research)
    {
        TechnologySet kept = default;
        for (int number = 0; number < research.Tree.Technologies.Count; number++)
        {
            kept = research.KeptOf(number) > 0f ? kept.With(number) : kept;
        }

        return kept;
    }

    private static StudyView StudyViewOf(Match match, Study study)
    {
        float speed = study.IsOpen && match.TryGetBuilding(study.Building, out BuildingState building) && building.IsStanding
            ? match.PerMinuteOf(building, match.ResearchOf(building.Side)!, study)
            : 0f;
        return new StudyView(study.Technology, study.Knowledge, study.Building, study.IsOpen, speed);
    }

    /// <summary>A rival hears that somebody has finished something, of which branch and Tier, but not where, and what it is only when everybody is to know.</summary>
    private static TechnologyFinished AsRivalsHear(TechnologyFinished finished) =>
        finished with { Position = default, Technology = finished.IsAnnounced ? finished.Technology : null };
}
