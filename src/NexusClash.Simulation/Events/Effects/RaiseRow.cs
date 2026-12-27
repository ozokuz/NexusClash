using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What stands in the middle is gone, and the winner has a row of <paramref name="Count"/> finished <paramref name="Building"/> instead, every <paramref name="Spacing"/> cells along the line from its HQ through the Glade. One is left out where there is no room.</summary>
public sealed record RaiseRow(DefinitionId Building, int Count, int Spacing) : EventEffect
{
    internal override System.Collections.Generic.IEnumerable<DefinitionId> Buildings => [Building];

    internal override EventEffect Broken(int percent) => this with { Count = PartOf(Count, percent) };

    internal override bool NeedsMiddle => true;

    internal override void Apply(IEventHost host, ContestResult result) => host.RaiseRow(result, Building, Count, Spacing);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1 && Spacing >= 1, owner);
}
