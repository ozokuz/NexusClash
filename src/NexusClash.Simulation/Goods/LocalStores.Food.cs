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

    /// <summary>Somebody eats one meal at <paramref name="at"/>, the best it has; false without any.</summary>
    internal bool TryEat(BuildingStores at)
    {
        if (at.Table is not GoodsStore table)
        {
            return false;
        }

        foreach ((int good, int amount) in _meals[IndexOf(at.Side)])
        {
            if (table.Usable(good) >= amount)
            {
                Change(at, table, good, held: -amount);
                Ledger.Note(GoodsFlow.Eaten, good, amount);
                return true;
            }
        }

        return false;
    }
}
