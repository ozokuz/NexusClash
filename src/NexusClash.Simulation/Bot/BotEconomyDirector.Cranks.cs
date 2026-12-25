using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Cranks the factories whose Good is short for fighters, where the Bot's Faction can: a sound one that has
/// work, until it has worn down to the tuning's share of its HP, is attacked or its Good is no longer short. One a Hero
/// Cranks for free is left as it is.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public void TickCranks(BotWorld w)
    {
        foreach (BuildingState building in w.Buildings)
        {
            BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
            if (record.Crank == null || !building.IsOperational || building.Conditions.IsKicked || building.AutomaticFactory is not { } factory
                || w.Match.ActiveRecipeOf(building) is not FactoryRecipeRecord recipe)
            {
                continue;
            }

            float least = building.IsCranked ? w.Tuning.CrankStopHpShare : w.Tuning.CrankStartHpShare;
            bool isWanted = building.Hp > building.MaxHp * least
                && building.UnderAttackRemaining <= 0f
                && factory.IsProducing
                && (w.Match.CrewOf(building) is not { EmptySpeed: <= 0f } || w.Match.CountInside(building.Id) > 0)
                && IsShortForFighters(w.Roster, recipe.MainGood, w.Stockpile);
            if (isWanted != building.IsCranked)
            {
                w.SetCranked(building, isWanted);
            }
        }
    }
}
