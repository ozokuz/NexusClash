using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events;

/// <summary>
/// What one does at a Map event and who comes first, as numbers. Each kind is a record of its own here with a <see cref="Contest"/> that plays it, together in one file in Events/Contests; nothing else asks which kind it is.
/// </summary>
public abstract record ContestRules
{
    /// <summary>The contest before anything is drawn: what a Keyframe is read into, too.</summary>
    internal abstract Contest Create();

    /// <summary>True when it could be held now. Asked when an event is planned, long before its Call.</summary>
    internal virtual bool CanOpen(IEventHost host) => true;

    /// <summary>The cards it plays while it is open, so that the match knows them.</summary>
    internal virtual IEnumerable<CardRecord> Cards => [];

    /// <summary>The neutral Units it sends out, so that the match has them.</summary>
    internal virtual IEnumerable<DefinitionId> Walkers => [];

    /// <summary>The Goods it gives, so that the match has them.</summary>
    internal virtual IEnumerable<GoodAmount> Goods => [];

    /// <summary>False when it asks for something that nobody has in a match with these <paramref name="goods"/>: then the event doesn't come there.</summary>
    internal virtual bool CanBeMet(IReadOnlySet<DefinitionId> goods) => true;

    /// <summary>False when it is about something that a match with <paramref name="economy"/> doesn't have, such as Claims: then the event isn't in its deck.</summary>
    internal virtual bool Suits(EconomyRecord economy) => true;

    /// <summary>True for one that nobody can win alone, or not soon enough: it asks everybody for help, and takes promises, in its first phase.</summary>
    public virtual bool AsksForHelp => false;

    /// <summary>The Goods that help is, for one that <see cref="AsksForHelp"/>, and how much one brings at a time; none where people help by standing at a spot.</summary>
    internal virtual (ValueList<DefinitionId> Goods, int PerTrip) Helps => ([], 0);

    /// <summary>The same with the Goods, Credits, Renown and Knowledge one gets by it at <paramref name="perMille"/> thousandths. What it asks for or takes stays, and so does one that gives none of these.</summary>
    internal virtual ContestRules WithPrize(int perMille) => this;

    internal abstract void RequireSane(string owner, MatchModeRecord mode);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"The contest of {owner} has a number that makes no sense.");
        }
    }
}
