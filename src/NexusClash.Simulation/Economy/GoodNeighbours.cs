using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A building that makes the <paramref name="Good"/> which the one beside it uses.</summary>
public readonly record struct GoodNeighbour(EntityId Building, DefinitionId Good);

/// <summary>
/// Which of the buildings a factory touches are its good neighbours: the first of them, in entity-id order, that make something it uses and
/// no earlier one makes, up to the most it can have. The match and the placement preview both ask here.
/// </summary>
public static class GoodNeighbours
{
    /// <summary>The good neighbours of a factory that uses <paramref name="inputs"/>, one entry for each Good.</summary>
    /// <param name="touching">What each building of its Side beside it makes, in entity-id order.</param>
    public static ValueList<GoodNeighbour> Among(IEnumerable<(EntityId Building, GoodAmounts Makes)> touching, GoodAmounts inputs, int most)
    {
        System.ArgumentNullException.ThrowIfNull(touching);
        List<GoodNeighbour> chosen = [];
        int count = 0;
        foreach ((EntityId building, GoodAmounts makes) in touching)
        {
            if (count >= most)
            {
                break;
            }

            bool helps = false;
            foreach (GoodAmount input in inputs)
            {
                if (makes[input.Good] > 0 && !chosen.Exists(known => known.Good == input.Good))
                {
                    chosen.Add(new GoodNeighbour(building, input.Good));
                    helps = true;
                }
            }

            count += helps ? 1 : 0;
        }

        return [.. chosen];
    }

    /// <summary><paramref name="inputs"/> without the Goods the neighbours in <paramref name="neighbours"/> make.</summary>
    public static GoodAmounts Without(GoodAmounts inputs, ValueList<GoodNeighbour> neighbours)
    {
        List<GoodAmount> left = new(inputs.Count);
        foreach (GoodAmount input in inputs)
        {
            bool isFree = false;
            foreach (GoodNeighbour neighbour in neighbours)
            {
                isFree |= neighbour.Good == input.Good;
            }

            if (!isFree)
            {
                left.Add(input);
            }
        }

        return [.. left];
    }

    /// <summary>What a building makes: the Good of a Station, or what <paramref name="recipe"/> puts out in a factory.</summary>
    public static GoodAmounts MadeBy(BuildingRecord building, FactoryRecipeRecord? recipe)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        return building.StationGood is DefinitionId good ? [new GoodAmount(good, 1)]
            : building.IsAutomaticFactory && recipe != null ? recipe.Outputs
            : default;
    }
}
