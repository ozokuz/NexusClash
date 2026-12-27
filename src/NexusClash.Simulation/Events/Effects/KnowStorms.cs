using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Every winner knows the next <paramref name="Storms"/> Storms from then on, whatever the phase: how strong each is and where its wind blows.</summary>
public sealed record KnowStorms(int Storms) : EventEffect
{
    internal override EventEffect Broken(int percent) => new KnowStorms(PartOf(Storms, percent));

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.KnowStorms(side, Storms);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null && Storms >= 1, owner);
}
