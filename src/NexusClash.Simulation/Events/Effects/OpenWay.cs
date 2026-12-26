using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Makes a straight way through the whole Glade that everybody can use, with a <paramref name="Road"/> on it that goes on for up to <paramref name="Beyond"/> cells on both sides, as far as nothing stands there. What stands in the middle stays and
/// is in nobody's way any more.
/// </summary>
/// <param name="Gate">A building of the winner across the way, on the side away from its HQ; null for none.</param>
public sealed record OpenWay(RoadKind Road, int Beyond, DefinitionId? Gate) : EventEffect
{
    internal override IEnumerable<DefinitionId> Buildings => Gate is DefinitionId gate ? [gate] : [];

    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Winners.Any())
        {
            host.OpenWay(result, result.Winners.First(), this);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode is { Glades: not null, Roads: not null } && Road is RoadKind.Dirt or RoadKind.Paved && Beyond >= 0, owner);
}
