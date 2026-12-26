using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>Charges on some HQs and Depots only, which remember what each of them paid.</summary>
public sealed partial class LocalStores
{
    /// <summary>True when what <paramref name="depots"/> hold together, less what somebody will fetch, covers <paramref name="cost"/>.</summary>
    internal bool CanAfford(IReadOnlyList<EntityId> depots, GoodAmounts cost)
    {
        foreach (GoodAmount amount in cost)
        {
            int held = 0;
            foreach (EntityId depot in depots)
            {
                held += At(depot)?.Depot?.Usable(IndexOf(amount.Good)) ?? 0;
            }

            if (held < amount.Amount)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Takes <paramref name="cost"/> from <paramref name="depots"/>, the first of them first, and says what each paid. The caller asked <see cref="CanAfford(IReadOnlyList{EntityId}, GoodAmounts)"/>.</summary>
    internal List<DepotCharge> Charge(IReadOnlyList<EntityId> depots, GoodAmounts cost)
    {
        List<DepotCharge> charges = [];
        foreach (GoodAmount amount in cost)
        {
            int index = IndexOf(amount.Good);
            int left = amount.Amount;
            foreach (EntityId depot in depots)
            {
                if (At(depot) is { Depot: GoodsStore store } at && SimMath.Min(left, store.Usable(index)) is > 0 and int taken)
                {
                    Change(at, store, index, held: -taken);
                    charges.Add(new DepotCharge(depot, at.Position, amount.Good, taken));
                    left -= taken;
                }
            }

            Ledger.Note(GoodsFlow.Used, index, amount.Amount - left);
        }

        return charges;
    }

    /// <summary>Puts <paramref name="amount"/> of <paramref name="good"/> that was paid once into the HQ or Depot <paramref name="depot"/>, however full it is; false when <paramref name="side"/> has none there.</summary>
    internal bool TryPayBack(SideId side, EntityId depot, DefinitionId good, int amount)
    {
        if (At(depot) is not { Depot: GoodsStore store } at || at.Side != side)
        {
            return false;
        }

        Ledger.Note(GoodsFlow.Deposited, IndexOf(good), amount);
        Change(at, store, IndexOf(good), held: amount);
        return true;
    }
}
