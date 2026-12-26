using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The Cover of every Glade within <paramref name="Within"/> cells, or of all on the Map when that is 0, is only <paramref name="Cells"/> cells thick from then on, and gone at 0. One with a gate stays as it is.</summary>
public sealed record ThinCovers(int Cells, int Within) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.ThinCovers(result, Cells, Within);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades?.Camp != null && Cells >= 0 && Within >= 0, owner);
}
