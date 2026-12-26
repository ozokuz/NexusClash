using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The winner may forbid all attacks on the Map once in a Weather cycle, for <paramref name="Seconds"/>.</summary>
public sealed record TakeChair(int Seconds) : EventEffect
{
    internal override EventEffect? Broken(int percent) => null;

    internal override void Apply(IEventHost host, ContestResult result) => host.TakeChair(result, Seconds);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null && Seconds >= 1, owner);
}
