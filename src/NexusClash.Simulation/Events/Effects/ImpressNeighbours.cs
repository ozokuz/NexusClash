using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The people that lives nearest to the Glade saw it: it likes the winner <paramref name="Liking"/> more, or less with a number below 0. Nothing happens in a match without peoples, and a grudge stays a grudge.</summary>
public sealed record ImpressNeighbours(int Liking) : EventEffect
{
    /// <summary>As with <see cref="GiveRenown"/>.</summary>
    internal override bool IsLostByForce => Liking > 0;

    internal override void Apply(IEventHost host, ContestResult result) => host.ImpressNeighbours(result, Liking);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Liking != 0 && mode.Events?.Peoples != null, owner);
}
