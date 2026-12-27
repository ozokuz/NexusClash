using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>Somewhere people go with Goods or an answer, and that asks things of the match through <see cref="IEventHost"/>: a Map event, or a neutral people.</summary>
internal abstract class EventSite
{
    /// <summary>What an Order names.</summary>
    public abstract EntityId Id { get; }

    /// <summary>The event or the people it is.</summary>
    public abstract DefinitionId Event { get; }

    /// <summary>Its places, as numbers in <see cref="Matches.Match.GroundsForEvents"/>. It is one and the same wherever one goes.</summary>
    public abstract List<int> Grounds { get; }

    /// <summary>The draws of its own.</summary>
    public abstract MatchRandom Random { get; }

    /// <summary>What takes the Goods that are brought here; null when it takes none now.</summary>
    public abstract ITakesDeliveries? Taker { get; }

    /// <summary>True when it asks for Goods again and again, so that Carts keep driving for it.</summary>
    public virtual bool AsksAgain => false;
}
