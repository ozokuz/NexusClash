using System;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The checks of buildings that work in a way of their own (<see cref="KnowHowRecord"/>).</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateKnowHow()
    {
        foreach (BuildingRecord building in Buildings)
        {
            string owner = $"building \"{building.Id}\"";
            if (building.KnowHow?.RockCharge is RockChargeRecord charge && (charge.Reach < 0f || charge.LargestRock <= 0f || charge.Leaves.Amount < 0 || building.ConstructionSeconds <= 0f))
            {
                throw new ArgumentException($"{owner} is no charge: it needs a time to be set in and a size of rock.");
            }

            if (building.KnowHow?.Furnace is FurnaceRecord furnace && (furnace.CracksAfterSeconds <= 0 || RecipesOf(building.Id).Any(recipe => recipe.Fuel == null)))
            {
                throw new ArgumentException($"{owner} is no furnace that can go cold: it needs a time for that, and fuel for each of its recipes.");
            }

            RequireGoods(building.KnowHow?.RockCharge?.Powders ?? [], owner);
            if (building.KnowHow?.Pit is PitRecord pit)
            {
                RequireGood(pit.Props, owner);
                if (!building.IsAutomaticFactory || pit.FallsInAfterSeconds <= 0)
                {
                    throw new ArgumentException($"{owner} is no pit: it needs recipes, and a time to fall in after.");
                }

                foreach (FactoryRecipeRecord recipe in RecipesOf(building.Id))
                {
                    if (recipe.OnDeposit == null || recipe.Inputs[pit.Props] <= 0)
                    {
                        throw new ArgumentException($"{owner} is a pit, but its recipe \"{recipe.Id}\" is for no Deposit or takes no \"{pit.Props}\".");
                    }
                }
            }
        }
    }
}
