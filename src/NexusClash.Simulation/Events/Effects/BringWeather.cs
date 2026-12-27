using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Storm begins now, for everybody, and lasts <paramref name="PerMille"/> thousandths of its time. Where shocks come in place of Storms, the next one hits now.</summary>
public sealed record BringWeather(int PerMille) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.BringWeather(PerMille);

    internal override bool WaitsOutStorm => true;

    internal override bool Suits(EconomyRecord economy) => economy.Shocks != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require((mode.Weather != null || mode.Economy?.Shocks != null) && PerMille is >= 1 and <= 1000, owner);
}
