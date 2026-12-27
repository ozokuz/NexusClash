using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Does its <paramref name="Parts"/> again and again in the Glade, for whoever gave the answer: every <paramref name="EverySeconds"/>, or with each Storm. It goes on after the Glade is answered, until it came <paramref name="Times"/> times,
/// 0 for no limit, or an <see cref="EndRepeats"/> ends it.
/// </summary>
public sealed record Repeat(BeatKind On, int EverySeconds, int Times, ValueList<EventEffect> Parts) : EventEffect
{
    internal override IEnumerable<EventEffect> WithParts() => Parts.SelectMany(part => part.WithParts()).Prepend(this);

    internal override void Apply(IEventHost host, ContestResult result) => host.Repeat(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) =>
        Require(mode.Glades != null && System.Enum.IsDefined(On) && Times >= 0 && Parts.Count > 0 && (On == BeatKind.Seconds ? EverySeconds >= 1 : mode.Weather != null), owner);
}
