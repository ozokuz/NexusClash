using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Count"/> Carts of the winner are pulled by a beast from then on: they need no Worker, never break and carry <paramref name="LoadPerMille"/> thousandths of a load. Those nearest its HQ get one, and where it has too few it gets a new Cart with it.</summary>
public sealed record HarnessBeasts(int Count, int LoadPerMille) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.HarnessBeasts(side, this);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Carts != null && Count >= 1 && LoadPerMille >= 1000, owner);
}
