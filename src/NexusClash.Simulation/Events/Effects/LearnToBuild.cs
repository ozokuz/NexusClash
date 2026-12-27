using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Whoever gives this answer may build <paramref name="Building"/> from now on, which nobody else may. The match reads that from who answered the Glade (Match.EventIdeas.cs), so there is nothing to do and nothing to remember.</summary>
public sealed record LearnToBuild(DefinitionId Building) : EventEffect
{
    internal override IEnumerable<DefinitionId> Buildings => [Building];

    internal override void Apply(IEventHost host, ContestResult result)
    {
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
