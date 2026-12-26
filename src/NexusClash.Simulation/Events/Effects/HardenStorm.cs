using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Storm that is on or comes next is <paramref name="Steps"/> steps harder for everybody, even beyond the hardest there is.</summary>
public sealed record HardenStorm(int Steps) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.HardenStorm(Steps);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null && Steps >= 1, owner);
}
