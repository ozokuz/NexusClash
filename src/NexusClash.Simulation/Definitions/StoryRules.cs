using System;
using System.Collections.Generic;
using NexusClash.Simulation.Events;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A chain of Map events: one story in three steps, each of which takes the place of an ordinary event. Which card the second step is follows from what was done at the first, and so on. A match has one at most. Each
/// kind of story is a record of its own in Events/Stories, with the <see cref="Story"/> that remembers what was done.
/// </summary>
/// <param name="Id">What the views and texts call it.</param>
/// <param name="First">The event it begins with.</param>
/// <param name="LeastBetween">How many other events come between two steps, at least and at most.</param>
public abstract record StoryRules(DefinitionId Id, DefinitionId First, int LeastBetween, int MostBetween)
{
    /// <summary>The events of all its later steps. None of them comes by itself.</summary>
    public abstract IEnumerable<DefinitionId> Later { get; }

    /// <summary>The Units that live in the match between its steps.</summary>
    internal virtual IEnumerable<DefinitionId> Units => [];

    /// <summary>The buildings it puts up.</summary>
    internal virtual IEnumerable<DefinitionId> Buildings => [];

    /// <summary>The story before anything happened: what a Keyframe is read into, too.</summary>
    internal abstract Story Create();

    internal void RequireSane(string owner, MatchModeRecord mode)
    {
        MapEventsRecord events = mode.Events!;
        HashSet<DefinitionId> cards = [First, .. Later];
        bool isSane = LeastBetween >= 1 && MostBetween >= LeastBetween && IsSaneIn(mode);
        foreach (DefinitionId card in cards)
        {
            isSane &= events.Get(card) is { Kind: MapEventKind.Chain, Returns: 0 };
        }

        if (!isSane)
        {
            throw new ArgumentException($"Story \"{Id}\" of {owner} has a number that makes no sense, or an event that is no step of a chain.");
        }
    }

    /// <summary>True when its numbers make sense and <paramref name="mode"/> has what it is about.</summary>
    private protected abstract bool IsSaneIn(MatchModeRecord mode);
}
