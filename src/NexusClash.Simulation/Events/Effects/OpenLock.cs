using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>One of <paramref name="Locks"/> locks opens, and nothing else happens until the last one does. Whoever opens that one gets <paramref name="Last"/>, and the Side of each lock before it <paramref name="Others"/>.</summary>
public sealed record OpenLock(int Locks, ValueList<EventEffect> Last, ValueList<EventEffect> Others) : EventEffect
{
    internal override IEnumerable<EventEffect> WithParts() => Last.Concat(Others).SelectMany(part => part.WithParts()).Prepend(this);

    internal override void Apply(IEventHost host, ContestResult result) => host.OpenLock(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Survey != null && Locks >= 1 && Last.Count > 0, owner);
}
