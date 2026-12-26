using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Storm of now is over at once, for everybody</summary>
public sealed record EndStorm : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.EndStorm(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null, owner);
}
