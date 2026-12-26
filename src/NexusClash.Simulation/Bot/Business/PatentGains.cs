using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What the Patents bring a minute that ask their owner to choose something, or that depend on what rivals do. <see cref="PatentDirector"/> makes the choices found here.</summary>
internal static class PatentGains
{
    /// <summary>The Good whose sales bring the most when rivals pay for its brand; null while the Bot knows of nobody who makes any.</summary>
    public static (DefinitionId Good, double PerMinute)? BestBrand(IDesk desk, BrandGood brand)
    {
        double[] made = new double[desk.GoodCount];
        foreach (SideView rival in Ploys.RivalsOf(desk))
        {
            double[] own = new double[made.Length];
            foreach (BuildingView building in desk.View.Buildings)
            {
                if (Sight.OwnerOf(desk.View, building.Side) == rival.Side)
                {
                    AddWork(desk, building, own);
                }
            }

            for (int i = 0; i < made.Length; i++)
            {
                // What it uses itself it doesn't sell.
                made[i] += SimMath.Max(0d, own[i]);
            }
        }

        (DefinitionId, double)? best = null;
        double most = 0d;
        for (int i = 0; i < made.Length; i++)
        {
            double brings = made[i] * desk.PriceOf(i) * brand.PerMille / 1000d;
            if (brings > most)
            {
                (best, most) = ((desk.GoodAt(i).Id, brings), brings);
            }
        }

        return best;
    }

    /// <summary>The Raw resource that saves its factories most when it stands in for every dearer one; null when none saves anything.</summary>
    public static (DefinitionId Good, double PerMinute)? BestStandIn(IDesk desk)
    {
        double[] used = new double[desk.GoodCount];
        double pieces = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (building.Detail?.AutomaticFactory?.Recipe is not DefinitionId id || !desk.View.Controlled.Contains(building.Side))
            {
                continue;
            }

            FactoryRecipeRecord recipe = RecipeOf(desk, id);
            foreach (GoodAmount input in recipe.Inputs)
            {
                if (ReplaceRawGoods.IsRaw(input.Good, desk.Definitions) && desk.IndexOf(input.Good) is >= 0 and int good)
                {
                    double pace = input.Amount * 60d / recipe.CycleSeconds;
                    used[good] += pace;
                    pieces += pace;
                }
            }
        }

        (DefinitionId, double)? best = null;
        double most = 0d;
        int amount = (int)SimMath.Ceiling(pieces);
        for (int i = 0; i < used.Length && amount > 0; i++)
        {
            DefinitionId candidate = desk.GoodAt(i).Id;
            if (!ReplaceRawGoods.IsRaw(candidate, desk.Definitions) || desk.ShelfOf(i) < amount)
            {
                continue;
            }

            // Buying for all of them makes it dearer.
            double price = desk.CostOf(i, amount) / amount;
            double saves = 0d;
            for (int other = 0; other < used.Length; other++)
            {
                saves += other == i ? 0d : used[other] * SimMath.Max(0d, desk.PriceOf(other) - price);
            }

            if (saves > most)
            {
                (best, most) = ((candidate, saves), saves);
            }
        }

        return best;
    }

    /// <summary>What it gains a minute when the best <paramref name="buildings"/> of its factories run without a crew.</summary>
    public static double WithoutCrew(IDesk desk, int buildings)
    {
        List<double> gains = [];
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (desk.CrewlessGainAt(building.Id) is > 0d and double gain)
            {
                gains.Add(gain);
            }
        }

        gains.Sort();
        double sum = 0d;
        for (int i = 1; i <= SimMath.Min(buildings, gains.Count); i++)
        {
            sum += gains[^i];
        }

        return sum;
    }

    /// <summary>What it loses a minute because each piece it sells makes the next one cheaper.</summary>
    public static double SoldLate(IDesk desk, int seconds)
    {
        double lost = 0d;
        for (int i = 0; i < desk.GoodCount; i++)
        {
            int amount = (int)SimMath.Ceiling(desk.PaceOf(i) * seconds / 60d);
            lost += amount > 1 ? ((desk.SaleOf(i, 1) * amount) - desk.SaleOf(i, amount)) * 60d / seconds : 0d;
        }

        return lost;
    }

    /// <summary>What the smoke of rivals beside its factories costs it, and what those that make something it uses would save it.</summary>
    public static double AmongRivals(IDesk desk)
    {
        if (desk.Economy.Neighbourhood is not NeighbourhoodRecord rule)
        {
            return 0d;
        }

        double gain = 0d;
        foreach (BuildingView own in desk.View.Buildings)
        {
            if (own.Detail?.AutomaticFactory?.Recipe is not DefinitionId id || !desk.View.Controlled.Contains(own.Side))
            {
                continue;
            }

            FactoryRecipeRecord recipe = RecipeOf(desk, id);
            bool isSmoked = false;
            double saved = 0d;
            foreach (BuildingView other in desk.View.Buildings)
            {
                if (other.Side == SideId.Neutral || desk.View.Controlled.Contains(other.Side) || !BuildGridTouch.Touches(own.Position, own.Footprint, other.Position, other.Footprint))
                {
                    continue;
                }

                BuildingRecord record = desk.Definitions.GetBuilding(other.Definition);
                ValueList<FactoryRecipeRecord> recipes = desk.Definitions.RecipesOf(other.Definition);
                GoodAmounts makes = GoodNeighbours.MadeBy(record, recipes.Count == 1 ? recipes[0] : null);
                isSmoked |= record.HasChimney;
                foreach (GoodAmount input in recipe.Inputs)
                {
                    saved += makes[input.Good] > 0 && desk.IndexOf(input.Good) is >= 0 and int good ? input.Amount * desk.PriceOf(good) * 60d / recipe.CycleSeconds / rule.FreeBatchEvery : 0d;
                }
            }

            gain += saved + (isSmoked && desk.Definitions.GetBuilding(own.Definition).MindsSmoke ? desk.EarningsAt(own.Id) * rule.SmokeSlowsPerMille / (1000d - rule.SmokeSlowsPerMille) : 0d);
        }

        return gain;
    }

    private static FactoryRecipeRecord RecipeOf(IDesk desk, DefinitionId id) => desk.Definitions.TryGetRecipe(id, out FactoryRecipeRecord? recipe) ? recipe : throw new System.InvalidOperationException($"There is no recipe {id}.");

    /// <summary>Adds what a rival's <paramref name="building"/> is thought to make a minute, less what it uses. Nobody sees which of its recipes it runs, so each counts for its part.</summary>
    private static void AddWork(IDesk desk, BuildingView building, double[] paces)
    {
        ValueList<FactoryRecipeRecord> recipes = desk.Definitions.RecipesOf(building.Definition);
        double hands = SimMath.Max(1, desk.Definitions.GetBuilding(building.Definition).Places) * desk.Rules.RivalPacePerMille / 1000d / SimMath.Max(1, recipes.Count);
        foreach (FactoryRecipeRecord recipe in recipes)
        {
            foreach (GoodAmount output in recipe.Outputs)
            {
                Add(output, 1);
            }

            foreach (GoodAmount input in recipe.Inputs)
            {
                Add(input, -1);
            }

            void Add(GoodAmount amount, int sign)
            {
                if (desk.IndexOf(amount.Good) is >= 0 and int good)
                {
                    paces[good] += sign * amount.Amount * hands * 60d / recipe.CycleSeconds;
                }
            }
        }
    }
}
