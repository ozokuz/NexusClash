using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Everybody hears the worst that the winner did, and from then on nobody can bring a case for anything it did until now.</summary>
public sealed record ForgiveDeeds : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.ForgiveDeeds(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}
