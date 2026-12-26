using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events;

/// <summary>What events ask of what Sides can build and make (Match.EventIdeas.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>The technologies that some Side knows and another could learn. When there are none, what some Side can build or make and another can't for want of a Tier. No further than one Tier ahead of that one, in the order of the ids.</summary>
    IReadOnlyList<DefinitionId> IdeasToLearn { get; }

    /// <summary>True when <paramref name="side"/> lacks Knowledge of technology <paramref name="idea"/>, or only its Tier keeps it from that.</summary>
    bool CanLearn(SideId side, DefinitionId idea);

    /// <summary>Gives <paramref name="side"/> <paramref name="percent"/> of the Knowledge of technology <paramref name="idea"/>. Anything else it may build or make from now on, whatever its Tier.</summary>
    void Teach(SideId side, DefinitionId idea, int percent);
}
