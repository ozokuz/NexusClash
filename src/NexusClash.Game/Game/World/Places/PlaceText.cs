using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Places;

/// <summary>The words for special places and animals, with the numbers of their Resources.</summary>
public static class PlaceText
{
    /// <summary>"Petrified Grove\nA Station takes it with care. Clearing it leaves 24 Crystal and ruins the Petrified Wood"; empty for any other Deposit.</summary>
    public static string Of(DepositView deposit, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(deposit);
        ArgumentNullException.ThrowIfNull(config);
        if (deposit.Fill is not DefinitionId fill || config.FindPlaceOf(fill) is not SpecialPlaceDefinition place)
        {
            return string.Empty;
        }

        string rough = OfClearing(deposit, config);
        return deposit.IsDepleted || rough.Length == 0 ? place.DisplayName : $"{place.DisplayName}\nA Station takes it with care. {rough}";
    }

    /// <summary>"Clearing it leaves 24 Crystal and ruins the Petrified Wood"; empty for a piece that gives the same either way.</summary>
    public static string OfClearing(DepositView deposit, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(deposit);
        ArgumentNullException.ThrowIfNull(config);
        return deposit.Fill is DefinitionId fill && config.FindFill(fill)?.Rough?.ToRecord() is RoughYieldRecord rough
            ? $"Clearing it leaves {rough.AmountOf(deposit.Yield)} {config.Goods.GetDisplayName(rough.Good)} and ruins the {config.Goods.GetDisplayName(deposit.Good)}"
            : string.Empty;
    }

    /// <summary>"Leaves 8 Meat where it is killed", and what Workers shear from it; empty for what is no animal of this match, or gives nothing.</summary>
    public static string LeftBy(DefinitionId unit, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        WildlifeRecord? animal = config.PlayedEnvironmentRecord.FindAnimal(unit);
        string left = animal is { Leaves.Count: > 0 } ? $"Leaves {NamesOf(animal.Leaves, config)} where it is killed" : string.Empty;
        return animal?.Coat is CoatRecord coat ? $"Workers beside it shear {NamesOf(coat.Gives, config)}. {left}" : left;
    }

    /// <summary>One line for each animal of any world, for the Field Guide: "Forest World, wild boar: …".</summary>
    public static IEnumerable<string> AnimalsOfEveryWorld() =>
        from world in MatchConfig.AvailableEnvironments
        from animal in world.Wildlife.Concat(world.Modes.SelectMany(mode => mode.Wildlife)).DistinctBy(animal => animal.Unit)
        let unit = UnitCatalog.Default.Find(new DefinitionId(animal.Unit))
        where unit != null
        select $"{unit.DisplayName} ({world.DisplayName}). {unit.Description}";

    /// <summary>One line for each special place of any world.</summary>
    public static IEnumerable<string> PlacesOfEveryWorld() =>
        from world in MatchConfig.AvailableEnvironments
        from place in world.Places.Concat(world.Modes.SelectMany(mode => mode.Places)).DistinctBy(place => place.Id)
        select $"{place.DisplayName} ({world.DisplayName}). {place.Description}";

    private static string NamesOf(GoodAmounts goods, MatchConfig config) => string.Join(" and ", goods.Select(left => $"{left.Amount} {config.Goods.GetDisplayName(left.Good)}"));
}
