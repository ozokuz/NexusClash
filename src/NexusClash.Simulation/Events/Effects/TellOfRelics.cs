using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Whose"/> knows from now on where every Relic is, and hears of each one that turns up</summary>
public sealed record TellOfRelics(Whose Whose) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.TellOfRelics(result, Whose);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && System.Enum.IsDefined(Whose), owner);
}
