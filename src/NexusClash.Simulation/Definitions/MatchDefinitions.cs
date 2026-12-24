using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Every definition record a match uses: the match rules, the Bot tuning, and the Goods, Robots,
/// buildings and factory recipes keyed by id, each list in its authored order. Construction checks
/// that ids are unique and that every id a record names exists.
/// </summary>
public sealed class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, GoodRecord> _goodsById;
    private readonly Dictionary<DefinitionId, RobotRecord> _robotsById;
    private readonly Dictionary<DefinitionId, BuildingRecord> _buildingsById;
    private readonly Dictionary<DefinitionId, FactoryRecipeRecord> _recipesByFactory;

    public MatchDefinitions(
        MatchRulesRecord rules,
        BotTuningRecord botTuning,
        IReadOnlyList<GoodRecord> goods,
        IReadOnlyList<RobotRecord> robots,
        IReadOnlyList<BuildingRecord> buildings,
        IReadOnlyList<FactoryRecipeRecord> recipes)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(botTuning);
        Rules = rules;
        BotTuning = botTuning;
        Goods = ValueList.Create<GoodRecord>([.. goods]);
        Robots = ValueList.Create<RobotRecord>([.. robots]);
        Buildings = ValueList.Create<BuildingRecord>([.. buildings]);
        Recipes = ValueList.Create<FactoryRecipeRecord>([.. recipes]);

        _goodsById = IndexById(Goods, g => g.Id, "Good");
        _robotsById = IndexById(Robots, r => r.Id, "Robot");
        _buildingsById = IndexById(Buildings, b => b.Id, "building");
        _recipesByFactory = IndexById(Recipes, r => r.Factory, "factory recipe for");
        Validate();
    }

    public MatchRulesRecord Rules { get; }
    public BotTuningRecord BotTuning { get; }
    public ValueList<GoodRecord> Goods { get; }
    public ValueList<RobotRecord> Robots { get; }
    public ValueList<BuildingRecord> Buildings { get; }
    public ValueList<FactoryRecipeRecord> Recipes { get; }

    public GoodRecord GetGood(DefinitionId id) => Get(_goodsById, id, "Good");

    public RobotRecord GetRobot(DefinitionId id) => Get(_robotsById, id, "Robot");

    public BuildingRecord GetBuilding(DefinitionId id) => Get(_buildingsById, id, "building");

    /// <summary>True when <paramref name="id"/> names one of the match's Robot definitions.</summary>
    public bool HasRobot(DefinitionId id) => _robotsById.ContainsKey(id);

    /// <summary>True when <paramref name="id"/> names one of the match's building definitions.</summary>
    public bool HasBuilding(DefinitionId id) => _buildingsById.ContainsKey(id);

    /// <summary>The recipe the building <paramref name="factory"/> runs, if it runs one.</summary>
    public bool TryGetRecipe(DefinitionId factory, [NotNullWhen(true)] out FactoryRecipeRecord? recipe)
    {
        return _recipesByFactory.TryGetValue(factory, out recipe);
    }

    private static Dictionary<DefinitionId, T> IndexById<T>(ValueList<T> records, Func<T, DefinitionId> idOf, string kind)
    {
        Dictionary<DefinitionId, T> byId = new(records.Count);
        foreach (T record in records)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (!byId.TryAdd(idOf(record), record))
            {
                throw new ArgumentException($"More than one {kind} \"{idOf(record)}\".");
            }
        }

        return byId;
    }

    private static T Get<T>(Dictionary<DefinitionId, T> byId, DefinitionId id, string kind)
    {
        return byId.TryGetValue(id, out T? record)
            ? record
            : throw new KeyNotFoundException($"No {kind} \"{id}\".");
    }

    private void Validate()
    {
        RequireGoods(Rules.StartingStockpile, "the starting Stockpile");
        foreach (ClusterDepositCount count in Rules.ClusterDeposits)
        {
            RequireGood(count.Good, "the Deposits per Cluster");
        }

        foreach (RobotRecord robot in Robots)
        {
            RequireGoods(robot.BuildCost, $"Robot \"{robot.Id}\"");
            RequireAbilities(robot);
        }

        foreach (BuildingRecord building in Buildings)
        {
            RequireGoods(building.Cost, $"building \"{building.Id}\"");
            if (building.StationGood is DefinitionId stationGood)
            {
                RequireGood(stationGood, $"building \"{building.Id}\"");
            }

            if (building.RearmGood is DefinitionId rearmGood)
            {
                RequireGood(rearmGood, $"building \"{building.Id}\"");
            }

            RequireWeaponGood(building.WeaponGood, building.WeaponDamage > 0, $"building \"{building.Id}\"");
        }

        foreach (FactoryRecipeRecord recipe in Recipes)
        {
            if (!_buildingsById.ContainsKey(recipe.Factory))
            {
                throw new ArgumentException($"A factory recipe names unknown building \"{recipe.Factory}\".");
            }

            RequireGood(recipe.OutputGood, $"the recipe of \"{recipe.Factory}\"");
            RequireGoods(recipe.Inputs, $"the recipe of \"{recipe.Factory}\"");
        }
    }

    private void RequireGoods(GoodAmounts amounts, string owner)
    {
        foreach (GoodAmount amount in amounts)
        {
            RequireGood(amount.Good, owner);
        }
    }

    private void RequireAbilities(RobotRecord robot)
    {
        string owner = $"Robot \"{robot.Id}\"";
        if (robot.Gathering is GatheringRecord gathering)
        {
            if (gathering.Goods.Count == 0)
            {
                throw new ArgumentException($"{owner} gathers but names no Good it gathers.");
            }

            foreach (DefinitionId good in gathering.Goods)
            {
                RequireGood(good, owner);
            }
        }

        if (robot.Weapon?.Magazine is MagazineRecord magazine)
        {
            RequireGood(magazine.Good, owner);
        }
    }

    private void RequireWeaponGood(DefinitionId? weaponGood, bool firesGoods, string owner)
    {
        if (weaponGood is DefinitionId good)
        {
            RequireGood(good, owner);
        }
        else if (firesGoods)
        {
            throw new ArgumentException($"{owner} has a weapon but names no Good it fires.");
        }
    }

    private void RequireGood(DefinitionId good, string owner)
    {
        if (!_goodsById.ContainsKey(good))
        {
            throw new ArgumentException($"{owner} names unknown Good \"{good}\".");
        }
    }
}
