using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Sides learn at Map events. With research it is Knowledge of a technology that another Side knows; before anybody knows one, and without research, it is something they may build and make before they have the
/// Tier for it (<see cref="SideProgress.Learned"/>).
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/> has learned, in the order it did.</summary>
    internal ValueList<DefinitionId> TaughtTo(SideId side) => _long is { Learned.Count: > 0 } ? [.. _long.Learned.Where(each => each.Side == side).Select(each => each.Idea), .. TaughtInGlades(side)] : [.. TaughtInGlades(side)];

    /// <summary>What answers of <paramref name="side"/> in Glades taught it to build.</summary>
    private IEnumerable<DefinitionId> TaughtInGlades(SideId side)
    {
        foreach (GladeState glade in _glades)
        {
            foreach (GladeAnswer answer in glade.Answers)
            {
                foreach (EventEffect effect in answer.Side == side || answer.Partner == side ? ContentOf(glade).Find(answer.Choice)?.Effects ?? [] : [])
                {
                    if (effect is LearnToBuild learn)
                    {
                        yield return learn.Building;
                    }
                }
            }
        }
    }

    IReadOnlyList<DefinitionId> IEventHost.IdeasToLearn
    {
        get
        {
            SideId[] sides = [.. _sides.Where(side => !IsOutOfPlay(side))];
            DefinitionId[] technologies = [.. sides.SelectMany(side => ResearchOf(side) is SideResearch research ? KnownIn(research) : []).Distinct().OrderBy(idea => idea.Value, System.StringComparer.Ordinal)
                .Where(idea => sides.Any(side => ((IEventHost)this).CanLearn(side, idea)))];
            if (technologies.Length > 0)
            {
                return technologies;
            }

            return [.. sides.SelectMany(side => RightsOf(side).OpensAt.Keys).Distinct().OrderBy(idea => idea.Value, System.StringComparer.Ordinal)
                .Where(idea => sides.Any(side => CanUse(side, idea) && MayMake(side, idea).IsAllowed) && sides.Any(side => ((IEventHost)this).CanLearn(side, idea) && RightsOf(side).OpensAt[idea] == ProgressOf(side).Tier + 1))];
        }
    }

    bool IEventHost.CanLearn(SideId side, DefinitionId idea) => ResearchOf(side) is SideResearch research && research.Tree.NumberOf(idea) is int technology
        ? CanBeTold(side, research, technology)
        : CanUse(side, idea) && MayMake(side, idea).Lock == LockReason.NeedsTier;

    void IEventHost.Teach(SideId side, DefinitionId idea, int percent)
    {
        if (ResearchOf(side) is not SideResearch research || research.Tree.NumberOf(idea) is not int technology)
        {
            _long!.Learned.Add(new LearnedIdea(side, idea));
            return;
        }

        Study study = BegunStudyOf(research, technology);
        float before = study.Knowledge;
        GiveKnowledge(side, study, KnowledgeFor(side, technology) * percent / 100f);
        _tickEvents.Add(new KnowledgeGained(_tick, side, PlaceOfStudiesOf(side, research), KnowledgeSource.Explained, research.Tree[technology].Id, (int)(study.Knowledge - before)));
    }

    private static IEnumerable<DefinitionId> KnownIn(SideResearch research) => research.Tree.Technologies.Where((_, number) => research.Known.Contains(number)).Select(technology => technology.Id);

    /// <summary>True when Knowledge of <paramref name="technology"/> is of use to <paramref name="side"/>: it can still learn it, at most a Tier from now, and lacks some.</summary>
    private bool CanBeTold(SideId side, SideResearch research, int technology) =>
        ShownTo(side).Contains(technology) && !research.Known.Contains(technology) && !OutOfReachOf(side).Contains(technology)
        && research.Tree[technology].Tier <= ProgressOf(side).Tier + 1 && (research.StudyOf(technology) is not Study study || NeedsKnowledge(side, study));

    /// <summary>True when <paramref name="idea"/> is worth something to the Faction of <paramref name="side"/>: one of its buildings, a recipe of one, or a way to improve something. Units are no ideas.</summary>
    private bool CanUse(SideId side, DefinitionId idea) => !Definitions.HasUnit(idea)
        && (Definitions.HasBuilding(idea) ? FactionOf(side).CanPlace(idea) : !Definitions.TryGetRecipe(idea, out FactoryRecipeRecord? recipe) || FactionOf(side).CanPlace(recipe.Factory));
}
