using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What nobody bid for goes on its Shelf all at once.</summary>
public sealed record LotToMarket : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        if (result.Lot is GoodAmount lot)
        {
            host.PutOnShelf(lot.Good, lot.Amount);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null, owner);
}
