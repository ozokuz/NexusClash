using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The people of whoever gave the answer are glad of it: <paramref name="Steps"/> steps on their mood for <paramref name="WeatherCycles"/> Weather cycles, but never above the best. Below 0 they are ashamed of it.</summary>
public sealed record LiftMood(int Steps, int WeatherCycles) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.LiftMood(result, Steps, WeatherCycles);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && mode.Weather != null && Steps != 0 && WeatherCycles >= 1, owner);
}
