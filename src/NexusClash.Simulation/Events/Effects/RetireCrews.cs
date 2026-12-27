using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The crews of the winner's buildings in the Glade are old and leave the match for good.</summary>
public sealed record RetireCrews : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.RetireCrews(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
