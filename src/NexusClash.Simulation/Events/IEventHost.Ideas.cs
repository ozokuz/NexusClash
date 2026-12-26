using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events;

/// <summary>What events ask of what Sides can build and make (Match.EventIdeas.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>What some Side can build or make and another can't for want of a Tier, but no further than one Tier ahead of that one, in the order of the ids.</summary>
    IReadOnlyList<DefinitionId> IdeasToLearn { get; }

    /// <summary>True when only its Tier keeps <paramref name="side"/> from <paramref name="idea"/>.</summary>
    bool CanLearn(SideId side, DefinitionId idea);

    /// <summary>From now on <paramref name="side"/> may build or make <paramref name="idea"/>, whatever its Tier.</summary>
    void Teach(SideId side, DefinitionId idea);
}
