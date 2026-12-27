using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What stood in the middle of the Glade is gone, and one can walk there.</summary>
public sealed record ClearMiddle : EventEffect
{
    internal override bool NeedsMiddle => true;

    internal override void Apply(IEventHost host, ContestResult result) => host.ClearMiddle(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}
