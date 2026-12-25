using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of trades over the fence: the two Sides their own, Spectators all of them, nobody else any.</summary>
public static partial class Observer
{
    private static ValueList<FenceView> FencesOf(Match match, SideId? viewer)
    {
        IEnumerable<FenceTrade> known = viewer is SideId side
            ? match.Fences.Where(trade => trade.IsBetween(side)).Concat(match.PossibleFencesOf(side))
            : match.Fences;
        return [.. known.Select(trade => new FenceView(trade.Maker, trade.User, trade.Good, trade.State, trade.OfferedBy))];
    }
}
