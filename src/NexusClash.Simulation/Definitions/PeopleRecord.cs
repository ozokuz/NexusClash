using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What living Units want in a Match mode where they want anything: how often they eat, what hunger does, and what a home can become.
/// Who eats, and what, is up to each Faction (<see cref="FactionRecord.Food"/>).
/// </summary>
public sealed record PeopleRecord
{
    /// <summary>How long one meal lasts, in seconds.</summary>
    public int MealSeconds { get; init; }

    /// <summary>How long after its meal was due a Unit is hungry, in seconds: the time it has to get to one.</summary>
    public int HungryAfterSeconds { get; init; }

    /// <summary>What hunger multiplies the speed of somebody's work by.</summary>
    public float HungrySpeed { get; init; } = 1f;

    /// <summary>How often one that wants a meal looks for one, in seconds.</summary>
    public float LookSeconds { get; init; }

    /// <summary>How long it stands and eats, in seconds.</summary>
    public float EatSeconds { get; init; }

    /// <summary>For how long a post with one place still counts as manned while its keeper is out for a meal or for care, in seconds.</summary>
    public int KeeperAwaySeconds { get; init; }

    /// <summary>The share of a Side's Workers that may leave their work for a meal at the same time.</summary>
    public float AtTableShare { get; init; }

    /// <summary>How far somebody hungry goes to eat from a Deposit when no store has a meal, in metres.</summary>
    public float ForageReach { get; init; }

    /// <summary>For how long the meals in store have to last before the Side is told to do something, in seconds.</summary>
    public int LowFoodSeconds { get; init; }

    /// <summary>With fewer Workers than this a Side gets newcomers also when it has no meal in store: without anybody to cook or gather it could never get one again.</summary>
    public int WorkersWithoutMeal { get; init; }

    /// <summary>What makes a meal at home beside what a Faction's fighters carry. It is eaten first, so that the rest is left for the Packs.</summary>
    public GoodAmounts FreshFood { get; init; } = [];

    /// <summary>What does for a meal at home when nothing else is there, as it was gathered.</summary>
    public GoodAmounts RawFood { get; init; } = [];

    /// <summary>What a Side starts with if its Units eat.</summary>
    public GoodAmounts OpeningFood { get; init; } = [];

    /// <summary>What a home can be made, once.</summary>
    public ValueList<HomeUpgradeRecord> HomeUpgrades { get; init; } = [];

    /// <summary>The mood of living people, for each Faction that eats and has none of its own; null when nobody has one.</summary>
    public MoodRecord? Mood { get; init; }

    public HomeUpgradeRecord? HomeUpgradeOf(UpgradeKind kind)
    {
        foreach (HomeUpgradeRecord upgrade in HomeUpgrades)
        {
            if (upgrade.Kind == kind)
            {
                return upgrade;
            }
        }

        return null;
    }
}

/// <summary>One thing a home can be made. Its Goods are brought to it like those of a Construction site, and people live on in it meanwhile.</summary>
public sealed record HomeUpgradeRecord
{
    public required UpgradeKind Kind { get; init; }

    public GoodAmounts Cost { get; init; } = [];

    /// <summary>How long it takes once everything is there, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>For how many more it has room then.</summary>
    public int Housing { get; init; }

    /// <summary>How many of those who live there stay inside in a Storm, in place of going to a Shelter.</summary>
    public int ShelterPlaces { get; init; }

    /// <summary>How many comforts a Side has more, and how many its people expect more, once a big enough share of its homes is made this (<see cref="MoodRecord.HomesPercent"/>).</summary>
    public int ComfortsGiven { get; init; }
    public int ComfortsExpected { get; init; }
}
