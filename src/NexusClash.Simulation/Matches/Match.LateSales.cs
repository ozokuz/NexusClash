using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>Sales that move the price later (<see cref="DelaySales"/>), of what a Side made itself. The rest is in Match.BoughtGoods.cs.</summary>
public sealed partial class Match
{
    /// <summary>How long what <paramref name="side"/> sells takes to its Shelf, in seconds: the longest of its cards. 0 without one.</summary>
    private int DelayOf(SideId side)
    {
        int longest = 0;
        foreach (DelaySales delay in EffectsFor<DelaySales>(side))
        {
            longest = SimMath.Max(longest, delay.Seconds);
        }

        return longest;
    }

    /// <summary>Puts what was sold long enough ago on its Shelf.</summary>
    private void LandLateSales(Market market)
    {
        for (int i = 0; i < _sales?.Late.Count;)
        {
            LateSale sale = _sales.Late[i];
            if (sale.LandsAt > _tick)
            {
                i++;
                continue;
            }

            market.Put(sale.Good, sale.Amount);
            _sales.Late.RemoveAt(i);
        }
    }

    private void WalkLateSales(IStateWalker walker)
    {
        if (_sales is SalesLedger ledger)
        {
            ledger.Walk(walker);
            WalkList<LateSale>(walker, ledger.Late, sale => LateSale.Walk(walker, sale));
        }
    }
}
