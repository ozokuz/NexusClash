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
    /// The definitions this match plays with: of <see cref="BuildDefinitions"/>, only what the Factions its Sides
    /// play can reach, the recipes and buildings of its Match mode and the Raw resources its Map has Deposits of. A LAN Guest gets the same ones as its Host.
    /// </summary>
    public MatchDefinitions BuildMatchDefinitions() =>
        BuildDefinitions().ReachableBy(
            SideFactions, PlayedEnvironmentRecord.RawResources.Select(resource => resource.Good).Where(good => MapSettings.ClustersOf(good) > 0), Mode, PlayedEnvironmentRecord)
            .WithCostsIn(PlayedEnvironmentRecord);

    /// <summary>
    /// Converts the Resources this config was built from into the simulation's definition records:
    /// the match rules, the Bot tuning, the factory recipes, and every Good, Unit and building
    /// definition this config resolves, its <see cref="Factions"/>, the Match modes, the played one with the Host's <see cref="Economy"/>, and the Environments. Other field overrides made on this
    /// config are not included.
    /// </summary>
    public MatchDefinitions BuildDefinitions()
    {
        MatchRulesResource rules = _rules ?? LoadDefaultRules();

        List<GoodRecord> goods = [];
        foreach (DefinitionId id in Goods.All)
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
        foreach (FactoryRecipeDefinition? recipe in rules.AutomaticRecipes.Concat(rules.SharedRecipes.SelectMany(catalog => catalog.Recipes)))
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
            Factions,
            Array.ConvertAll(ModesOf(rules), mode => mode.Id == PlayedMode.Value ? Economy.Apply(mode.ToRecord()) : mode.ToRecord()),
            Array.ConvertAll(EnvironmentsOf(rules), environment => environment.ToRecord()));
    }
}
