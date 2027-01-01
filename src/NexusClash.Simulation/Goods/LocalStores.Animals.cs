using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>What lies open to animals that take things (<see cref="TakesGoods"/>): what was brought to a Construction site, and a full Out-tray.</summary>
public sealed partial class LocalStores
{
    /// <summary>The Good an animal would take from <paramref name="building"/>; null when nothing there lies open.</summary>
    internal DefinitionId? OpenAt(EntityId building) => At(building) is BuildingStores at && FindOpen(at) is (GoodsStore, int) open ? _goods[open.Item2] : null;

    /// <summary>Takes one of what lies open at <paramref name="building"/>, even if somebody was promised it; null when there is nothing. The caller has it in hand then.</summary>
    internal DefinitionId? TakeOpen(EntityId building)
    {
        if (At(building) is not BuildingStores at || FindOpen(at) is not (GoodsStore store, int good))
        {
            return null;
        }

        BreakPromises(at, store, good, 1 - store.Usable(good));
        Change(at, store, good, held: -1);
        return _goods[good];
    }

    private (GoodsStore Store, int Good)? FindOpen(BuildingStores at)
    {
        for (int good = 0; good < Ledger.InPlay; good++)
        {
            if (at.Site?.Held(good) > 0)
            {
                return (at.Site, good);
            }

            if (at.OutTray is GoodsStore tray && tray.LimitOf(good) > 0 && tray.Held(good) >= tray.LimitOf(good))
            {
                return (tray, good);
            }
        }

        return null;
    }
}
