using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What hangs in the middle of the Glade drifts off to the tallest building near it, whoever owns that: <paramref name="Damage"/> damage each second to everything within <paramref name="Cells"/> cells below it, and for <paramref name="Seconds"/> seconds more once it is there</summary>
public sealed record LoosenStar(int Damage, int Cells, int Seconds) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.LoosenStar(result, Damage, Cells, Seconds);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && Damage >= 1 && Cells >= 1 && Seconds >= 1, owner);
}
