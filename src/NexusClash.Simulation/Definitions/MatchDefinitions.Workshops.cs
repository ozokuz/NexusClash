using System;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>Which buildings long shifts, Tools and upgrades are for, and the checks of what a Match mode says about them.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// True for a factory that makes one thing of another. A Generator and a Charcoal clamp only burn, and what rises from the ground by itself comes no faster:
    /// neither is sped up by hands or Tools or takes a second machine.
    /// </summary>
    public bool IsWorkshop(DefinitionId building) =>
        GetBuilding(building) is { IsAutomaticFactory: true, BurnsByItself: false } && !IsGenerator(building) && RecipesOf(building).Any(recipe => !recipe.Inputs.IsEmpty);

    /// <summary>True when <paramref name="building"/> can be made Bigger in <paramref name="mode"/>: any factory or Station where there is a Market, else a factory with machines, and a Shelter where there are Storms.</summary>
    public bool CanBeBigger(DefinitionId building, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        BuildingRecord record = GetBuilding(building);
        if (record.Shelter != null)
        {
            return mode.Weather != null && record.Shelter.BiggerPlaces > 0;
        }

        if (record.Study != null)
        {
            return mode.Research != null && record.Study.Greater != null;
        }

        return mode.Economy != null ? mode.Bigger != null && record.CanBeBigger : mode.Bigger != null && record.HasMachines && IsWorkshop(building);
    }

    /// <summary>True when <paramref name="building"/> can be made Cleaner in <paramref name="mode"/>: one of its recipes leaves waste or burns fuel.</summary>
    public bool CanBeCleaner(DefinitionId building, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.Workshops?.Cleaner != null && GetBuilding(building).HasMachines && IsWorkshop(building)
            && RecipesOf(building).Any(recipe => recipe.Fuel != null || recipe.Outputs.Any(output => GetGood(output.Good).IsWaste));
    }

    /// <summary>What a batch of <paramref name="recipe"/> makes in a building with <paramref name="upgrade"/>: more of it in a Bigger one, no waste in a Cleaner one.</summary>
    public GoodAmounts OutputsOf(FactoryRecipeRecord recipe, UpgradeKind upgrade, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(mode);
        GoodAmounts outputs = upgrade == UpgradeKind.Bigger ? recipe.Outputs.Times(mode.Bigger?.Times ?? 1) : recipe.Outputs;
        foreach (GoodAmount output in upgrade == UpgradeKind.Cleaner ? recipe.Outputs : [])
        {
            outputs = GetGood(output.Good).IsWaste ? outputs.Less(output.Good, output.Amount) : outputs;
        }

        return outputs;
    }

    /// <summary><paramref name="recipe"/> as a building with <paramref name="upgrade"/> runs it, for whoever shows it.</summary>
    /// <param name="times">How many pieces a master there makes of what others make one of.</param>
    public FactoryRecipeRecord AsUpgraded(FactoryRecipeRecord recipe, UpgradeKind upgrade, MatchModeRecord mode, int times = 1)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(mode);
        return recipe with
        {
            Inputs = upgrade == UpgradeKind.Bigger ? recipe.Inputs.Times(mode.Bigger?.Times ?? 1) : recipe.Inputs,
            Outputs = MoreOf(OutputsOf(recipe, upgrade, mode), times),
        };
    }

    /// <summary><paramref name="outputs"/> with <paramref name="times"/> the pieces, but no more waste.</summary>
    public GoodAmounts MoreOf(GoodAmounts outputs, int times)
    {
        foreach (GoodAmount output in times > 1 ? outputs : [])
        {
            outputs = GetGood(output.Good).IsWaste ? outputs : outputs.Plus(output.Good, output.Amount * (times - 1));
        }

        return outputs;
    }

    private void ValidateWorkshops(MatchModeRecord mode)
    {
        if (mode.Workshops is not WorkshopsRecord rules)
        {
            return;
        }

        string owner = $"Match mode \"{mode.Id}\"";
        if (mode.Stores == null)
        {
            throw new ArgumentException($"{owner} needs trays for Tools and heaps.");
        }

        if (rules is not { LongShiftSpeed: >= 1f, ToolsSpeed: >= 1f, FireRadius: >= 0f, FireDamage: >= 0 }
            || (rules.Tools != null && rules is not { BatchesPerTools: > 0, ToolsKept: > 0 })
            || rules.Cleaner is not (null or { CostPerMille: >= 0 and <= 1000, Seconds: >= 1, FuelSavedEvery: >= 1 }))
        {
            throw new ArgumentException($"{owner} has a long shift, Tools, a fire or a Cleaner building with a number that makes no sense.");
        }

        foreach (DefinitionId? named in new[] { rules.Tools, rules.BurningWaste })
        {
            if (named is DefinitionId good)
            {
                RequireGood(good, owner);
            }
        }
    }
}
