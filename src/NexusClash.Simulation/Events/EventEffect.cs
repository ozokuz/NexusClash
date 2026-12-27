using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events;

/// <summary>
/// Something a Map event brings when it closes, as numbers: a reward, or what happens when nobody came. Each is a record of its own in Events/Effects that does it by itself.
/// </summary>
public abstract record EventEffect
{
    /// <summary>The cards it plays, so that the match knows them.</summary>
    internal virtual IEnumerable<CardRecord> Cards => [];

    /// <summary>The Goods it gives, so that the match knows those too.</summary>
    internal virtual IEnumerable<GoodAmount> Goods => [];

    /// <summary>The Units it sends out, so that the match knows them.</summary>
    internal virtual IEnumerable<DefinitionId> Units => [];

    /// <summary>The buildings it puts up.</summary>
    internal virtual IEnumerable<DefinitionId> Buildings => [];

    /// <summary>The things it gives somebody to carry.</summary>
    internal virtual IEnumerable<Glades.BurdenRecord> Burdens => [];

    /// <summary>Itself, and the effects it is made of.</summary>
    internal virtual IEnumerable<EventEffect> WithParts() => [this];

    /// <summary>Why it would be for nothing now if <paramref name="side"/> chose it in a Glade.</summary>
    internal virtual OrderRejection Check(IEventHost host, SideId side) => OrderRejection.None;

    /// <summary>False when <paramref name="side"/> has yet to learn that this can be done: a Choice with it isn't shown to it then.</summary>
    internal virtual bool IsKnownTo(IEventHost host, SideId side) => true;

    /// <summary>The technology it would be about if <paramref name="side"/> chose it now; null for one that teaches none.</summary>
    internal virtual DefinitionId? LessonFor(IEventHost host, SideId side) => null;

    /// <summary>What a crew that breaks into a Glade gets of it, for <paramref name="percent"/> of the reward; null when it can't be had so. What isn't an amount is the same.</summary>
    internal virtual EventEffect? Broken(int percent) => this;

    /// <summary>True when a crew that breaks in simply goes without it, whatever else the Choice brings.</summary>
    internal virtual bool IsLostByForce => false;

    /// <summary>True when it does nothing while a Storm is on: a Choice with it waits until that is over.</summary>
    internal virtual bool WaitsOutStorm => false;

    /// <summary>True when it is about what stands in the middle of the Glade, so that nobody has it once that is gone.</summary>
    internal virtual bool NeedsMiddle => false;

    /// <summary><paramref name="percent"/> of <paramref name="amount"/>, rounded up.</summary>
    private protected static int PartOf(int amount, int percent) => (int)((((long)amount * percent) + 99) / 100);

    internal abstract void Apply(IEventHost host, ContestResult result);

    /// <summary>The same with what it brings at <paramref name="perMille"/> thousandths, where Goods are paid for only what goes beyond their price. One without a prize, or with one that lasts, such as a Claim, stays as it is.</summary>
    internal virtual EventEffect WithPrize(int perMille) => this;

    /// <summary>False when it is about something that a match with <paramref name="economy"/> doesn't have, such as Claims: then the event isn't in its deck, and a Glade does without the effect.</summary>
    internal virtual bool Suits(EconomyRecord economy) => true;

    internal abstract void RequireSane(string owner, MatchModeRecord mode);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"An effect of {owner} has a number that makes no sense, or can't work in this mode.");
        }
    }
}
