using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Tells every winner exactly what is inside <paramref name="Count"/> other Glades that are closed: the nearest, or the next where they are called one after the other.</summary>
/// <param name="WaitsForCalm">True when it is told as the next Calm begins, in a world with Storms.</param>
public sealed record TellOfGlades(int Count, bool WaitsForCalm) : EventEffect
{
    internal override EventEffect Broken(int percent) => this with { Count = PartOf(Count, percent) };

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.TellOfGlades(result, side, Count, WaitsForCalm);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Count >= 1 && mode.Glades != null, owner);
}
