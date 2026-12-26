using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Every creature of the Glade does <paramref name="Task"/> from now on.</summary>
public sealed record DirectCreatures(CreatureTask Task) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.DirectCreatures(result, Task);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Task.IsSane, owner);
}
