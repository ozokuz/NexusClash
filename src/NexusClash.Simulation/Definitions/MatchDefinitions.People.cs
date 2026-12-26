using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What the Units of each Faction want, and what is left of that in one match.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>False for a store of nothing but food where <paramref name="faction"/> doesn't eat.</summary>
    private bool HasUseFor(FactionRecord faction, DefinitionId building) => GetBuilding(building).FoodRoom == 0 || faction.NeedFor(NeedKind.Food) != null;

    /// <summary>True for a home that can be made something else in <paramref name="mode"/>: one that is neither an HQ nor a Hero's.</summary>
    public bool CanUpgradeHome(DefinitionId building, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.People is { HomeUpgrades.Count: > 0 } && GetBuilding(building) is { Housing: > 0, IsHq: false, HeroHome: null };
    }

    /// <summary>Adds what a Side of <paramref name="faction"/> starts with for its meals. What else it could eat doesn't come into the match for that alone.</summary>
    private static void AddOpeningFood(HashSet<DefinitionId> goods, PeopleRecord? people, FactionRecord faction)
    {
        if (people != null && faction.NeedFor(NeedKind.Food) != null)
        {
            AddGoods(goods, people.OpeningFood);
        }
    }

    /// <summary><paramref name="faction"/> wanting only what a match holds, and nothing where the mode has no people.</summary>
    private static FactionRecord TrimNeeds(FactionRecord faction, PeopleRecord? people, HashSet<DefinitionId> goods) => faction with
    {
        Needs = people == null ? [] : [.. faction.Needs.Select(need => need with { Choices = [.. need.Choices.Where(choice => goods.Contains(choice.Good))] })],
    };

    private void ValidatePeople(MatchModeRecord mode)
    {
        if (mode.People is not PeopleRecord people)
        {
            return;
        }

        string owner = $"The people of Match mode \"{mode.Id}\"";
        if (mode.Stores == null || (mode.Workshops == null && people.HomeUpgrades.Count > 0)
            || people is not { MealSeconds: > 0, HungryAfterSeconds: >= 0, HungrySpeed: > 0f and <= 1f, LookSeconds: > 0f, EatSeconds: >= 0f, AtTableShare: > 0f and <= 1f, ForageReach: >= 0f, LowFoodSeconds: >= 0 })
        {
            throw new ArgumentException($"{owner} need stores to eat from, workshops to upgrade homes, and a meal, hunger and a table with numbers that make sense.");
        }

        RequireGoods(people.OpeningFood, owner);
        foreach (HomeUpgradeRecord upgrade in people.HomeUpgrades)
        {
            RequireGoods(upgrade.Cost, owner);
            if (upgrade.Kind is not (UpgradeKind.UpperFloor or UpgradeKind.Stove) || upgrade is not { Seconds: >= 1, Housing: >= 0, ShelterPlaces: >= 0 }
                || upgrade.Cost.IsEmpty || people.HomeUpgradeOf(upgrade.Kind) != upgrade)
            {
                throw new ArgumentException($"{owner} have a home upgrade that is none, costs nothing, takes no time or is there twice.");
            }
        }
    }

    private void ValidateNeeds(FactionRecord faction)
    {
        string owner = $"Faction \"{faction.Id}\"";
        foreach (NeedRecord need in faction.Needs)
        {
            RequireGoods([.. need.Choices], owner);
            if (need.Kind == NeedKind.None || !Enum.IsDefined(need.Kind) || need.Choices.Any(choice => choice.Amount <= 0) || faction.NeedFor(need.Kind) != need)
            {
                throw new ArgumentException($"{owner} wants nothing, or the same thing twice.");
            }
        }
    }
}
