using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The Bill on an HQ: a store that takes just what its Side chose to pay with. Everything that is brought to the HQ goes to the Bill first
/// while that lacks it, and haulers take what the HQ holds already over to it as well. While the HQ is closed afterwards nothing goes in or out.
/// </summary>
public sealed partial class LocalStores
{
    /// <summary>True while the Bill on <paramref name="building"/> has room for <paramref name="good"/>.</summary>
    internal bool BillLacks(EntityId building, DefinitionId good) => At(building)?.Bill?.RoomFor(IndexOf(good)) > 0;

    /// <summary>True while the Bill on <paramref name="building"/> lacks a Good that lies somewhere in its Side's stores.</summary>
    internal bool BillLacksWhatLies(EntityId building) => At(building) is { Bill: GoodsStore bill } at && LacksWhatLies(at.Side, bill);

    /// <summary>How much of <paramref name="good"/> has still to reach the Construction site <paramref name="building"/>; 0 when it is none.</summary>
    internal int SiteLacks(EntityId building, DefinitionId good) => At(building)?.Site is GoodsStore site ? SimMath.Max(0, site.LimitOf(IndexOf(good)) - site.Held(IndexOf(good))) : 0;

    /// <summary>True while the Construction site <paramref name="building"/> lacks a Good that lies somewhere in its Side's stores, and stands in no circle, so no hauler brings it.</summary>
    internal bool SiteWaitsForHands(EntityId building) => At(building) is { Site: GoodsStore site } at && CircleOf(building) == null && LacksWhatLies(at.Side, site);

    /// <summary>True while haulers can finish the supply of the Construction site <paramref name="building"/>: it stands in a circle, and of whatever it still lacks some lies in its Side's stores.</summary>
    internal bool HaulersCanSupply(EntityId building)
    {
        if (At(building) is not { Site: GoodsStore site } at || CircleOf(building) == null)
        {
            return false;
        }

        int[] usable = _usable[IndexOf(at.Side)];
        for (int good = 0; good < usable.Length; good++)
        {
            if (usable[good] <= 0 && site.RoomFor(good) > 0)
            {
                return false;
            }
        }

        return true;
    }

    private bool LacksWhatLies(SideId side, GoodsStore taker)
    {
        int[] usable = _usable[IndexOf(side)];
        for (int good = 0; good < usable.Length; good++)
        {
            if (usable[good] > 0 && taker.RoomFor(good) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Makes <paramref name="due"/> what the Bill on <paramref name="building"/> asks for. What was brought and it doesn't ask for any more
    /// goes back (<see cref="SetDue"/>), and nobody walks on for it.
    /// </summary>
    internal GoodAmounts SetBill(EntityId building, GoodAmounts due)
    {
        BuildingStores at = At(building)!;
        return SetDue(at, at.Bill ??= NewStore(StoreRole.Bill), due);
    }

    /// <summary>
    /// Makes <paramref name="due"/> all that is brought to <paramref name="bill"/>, a store that is spoken for. What it has too much of then goes into the Depot
    /// that serves the place, however full that is. It never crosses the Map: what no Depot serves is returned, for the caller to leave on the ground there.
    /// </summary>
    internal GoodAmounts SetDue(BuildingStores at, GoodsStore bill, GoodAmounts due)
    {
        List<GoodAmount> left = [];
        SetLimits(bill, due);
        for (int good = 0; good < Ledger.InPlay; good++)
        {
            if (bill.Held(good) + bill.Coming(good) <= bill.LimitOf(good))
            {
                continue;
            }

            CancelHaulsTo(at.Building, bill.Role, _goods[good]);
            int over = bill.Held(good) - bill.LimitOf(good);
            if (over > 0)
            {
                Change(at, bill, good, held: -over);
                if (DepotServing(at.Side, at.Position) is { Depot: GoodsStore store } depot)
                {
                    Change(depot, store, good, held: over);
                }
                else
                {
                    left.Add(new GoodAmount(_goods[good], over));
                }
            }
        }

        return [.. left];
    }

    /// <summary>Takes the Bill off <paramref name="building"/> with everything on it going back (<see cref="SetDue"/>), as when its Side calls the upgrade off.</summary>
    internal GoodAmounts DropBill(EntityId building)
    {
        GoodAmounts left = SetBill(building, []);
        At(building)!.Bill = null;
        return left;
    }

    /// <summary>Takes the paid Bill off <paramref name="building"/>: what is on it is used up.</summary>
    internal void UseBill(EntityId building)
    {
        BuildingStores at = At(building)!;
        for (int good = 0; at.Bill is GoodsStore bill && good < Ledger.InPlay; good++)
        {
            Ledger.Note(GoodsFlow.Used, good, bill.Held(good));
            Change(at, bill, good, held: -bill.Held(good));
        }

        at.Bill = null;
    }

    /// <summary>Uses up <paramref name="amount"/> of <paramref name="good"/> from the Bill on <paramref name="building"/> once all of that is there; false before.</summary>
    internal bool TryUseFromBill(EntityId building, DefinitionId good, int amount)
    {
        int index = IndexOf(good);
        if (At(building) is not { Bill: GoodsStore bill } at || bill.Held(index) < amount)
        {
            return false;
        }

        Ledger.Note(GoodsFlow.Used, index, amount);
        Change(at, bill, index, held: -amount);
        return true;
    }

    /// <summary>True when everything the Bill on <paramref name="building"/> asks for is there.</summary>
    internal bool IsBillPaid(EntityId building)
    {
        GoodsStore? bill = At(building)?.Bill;
        for (int good = 0; bill != null && good < Ledger.InPlay; good++)
        {
            if (bill.Held(good) < bill.LimitOf(good))
            {
                return false;
            }
        }

        return bill != null;
    }

    /// <summary>Closes the stores of <paramref name="building"/> or opens them again. What lies there stays, but counts for nobody meanwhile; every Haul to it and from it ends. Its haulers wait until it opens: Carts would take them for good.</summary>
    internal void SetShut(EntityId building, bool isShut)
    {
        if (At(building) is not BuildingStores at || at.IsShut == isShut)
        {
            return;
        }

        CancelHaulsAt(building);
        int side = IndexOf(at.Side);
        foreach (GoodsStore store in at.All)
        {
            for (int good = 0; !store.IsSpokenFor && good < Ledger.InPlay; good++)
            {
                _usable[side][good] += isShut ? -store.Usable(good) : store.Usable(good);
            }
        }

        at.IsShut = isShut;
        _available[side] = null;
    }

    private void CancelHaulsTo(EntityId building, StoreRole role, DefinitionId good)
    {
        List<EntityId> carriers = [];
        foreach (Haul haul in _hauls.Values)
        {
            if (haul.To == building && haul.ToRole == role && haul.Good == good)
            {
                carriers.Add(haul.Carrier);
            }
        }

        foreach (EntityId carrier in carriers)
        {
            Cancel(carrier);
        }
    }
}
