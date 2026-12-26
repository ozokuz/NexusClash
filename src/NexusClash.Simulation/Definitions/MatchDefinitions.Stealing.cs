using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>What can be stolen where, and checks of what the definitions say about it.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>True for a building others can steal at: a Resource Station, a factory that makes a Good, an HQ, a Depot and a post with a shelf.</summary>
    public bool CanBeRobbed(DefinitionId building)
    {
        BuildingRecord record = GetBuilding(building);
        return record.IsHq || record.DepotRoom > 0 || record.Shelf != null || record.StationGood != null || (record.IsAutomaticFactory && RecipesOf(building).Count > 0);
    }

    private static void ValidateStealing(UnitRecord unit)
    {
        string owner = $"Unit \"{unit.Id}\"";
        if (unit.Stealing is StealingRecord stealing)
        {
            if (stealing.Amount <= 0 || !(stealing.Seconds > 0f) || stealing.ThievesPerBuilding <= 0 || stealing.LoadedSpeed is not (> 0f and <= 1f))
            {
                throw new ArgumentException($"{owner} steals nothing, in no time, from buildings nobody may rob, or can't walk off with it.");
            }

            if (unit.Gathering != null)
            {
                throw new ArgumentException($"{owner} both gathers and steals, so its cargo could be either.");
            }
        }

        if (unit.Weapon is { MagazineDrain: < 0 })
        {
            throw new ArgumentException($"{owner} fills the Magazines it hits.");
        }
    }

    private void ValidateStealing(FactionRecord faction)
    {
        if (faction.UnusedGoodsBecome is DefinitionId good)
        {
            RequireGood(good, $"Faction \"{faction.Id}\"");
        }
    }
}
