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

            if (building.KnowHow?.Border is not (null or { Reach: > 0f, QuietSeconds: > 0 }))
            {
                throw new ArgumentException($"{owner} marks a border without any length.");
            }

            if (building.KnowHow?.Engine is not (null or { DelaySeconds: > 0, WorsePercent: > 0 }) || (building.KnowHow?.Engine != null && building.Power?.Uses is not { Amount: > 0 }))
            {
                throw new ArgumentException($"{owner} does nothing to the Weather, or needs no power for it.");
            }

            if (building.KnowHow?.Roof is not (null or { WholeFromPercent: > 0 and <= 100 }))
            {
                throw new ArgumentException($"{owner} is a roof whose glass is never whole or never breaks.");
            }

            if (building.KnowHow?.Crop is CropRecord crop)
            {
                RequireGood(crop.Good, owner);
                if (crop is not { Yield: > 0, KeepsSeconds: > 0 })
                {
                    throw new ArgumentException($"{owner} bears nothing, or nothing that keeps until somebody comes.");
                }
            }

            if (building.KnowHow?.Sounder is not (null or { Strikes: > 0, StrikeSeconds: > 0, ReachPerStrike: > 0f, DigSeconds: > 0, CellMetres: > 0, ChancePercent: > 0 and <= 100, YieldShare: > 0f, HeardWithin: > 0f }))
            {
                throw new ArgumentException($"{owner} strikes the ground and hears nothing.");
            }

            if (building.KnowHow?.Catcher is CatcherRecord catcher)
            {
                if (catcher.Good is DefinitionId good)
                {
                    RequireGood(good, owner);
                }

                if (catcher is not { Room: > 0, EmptySeconds: > 0, PerStrike: >= 0, PerSurgeMinute: >= 0, PerRainMinute: >= 0, DrawsFrom: >= 0f } || catcher.PerStrike + catcher.PerSurgeMinute + catcher.PerRainMinute == 0
                    || (catcher.Good == null && building.Power is not { Stores: > 0 }))
                {
                    throw new ArgumentException($"{owner} catches nothing, or has no store for what it catches.");
                }
            }
        }
    }
}
