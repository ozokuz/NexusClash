using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Ends whatever goes on in the Glade again and again (<see cref="Repeat"/>), and lets everybody go whom it called.</summary>
public sealed record EndRepeats : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.EndRepeats(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}
