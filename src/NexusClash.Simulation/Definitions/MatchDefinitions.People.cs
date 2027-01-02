using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What the Units of each Faction want, and what is left of that in one match.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>False for a store of nothing but food where <paramref name="faction"/> doesn't eat, and for beds that none of its people could lie in.</summary>
    private bool HasUseFor(FactionRecord faction, DefinitionId building) => GetBuilding(building) is var record
        && (record.FoodRoom == 0 || record.Shelter != null || faction.Food != null)
        && (record.Care is not CareRecord { OnlyWounded: false } care || faction.OpeningUnits.Any(opening => GetUnit(opening.Unit) is { Gathering: not null } worker && worker.Battery != null == care.ForRobots));

    /// <summary>True for a home that can be made something else in <paramref name="mode"/>: one that is neither an HQ nor a Hero's.</summary>
    public bool CanUpgradeHome(DefinitionId building, MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return mode.People is { HomeUpgrades.Count: > 0 } && GetBuilding(building) is { Housing: > 0, IsHq: false, HeroHome: null };
    }

    /// <summary>Adds what a Side of <paramref name="faction"/> starts with for its meals. What else it could eat doesn't come into the match for that alone.</summary>
    private static void AddOpeningFood(HashSet<DefinitionId> goods, PeopleRecord? people, FactionRecord faction)
    {
        if (people != null && faction.Food != null)
        {
            AddGoods(goods, people.OpeningFood);
        }
    }

    /// <summary><paramref name="faction"/> with what its Units want where the mode has <paramref name="people"/>, as far as the match has <paramref name="goods"/> for it, air only where the world has none, and warmth only where it is cold.</summary>
    private static FactionRecord WithNeeds(FactionRecord faction, PeopleRecord? people, HashSet<DefinitionId> goods, bool hasAir, bool isCold) => faction with
    {
        Breathes = faction.Breathes || faction.NeedFor(NeedKind.Air) != null,
        Needs = people == null ? [] :
        [
            .. faction.Food is not UpkeepRecord food ? Array.Empty<NeedRecord>() : [new NeedRecord(NeedKind.Food) { Choices = [.. MealsAtHome(people, food).Where(choice => goods.Contains(choice.Good))] }],
            .. faction.Needs.Select(need => need with { Choices = [.. need.Choices.Where(choice => goods.Contains(choice.Good))] }).Where(need => (need.Kind != NeedKind.Care || need.Choices.Count > 0) && !(need.Kind == NeedKind.Air && hasAir) && !(need.Kind == NeedKind.Warmth && !isCold)),
        ],
        Mood = people == null || (faction.Mood ?? (faction.Food != null ? people.Mood : null)) is not MoodRecord mood ? null : mood with
        {
            Comforts = [.. mood.Comforts.Where(comfort => goods.Contains(comfort.Good))],
            DullFood = mood.DullFood is DefinitionId dull && goods.Contains(dull) ? dull : null,
        },
    };

    private static IEnumerable<GoodAmount> MealsAtHome(PeopleRecord people, UpkeepRecord food) =>
        [.. people.FreshFood, new GoodAmount(food.Good, 1), .. food.OtherGood is DefinitionId other ? new[] { new GoodAmount(other, 1) } : [], .. people.RawFood];

    private void ValidatePeople(MatchModeRecord mode)
    {
        if (mode.People is not PeopleRecord people)
        {
            return;
        }

        string owner = $"The people of Match mode \"{mode.Id}\"";
        if (mode.Stores == null || (mode.Workshops == null && people.HomeUpgrades.Count > 0)
            || people is not { MealSeconds: > 0, HungryAfterSeconds: >= 0, HungrySpeed: > 0f and <= 1f, LookSeconds: > 0f, EatSeconds: >= 0f, KeeperAwaySeconds: >= 0, AtTableShare: > 0f and <= 1f, ForageReach: >= 0f, LowFoodSeconds: >= 0, WorkersWithoutMeal: >= 0 })
        {
            throw new ArgumentException($"{owner} need stores to eat from, workshops to upgrade homes, and a meal, hunger and a table with numbers that make sense.");
        }

        ValidateMood(people.Mood, mode, owner);
        foreach (FactionRecord faction in Factions)
        {
            ValidateMood(faction.Mood, mode, $"Faction \"{faction.Id}\"");
            ValidateNeeds(faction, mode);
        }

        RequireGoods([.. people.OpeningFood, .. people.FreshFood, .. people.RawFood], owner);
        foreach (HomeUpgradeRecord upgrade in people.HomeUpgrades)
        {
            RequireGoods(upgrade.Cost, owner);
            if (upgrade.Kind is not (UpgradeKind.UpperFloor or UpgradeKind.Stove) || upgrade is not { Seconds: >= 1, Housing: >= 0, ShelterPlaces: >= 0, ComfortsGiven: >= 0, ComfortsExpected: >= 0 }
                || upgrade.Cost.IsEmpty || people.HomeUpgradeOf(upgrade.Kind) != upgrade)
            {
                throw new ArgumentException($"{owner} have a home upgrade that is none, costs nothing, takes no time or is there twice.");
            }
        }
    }

    private void ValidateNeeds(FactionRecord faction, MatchModeRecord mode)
    {
        foreach (NeedRecord need in faction.Needs)
        {
            string owner = $"Need \"{need.Kind}\" of Faction \"{faction.Id}\"";
            RequireGoods([.. need.Choices], owner);
            if (faction.NeedFor(need.Kind) != need || need.Kind == NeedKind.None || !Enum.IsDefined(need.Kind) || need is not { Seconds: >= 0, GraceSeconds: >= 0, EarlyPercent: >= 0 and <= 100, MissingPercent: >= 0 and <= 100 }
                || need.Choices.Any(choice => choice.Amount <= 0) || (need.Kind == NeedKind.Care && (need.Choices.Count == 0 || need.Seconds == 0))
                || (need.FromTier is DefinitionId tier && mode.Tiers?.Steps.Any(step => step.Id == tier) == false))
            {
                throw new ArgumentException($"{owner} is there twice, counts from no Tier, or has numbers that make no sense.");
            }
        }
    }

    private void ValidateMood(MoodRecord? mood, MatchModeRecord mode, string owner)
    {
        if (mood == null)
        {
            return;
        }

        if (mode.Weather == null || mood.Steps.Count != (int)MoodStep.Best + 1 || mood is not
            { LossesPerStep: >= 0, HabitCycles: >= 0, WholePercent: > 0 and <= 100, CommonsReach: >= 0f, FewWorkersArrivalSpeed: >= 0f, OldLuxuryHalves: >= 0 and <= 2, DullFoodCost: >= 0, WishSeconds: >= 0, AtHqSeconds: >= 0 }
            || new[] { mood.HungryPercent, mood.ReachedPercent, mood.HomesPercent }.Any(percent => percent is < 0 or > 100)
            || mood.Steps.Any(step => step is not { ArrivalSpeed: >= 0f, LateStartSeconds: >= 0, LastCallSeconds: >= 0, WalkoutPercent: >= 0 and <= 100, WorkSpeed: > 0f, SeizePercent: >= 0 and <= 100 })
            || mood.Steps[^1].AfterWholeCycle
            || (mood.WishSeconds == 0 && mood.Steps.Any(step => step.WalkoutPercent > 0))
            || mood.Comforts.Any(comfort => comfort.PeoplePerGood <= 0 || mood.Comforts.Count(other => other.Good == comfort.Good) > 1))
        {
            throw new ArgumentException($"The mood of {owner} needs four steps, a mode that knows how long a Weather cycle is, each comfort once, and numbers that make sense.");
        }

        RequireGoods([.. mood.Comforts.Select(comfort => new GoodAmount(comfort.Good, 1)), .. mood.DullFood is DefinitionId dull ? new[] { new GoodAmount(dull, 1) } : []], owner);
    }
}
