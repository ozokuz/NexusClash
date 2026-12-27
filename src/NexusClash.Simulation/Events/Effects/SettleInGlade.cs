using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What stands in the middle of the Glade becomes <paramref name="Building"/> of the winner, finished. It has to fit there.</summary>
public sealed record SettleInGlade(DefinitionId Building) : EventEffect
{
    internal override System.Collections.Generic.IEnumerable<DefinitionId> Buildings => [Building];

    /// <summary>How much of its health it has.</summary>
    public int HealthPercent { get; init; } = 100;

    internal override EventEffect Broken(int percent) => this with { HealthPercent = percent };

    internal override bool NeedsMiddle => true;

    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Winners.Any())
        {
            host.SettleInGlade(result, result.Winners.First(), Building, HealthPercent);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}
