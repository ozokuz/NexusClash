using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// The animals in the middle of the Glade, <paramref name="Count"/> of the neutral Unit <paramref name="Unit"/>, walk to the HQ of the winner in file, each setting off <paramref name="SecondsApart"/> after the one before. Each one that comes within <paramref name="HomeReach"/> metres of it brings
/// <paramref name="AtHome"/> and is gone. Whoever gives this answer after another takes over those still under way. One that dies brings nothing.
/// </summary>
public sealed record LeadHome(DefinitionId Unit, int Count, float HomeReach, float SecondsApart, ValueList<EventEffect> AtHome) : EventEffect
{
    internal override IEnumerable<DefinitionId> Units => [Unit];

    internal override IEnumerable<EventEffect> WithParts() => AtHome.SelectMany(effect => effect.WithParts()).Prepend(this);

    internal override EventEffect Broken(int percent) => this with { Count = PartOf(Count, percent) };

    internal override bool NeedsMiddle => true;

    internal override void Apply(IEventHost host, ContestResult result) => host.LeadHome(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1 && HomeReach > 0f && SecondsApart >= 0f && AtHome.Count > 0, owner);
}
