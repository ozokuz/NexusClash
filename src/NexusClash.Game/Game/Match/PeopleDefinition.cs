using System;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored meals, hunger and homes of a Match mode with people. <see cref="PeopleRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PeopleDefinition : Resource
{
    /// <summary>How long one meal lasts, in seconds.</summary>
    [Export] public int MealSeconds { get; set; }

    /// <summary>How long after its meal was due a Unit is hungry, in seconds.</summary>
    [Export] public int HungryAfterSeconds { get; set; }

    /// <summary>What hunger multiplies the speed of somebody's work by.</summary>
    [Export] public float HungrySpeed { get; set; } = 1f;

    /// <summary>How often one that wants a meal looks for one, in seconds.</summary>
    [Export] public float LookSeconds { get; set; }

    /// <summary>How long it stands and eats, in seconds.</summary>
    [Export] public float EatSeconds { get; set; }

    /// <summary>For how long a post with one place still counts as manned while its keeper is out for a meal or for care, in seconds.</summary>
    [Export] public int KeeperAwaySeconds { get; set; }

    /// <summary>The share of a Side's Workers that may leave their work for a meal at the same time.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float AtTableShare { get; set; }

    /// <summary>How far somebody hungry goes to eat from a Deposit when no store has a meal, in metres.</summary>
    [Export] public float ForageReach { get; set; }

    /// <summary>For how long the meals in store have to last before the Side is told to do something, in seconds.</summary>
    [Export] public int LowFoodSeconds { get; set; }

    /// <summary>With fewer Workers than this a Side gets newcomers also when it has no meal in store.</summary>
    [Export] public int WorkersWithoutMeal { get; set; }

    /// <summary>What makes a meal at home beside what a Faction's fighters carry, by Good id. It is eaten first.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> FreshFood { get; set; } = new();

    /// <summary>What does for a meal at home when nothing else is there, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> RawFood { get; set; } = new();

    /// <summary>What a Side starts with if its Units eat, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningFood { get; set; } = new();

    /// <summary>What a home can be made, once.</summary>
    [Export] public HomeUpgradeDefinition[] HomeUpgrades { get; set; } = [];

    /// <summary>The mood of living people, for each Faction that eats and has none of its own; null when nobody has one.</summary>
    [Export] public MoodDefinition? Mood { get; set; }

    public PeopleRecord ToRecord() => new()
    {
        MealSeconds = MealSeconds,
        HungryAfterSeconds = HungryAfterSeconds,
        HungrySpeed = HungrySpeed,
        LookSeconds = LookSeconds,
        EatSeconds = EatSeconds,
        KeeperAwaySeconds = KeeperAwaySeconds,
        AtTableShare = AtTableShare,
        ForageReach = ForageReach,
        LowFoodSeconds = LowFoodSeconds,
        WorkersWithoutMeal = WorkersWithoutMeal,
        FreshFood = AuthoredGoods.ToAmounts(FreshFood),
        RawFood = AuthoredGoods.ToAmounts(RawFood),
        OpeningFood = AuthoredGoods.ToAmounts(OpeningFood),
        HomeUpgrades = [.. Array.ConvertAll(HomeUpgrades, upgrade => upgrade.ToRecord())],
        Mood = Mood?.ToRecord(),
    };
}
