using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;

namespace NexusClash.Simulation.Matches;

/// <summary>What Sides learned at Map events: they may build and make it before they have the Tier for it (<see cref="SideProgress.Learned"/>).</summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/> has learned, in the order it did.</summary>
    internal ValueList<DefinitionId> LearnedBy(SideId side) => _long is { Learned.Count: > 0 } ? [.. _long.Learned.Where(each => each.Side == side).Select(each => each.Idea)] : [];

    IReadOnlyList<DefinitionId> IEventHost.IdeasToLearn
    {
        get
        {
            SideId[] sides = [.. _sides.Where(side => !IsOutOfPlay(side))];
            return [.. sides.SelectMany(side => RightsOf(side).OpensAt.Keys).Distinct().OrderBy(idea => idea.Value, System.StringComparer.Ordinal)
                .Where(idea => sides.Any(side => CanUse(side, idea) && MayMake(side, idea).IsAllowed) && sides.Any(side => ((IEventHost)this).CanLearn(side, idea) && RightsOf(side).OpensAt[idea] == ProgressOf(side).Tier + 1))];
        }
    }

    bool IEventHost.CanLearn(SideId side, DefinitionId idea) => CanUse(side, idea) && MayMake(side, idea).Lock == LockReason.NeedsTier;

    void IEventHost.Teach(SideId side, DefinitionId idea) => _long!.Learned.Add(new LearnedIdea(side, idea));

    /// <summary>True when <paramref name="idea"/> is worth something to the Faction of <paramref name="side"/>: one of its buildings, a recipe of one, or a way to improve something. Units are no ideas.</summary>
    private bool CanUse(SideId side, DefinitionId idea) => !Definitions.HasUnit(idea)
        && (Definitions.HasBuilding(idea) ? FactionOf(side).CanPlace(idea) : !Definitions.TryGetRecipe(idea, out FactoryRecipeRecord? recipe) || FactionOf(side).CanPlace(recipe.Factory));
}
