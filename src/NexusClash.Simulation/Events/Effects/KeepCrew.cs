using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> of the winner's crew never come home.</summary>
public sealed record KeepCrew(int Count) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.KeepCrew(result, Count);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Count >= 1, owner);
}
