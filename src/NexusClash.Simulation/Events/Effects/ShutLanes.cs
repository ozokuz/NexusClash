using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// Nobody gets in or out through the lanes there are for <paramref name="Seconds"/> and <paramref name="WeatherCycles"/>; a new lane somewhere else is open. With <paramref name="NeedsCreature"/> a creature of the Glade does it, and it ends with the
/// last of them.
/// </summary>
public sealed record ShutLanes(int Seconds, int WeatherCycles, bool NeedsCreature) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.ShutLanes(result, Seconds, WeatherCycles, NeedsCreature);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && Seconds >= 0 && WeatherCycles >= 0 && Seconds + WeatherCycles >= 1, owner);
}
