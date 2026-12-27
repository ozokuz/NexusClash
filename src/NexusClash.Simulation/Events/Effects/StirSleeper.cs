using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What sleeps in the Glade is <paramref name="PerMille"/> thousandths nearer to waking, and <paramref name="QuietPerMinute"/> further from it again with each minute in which nobody does this. Once it is awake <paramref name="Woken"/> happens to whoever did it, and the Glade is over.</summary>
public sealed record StirSleeper(int PerMille, int QuietPerMinute, ValueList<EventEffect> Woken) : EventEffect
{
    internal override IEnumerable<EventEffect> WithParts() => Woken.SelectMany(part => part.WithParts()).Prepend(this);

    internal override void Apply(IEventHost host, ContestResult result) => host.StirSleeper(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && PerMille is >= 1 and <= 1000 && QuietPerMinute >= 0, owner);
}
