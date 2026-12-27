using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What lies in the middle gets up. After <paramref name="WarnSeconds"/> seconds it walks straight ahead until it is off the Map: where it looks, or at the nearest rival of the winner when <paramref name="IsTurned"/> is true. Everything below its feet takes <paramref name="Damage"/> damage each second</summary>
public sealed record SendGiant(bool IsTurned, int Damage, int WarnSeconds) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.SendGiant(result, IsTurned, Damage, WarnSeconds);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && Damage >= 2 && WarnSeconds >= 0, owner);
}
