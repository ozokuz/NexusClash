using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> of <paramref name="Unit"/> come to the Glade from <paramref name="From"/>, belong to it, and do <paramref name="Task"/>.</summary>
public sealed record SendCreature(DefinitionId Unit, int Count, GladePoint From, CreatureTask Task) : EventEffect
{
    internal override IEnumerable<DefinitionId> Units => [Unit];

    internal override void Apply(IEventHost host, ContestResult result) => host.SendCreatures(result, Unit, Count, From, Task);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1 && System.Enum.IsDefined(From) && Task.IsSane, owner);
}
