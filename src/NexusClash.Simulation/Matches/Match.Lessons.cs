using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>What Sides learn from what they find: Knowledge, a whole technology, or one that costs less. Which one it is follows from what the Side studies, so that the panel can say it before anybody chooses.</summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="choice"/> would teach <paramref name="side"/> now; null for nothing.</summary>
    internal DefinitionId? LessonOf(SideId side, GladeChoiceRecord choice) => choice.Effects.Select(effect => effect.LessonFor(this, side)).FirstOrDefault(lesson => lesson != null);

    DefinitionId? IEventHost.LessonIn(SideId side, int tier) => ResearchOf(side) is SideResearch research && LessonIn(side, research, tier) is int technology ? research.Tree[technology].Id : null;

    DefinitionId? IEventHost.CheaperOf(SideId side, ValueList<DefinitionId> technologies) =>
        ResearchOf(side) is SideResearch research && CheaperOf(side, research, technologies) is int technology ? research.Tree[technology].Id : null;

    void IEventHost.GiveKnowledge(ContestResult result, int knowledge)
    {
        SideId[] winners = [.. result.Winners];
        foreach (SideId side in winners)
        {
            if (ResearchOf(side) is not SideResearch research)
            {
                continue;
            }

            float left = knowledge * (result.PerMille / 1000f);
            int given = (int)left;
            foreach (Study study in research.Studies)
            {
                left = study.IsOpen ? GiveKnowledge(side, study, left) : left;
            }

            if (left > 0f && LessonIn(side, research, OwnTier, lacksKnowledge: true) is int next)
            {
                left = GiveKnowledge(side, BegunStudyOf(research, next), left);
            }

            Bank(side, research, left);
            _tickEvents.Add(new KnowledgeGained(_tick, side, PlaceOfStudiesOf(side, research), KnowledgeSource.Found, null, given));
        }
    }

    void IEventHost.FinishTechnology(ContestResult result, int tier, int percent)
    {
        SideId[] winners = [.. result.Winners];
        foreach (SideId side in winners)
        {
            if (ResearchOf(side) is not SideResearch research || LessonIn(side, research, tier) is not int technology)
            {
                continue;
            }

            int gets = percent * result.PerMille / 1000;
            if (gets < 100 || !HasAllBefore(side, research, technology))
            {
                ((IEventHost)this).Teach(side, research.Tree[technology].Id, gets);
                continue;
            }

            EntityId desk = research.StudyOf(technology)?.Building ?? EntityId.None;
            if (_buildingsById.TryGetValue(desk, out BuildingState? building) && building.IsStanding)
            {
                Finish(building, research, technology);
                continue;
            }

            Learn(side, research, technology);
            TechnologyRecord learned = research.Tree[technology];
            _tickEvents.Add(new TechnologyFinished(_tick, side, PlaceOfStudiesOf(side, research), learned.Id, learned.Branch, learned.Tier, research.Tree.Announced.Contains(technology)));
        }
    }

    void IEventHost.CheapenTechnology(ContestResult result, ValueList<DefinitionId> technologies, int perMille)
    {
        SideId[] winners = [.. result.Winners];
        foreach (SideId side in winners)
        {
            if (ResearchOf(side) is SideResearch research && CheaperOf(side, research, technologies) is int technology)
            {
                research.BreakThrough(technology, perMille);
                _tickEvents.Add(new BreakthroughMade(_tick, side, PlaceOfStudiesOf(side, research), research.Tree[technology].Id));
            }
        }
    }

    private const int OwnTier = -1;

    private int? LessonIn(SideId side, SideResearch research, int tier, bool lacksKnowledge = false)
    {
        for (int each = tier == OwnTier ? ProgressOf(side).Tier : tier; each >= 0; each--)
        {
            List<int> all = [.. LearnableIn(side, research, each).Where(technology => !lacksKnowledge || research.StudyOf(technology) is not Study study || NeedsKnowledge(side, study))];
            int[] ready = [.. all.Where(technology => HasAllBefore(side, research, technology))];
            if ((ready.Length > 0 ? ready : tier == OwnTier ? [] : [.. all]) is { Length: > 0 } left)
            {
                return left.OrderByDescending(technology => research.StudyOf(technology) is Study study ? study.IsOpen ? 2 : 1 : 0)
                    .ThenBy(technology => research.Queue.IndexOf(technology) is >= 0 and int place ? place : int.MaxValue)
                    .ThenByDescending(technology => KnowledgeFor(side, technology)).ThenBy(technology => technology).First();
            }
        }

        return null;
    }

    /// <summary>What <paramref name="side"/> can still learn of one Tier. A way of a fork that it hasn't begun with isn't among it.</summary>
    private IEnumerable<int> LearnableIn(SideId side, SideResearch research, int tier)
    {
        TechnologySet shown = ShownTo(side);
        TechnologySet never = OutOfReachOf(side);
        for (int technology = 0; technology < research.Tree.Technologies.Count; technology++)
        {
            if (research.Tree[technology].Tier == tier && shown.Contains(technology) && !research.Known.Contains(technology) && !never.Contains(technology)
                && (research.Tree.OtherWayOf(technology) is not int other || !shown.Contains(other) || never.Contains(other) || research.StudyOf(technology) != null || research.Queue.Contains(technology)))
            {
                yield return technology;
            }
        }
    }

    private bool HasAllBefore(SideId side, SideResearch research, int technology) => research.Tree.NeedsOf(technology, ShownTo(side)).Except(research.Known).IsEmpty;

    private int? CheaperOf(SideId side, SideResearch research, ValueList<DefinitionId> technologies) => technologies.Select(research.Tree.NumberOf).OfType<int>()
        .Where(technology => CanBeTold(side, research, technology) && !research.Broken.Contains(technology) && research.Tree[technology].Tier <= ProgressOf(side).Tier)
        .OrderByDescending(technology => research.Tree[technology].Tier).Select(technology => (int?)technology).FirstOrDefault();

    /// <summary>The study of <paramref name="technology"/>; a new one without a building when nobody has begun it, as with what is left of a building that is gone.</summary>
    private static Study BegunStudyOf(SideResearch research, int technology)
    {
        if (research.StudyOf(technology) is not Study study)
        {
            study = new Study { Technology = technology };
            research.Studies.Add(study);
        }

        return study;
    }
}
