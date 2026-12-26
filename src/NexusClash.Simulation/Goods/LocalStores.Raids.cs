using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Goods that leave a store or a Cart without its Side having sent anybody for them. What is reserved is promised only among those of one
/// Side, so an enemy takes what lies there; whoever was promised it finds less, or goes on with something else.
/// </summary>
public sealed partial class LocalStores
{
    /// <summary>
    /// Takes up to <paramref name="most"/> of the Good <paramref name="building"/> holds most of, the first of equals in the match's order, out
    /// of its Out-tray, its Depot, heap, Granary or counter and last its In-tray; a paper before anything else, waste only where there is nothing better, and null when they are empty. What nobody was promised goes first. The caller has it in hand then.
    /// </summary>
    internal GoodAmount? Rob(EntityId building, int most)
    {
        if (At(building) is not BuildingStores at)
        {
            return null;
        }

        GoodsStore[] stores = [.. new[] { at.OutTray, at.Depot, at.Heap, at.Larder, at.OnShelf, at.Counter, at.Guests, at.InTray }.OfType<GoodsStore>()];
        int good = -1;
        int held = 0;
        for (int i = 0; i < Ledger.InPlay; i++)
        {
            int lies = stores.Sum(store => store.Held(i));
            bool isBetter = lies > 0 && (good < 0 || WorthOf(i) > WorthOf(good) || (WorthOf(i) == WorthOf(good) && lies > held));
            (good, held) = isBetter ? (i, lies) : (good, held);
        }

        if (good < 0)
        {
            return null;
        }

        int amount = SimMath.Min(most, held);
        int left = amount;
        foreach (bool evenPromised in new[] { false, true })
        {
            foreach (GoodsStore store in stores)
            {
                int taken = SimMath.Min(left, evenPromised ? store.Held(good) : store.Usable(good));
                BreakPromises(at, store, good, taken - store.Usable(good));
                Change(at, store, good, held: -taken);
                left -= taken;
            }
        }

        return new GoodAmount(_goods[good], amount);

        int WorthOf(int which) => which >= _firstPaper ? 2 : _isWaste[which] ? 0 : 1;
    }

    /// <summary><paramref name="carrier"/> lost <paramref name="amount"/> of what it brings: it needs that much less room where it goes.</summary>
    internal void Shorten(EntityId carrier, int amount)
    {
        if (_hauls.TryGetValue(carrier, out Haul haul))
        {
            Shorten(haul, SimMath.Min(amount, haul.Amount));
        }
    }

    /// <summary>How much of the crate <paramref name="pile"/> is promised to carriers of <paramref name="side"/> on their way to it.</summary>
    internal int PromisedOf(EntityId pile, SideId side)
    {
        int promised = 0;
        foreach (Haul haul in _hauls.Values)
        {
            promised += haul.IsFromGround && haul.From == pile && At(haul.To)?.Side == side ? haul.Amount : 0;
        }

        return promised;
    }

    /// <summary><paramref name="carrier"/> takes <paramref name="amount"/> out of the crate it was promised, which may hold less than that by now.</summary>
    internal void PickUpCrate(EntityId carrier, int amount)
    {
        Shorten(carrier, _hauls[carrier].Amount - amount);
        if (_hauls.TryGetValue(carrier, out Haul haul))
        {
            _hauls[carrier] = haul with { From = EntityId.None };
        }
    }

    /// <summary>
    /// <paramref name="building"/> belongs to <paramref name="side"/> now, with all that lies in it. Whoever was on the way to it with Goods or
    /// for some lets go of them, and nobody hauls for it any more.
    /// </summary>
    internal void PassTo(EntityId building, SideId side)
    {
        if (At(building) is not BuildingStores at)
        {
            return;
        }

        CancelHaulsAt(building);
        LetHaulersGo(building);
        foreach (GoodsStore? store in new[] { at.InTray, at.OutTray, at.Depot, at.Heap, at.Larder, at.OnShelf })
        {
            for (int good = 0; store != null && good < Ledger.InPlay; good++)
            {
                _usable[IndexOf(at.Side)][good] -= store.Usable(good);
                _usable[IndexOf(side)][good] += store.Usable(good);
            }
        }

        Array.Clear(_available);
        at.PassTo(side);
        ForgetCircles();
    }

    /// <summary>
    /// <paramref name="building"/> stands at <paramref name="position"/> now, with all that lies in it, and in the circle of whatever Depot serves
    /// that place. Whoever was on the way to it with Goods or for some lets go of them, and its haulers do too: they were near where it stood.
    /// </summary>
    internal void MoveTo(EntityId building, Vector3 position)
    {
        if (At(building) is BuildingStores at)
        {
            CancelHaulsAt(building);
            LetHaulersGo(building);
            at.MoveTo(position);
            ForgetCircles();
        }
    }

    /// <summary>Takes <paramref name="amount"/> of what is promised in <paramref name="store"/> away from those on their way to it, whoever has the highest id first.</summary>
    private void BreakPromises(BuildingStores at, GoodsStore store, int good, int amount)
    {
        foreach (Haul haul in amount > 0 ? _hauls.Values.Reverse().ToList() : [])
        {
            if (amount > 0 && haul.From == at.Building && haul.FromRole == store.Role && haul.Good == _goods[good])
            {
                int broken = SimMath.Min(amount, haul.Amount);
                Shorten(haul, broken);
                amount -= broken;
            }
        }
    }

    private void Shorten(Haul haul, int amount)
    {
        int good = IndexOf(haul.Good);
        if (!haul.IsPickedUp && !haul.IsFromGround)
        {
            Change(EndOf(haul.From, haul.FromRole), good, leaving: -amount);
        }

        Change(EndOf(haul.To, haul.ToRole), good, coming: -amount);
        if (amount >= haul.Amount)
        {
            _hauls.Remove(haul.Carrier);
        }
        else
        {
            _hauls[haul.Carrier] = haul with { Amount = haul.Amount - amount };
        }
    }
}
