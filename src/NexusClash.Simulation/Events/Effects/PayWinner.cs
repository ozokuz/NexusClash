using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Pays whoever gave the answer <paramref name="Credits"/>, as for Goods.</summary>
public sealed record PayWinner(int Credits) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.PayForGoods(side, Economy.Credits.Of(Credits));
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && Credits >= 1, owner);
}
