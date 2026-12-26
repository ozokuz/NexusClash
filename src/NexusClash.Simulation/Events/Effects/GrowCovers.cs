using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>On every other Glade the cell of its Cover that was cleared last grows back, where nobody stands and an open one still has a way in. One with a gate stays as it is.</summary>
public sealed record GrowCovers : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.GrowCovers(result);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null, owner);
}
