using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Something bursts in the middle: <paramref name="Damage"/> to everybody and every building within <paramref name="Cells"/> cells, whoever is alive then is hurt, and nothing is left of what stood there.
/// <paramref name="BurnsCover"/> takes all of the Cover as well. The Glade's own creatures are spared.</summary>
public sealed record Blast(int Cells, int Damage, bool BurnsCover) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.Blast(result, this);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && !mode.IsCombatOff && Cells >= 1 && Damage >= 0, owner);
}
