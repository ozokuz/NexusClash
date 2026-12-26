using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The crew that gave the answer comes out hurt.</summary>
public sealed record HurtCrew : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.HurtCrew(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
