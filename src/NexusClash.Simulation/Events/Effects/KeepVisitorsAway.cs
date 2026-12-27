using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>It got around how nobody was there: for <paramref name="WeatherCycles"/> Weather cycles no Map event is called, and the neutral peoples keep their gifts (<see cref="IEventHost.KeepAway"/>).</summary>
public sealed record KeepVisitorsAway(int WeatherCycles) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.KeepAway(WeatherCycles);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode is { Weather: not null, Events.Open: not null } && WeatherCycles >= 1, owner);
}
