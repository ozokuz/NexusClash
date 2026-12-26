using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Everybody hears what the winner did: it gets <paramref name="Renown"/>, or loses some with a number below 0. When two share, each did it.</summary>
public sealed record GiveRenown(int Renown) : EventEffect
{
    /// <summary>Nobody is praised for breaking in, and what was bad is no better for it.</summary>
    internal override EventEffect? Broken(int percent) => Renown < 0 ? this : null;

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.GiveRenown(side, Renown);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Renown != 0, owner);
}
