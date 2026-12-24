using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>
    /// Converts the Resources this config was built from into the simulation's definition records:
    /// the match rules, the Bot tuning, the factory recipes, and every Good, Unit and building
    /// definition this config resolves, and its <see cref="Factions"/>. Other field overrides made on this
    /// config are not included.
    /// </summary>
    public MatchDefinitions BuildDefinitions()
    {
        MatchRulesResource rules = _rules ?? LoadDefaultRules();

        // This config's own Goods in their catalog order, then the shipped ones it does not replace.
        List<DefinitionId> goodIds = [.. (_goodCatalogOverride?.Goods ?? []).Where(g => g != null).Select(g => g.GoodId)];
        goodIds.AddRange(GoodCatalog.All.Except(goodIds));
        List<GoodRecord> goods = [];
        foreach (DefinitionId id in goodIds)
        {
            if (GetGoodDefinition(id) is GoodDefinition good)
            {
                goods.Add(good.ToRecord());
            }
        }

        List<UnitRecord> units = [];
        foreach (UnitDefinition unit in Units.All)
        {
            units.Add(unit.ToRecord());
        }

        List<BuildingRecord> buildings = [];
        foreach (BuildingDefinition building in Buildings.All)
        {
            buildings.Add(building.ToRecord());
        }

        List<FactoryRecipeRecord> recipes = [];
        foreach (FactoryRecipeDefinition? recipe in rules.AutomaticRecipes)
        {
            if (recipe != null)
            {
                recipes.Add(recipe.ToRecord());
            }
        }

        return new MatchDefinitions(
            rules.ToRecord(),
            rules.BotTuning?.ToRecord() ?? new BotTuningRecord(),
            goods,
            units,
            buildings,
            recipes,
            Factions);
    }
}
