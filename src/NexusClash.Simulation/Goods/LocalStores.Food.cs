using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The meals that lie at an HQ, a Depot or a Granary (<see cref="BuildingStores.Table"/>). Food in trays, on Carts and in hands feeds nobody until it gets there.
/// Whether people may eat there now is up to the match: an HQ that is closed for its next Tier feeds nobody.
/// </summary>
public sealed partial class LocalStores
{
    /// <summary>What makes a meal for the Units of each Side, the best first; empty for one that doesn't eat. Follows from its Faction, so not walked.</summary>
    private readonly (int Good, int Amount)[][] _meals;

    internal void SetMeals(SideId side, NeedRecord? need) =>
        _meals[IndexOf(side)] = need == null ? [] : System.Array.ConvertAll<GoodAmount, (int, int)>([.. need.Choices], choice => (IndexOf(choice.Good), choice.Amount));

    /// <summary>Lets what <paramref name="side"/> eats, and nothing else, into <paramref name="larder"/>.</summary>
    internal void LimitFood(GoodsStore larder, SideId side)
    {
        foreach ((int good, _) in _meals[IndexOf(side)])
        {
            larder.SetLimit(good, larder.Room);
        }
    }

    /// <summary>How many meals lie at <paramref name="at"/>, less what somebody will fetch.</summary>
    internal int MealsAt(BuildingStores at)
    {
        int meals = 0;
        if (at.Table is GoodsStore table)
        {
            foreach ((int good, int amount) in _meals[IndexOf(at.Side)])
            {
                meals += SimMath.Max(0, table.Usable(good)) / amount;
            }
        }

        return meals;
    }

    internal bool HasMeal(BuildingStores at)
    {
        if (at.Table is GoodsStore table)
        {
            foreach ((int good, int amount) in _meals[IndexOf(at.Side)])
            {
                if (table.Usable(good) >= amount)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Somebody eats one meal at <paramref name="at"/>, the best it has; which Good that was, null without any.</summary>
    internal DefinitionId? TryEat(BuildingStores at)
    {
        if (at.Table is not GoodsStore table)
        {
            return null;
        }

        foreach ((int good, int amount) in _meals[IndexOf(at.Side)])
        {
            if (table.Usable(good) >= amount)
            {
                Change(at, table, good, held: -amount);
                Ledger.Note(GoodsFlow.Eaten, good, amount);
                return _goods[good];
            }
        }

        return null;
    }

    /// <summary><paramref name="amount"/> of <paramref name="good"/> in the In-tray of <paramref name="building"/> are used up in the way <paramref name="flow"/> says; false without so many.</summary>
    internal bool TryUse(EntityId building, DefinitionId good, GoodsFlow flow, int amount = 1)
    {
        int index = IndexOf(good);
        if (At(building) is not { InTray: GoodsStore tray } at || tray.Usable(index) < amount)
        {
            return false;
        }

        Change(at, tray, index, held: -amount);
        Ledger.Note(flow, index, amount);
        return true;
    }

    /// <summary>What lies ripe in the Out-tray of <paramref name="field"/> rots, but for what somebody is on the way to fetch; how much is left then.</summary>
    internal int Rot(EntityId field, DefinitionId good)
    {
        if (At(field) is not { OutTray: GoodsStore tray } at)
        {
            return 0;
        }

        int index = IndexOf(good);
        int left = tray.Usable(index);
        if (left > 0)
        {
            Change(at, tray, index, held: -left);
            Ledger.Note(GoodsFlow.Rotted, index, left);
        }

        return tray.Held(index);
    }

    /// <summary>Whatever <paramref name="side"/> has of <paramref name="good"/> in its stores went flat, but for what somebody is on the way to fetch.</summary>
    internal void PourAway(SideId side, DefinitionId good)
    {
        int index = IndexOf(good);
        foreach (BuildingStores at in _buildings)
        {
            foreach (GoodsStore store in at.Side == side ? at.All : [])
            {
                int left = store.Usable(index);
                if (left > 0 && !store.IsSpokenFor)
                {
                    Change(at, store, index, held: -left);
                    Ledger.Note(GoodsFlow.WentFlat, index, left);
                }
            }
        }
    }
}
