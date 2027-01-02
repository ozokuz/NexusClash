using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One kind of animal of an <see cref="EnvironmentRecord"/>, in the Match modes that name it: neutral Units in groups, each of which has one
/// <see cref="Habit"/>. A rule about animals asks this record, never which animal it is.
/// </summary>
public sealed record WildlifeRecord
{
    /// <summary>What one of them is as a Unit. No two kinds of an Environment share it.</summary>
    public required DefinitionId Unit { get; init; }

    /// <summary>What they do all day.</summary>
    public required AnimalHabit Habit { get; init; }

    /// <summary>How many groups a Map has: for each Side where the habit gives each its own, else on the whole Map.</summary>
    public int Groups { get; init; }

    /// <summary>How many a group is at first.</summary>
    public int Count { get; init; }

    /// <summary>What one leaves where it is killed.</summary>
    public GoodAmounts Leaves { get; init; } = [];

    /// <summary>How long that lies there.</summary>
    public float LeavesSeconds { get; init; }

    /// <summary>What Workers shear from one that lives; null when it has no coat.</summary>
    public CoatRecord? Coat { get; init; }

    /// <summary>With how many left a group has young after a Storm; 0 when it never has any.</summary>
    public int BreedsFrom { get; init; }

    /// <summary>How many young it has then.</summary>
    public int Young { get; init; }

    /// <summary>The most a group grows to.</summary>
    public int Most { get; init; }

    /// <summary>How they show that a Storm comes before the Omen does; null when they know nothing.</summary>
    public AnimalSignRecord? Sign { get; init; }

    /// <summary>The least way from where they live to an HQ, in metres.</summary>
    public float ClearOfHq { get; init; }

    /// <summary>True for an animal that stays where it is when its ground closes (<see cref="TimedGroundRecord"/>), such as one that lives in the water; any other goes ashore.</summary>
    public bool LivesOnTimedGround { get; init; }
}

/// <summary>
/// The coat of an animal. Workers who stand beside it shear it without an Order of their own, one animal of a group after the other, and what they get lies on the ground there. It grows back once in every Weather cycle. A dead one
/// gives none, and nobody shears a group that fights.
/// </summary>
/// <param name="Gives">What one coat gives.</param>
/// <param name="Seconds">How long one Worker takes for it; more of them are quicker.</param>
/// <param name="Reach">How near to the animal they have to stand, in metres.</param>
public sealed record CoatRecord(GoodAmounts Gives, float Seconds, float Reach);

/// <summary>What a group of animals does by itself. Each kind is one rule, and its numbers are data.</summary>
public abstract record AnimalHabit;

/// <summary>
/// It lives at one Deposit, or at Goods that lie on the ground, and eats from it. It attacks whoever works there and doesn't follow them far. Food
/// put down nearby leads it away, and then it lives at the food nearest to that.
/// </summary>
public sealed record DefendsFood : AnimalHabit
{
    /// <summary>The Goods it eats.</summary>
    public required ValueList<DefinitionId> Foods { get; init; }

    /// <summary>How near to the edge of its food somebody has to work for it to mind, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>How far from its food it follows them, in metres.</summary>
    public float Reach { get; init; }

    /// <summary>How long the group takes to eat one.</summary>
    public float EatSeconds { get; init; }

    /// <summary>How much of a Deposit it leaves, as a share of what that can hold.</summary>
    public float LeavesShare { get; init; }

    /// <summary>How far it smells food that lies on the ground, in metres.</summary>
    public float Smells { get; init; }
}

/// <summary>
/// The herd walks the same long round over the Map once in every Weather cycle, and rests where it began. A herd that can strike knocks down
/// what somebody built in its way, but never an HQ; one that can't walks round. Where one of them was killed it never comes again.
/// </summary>
public sealed record WalksRound : AnimalHabit
{
    /// <summary>How many places it goes to on the way.</summary>
    public int Stops { get; init; }

    /// <summary>It knocks down what has at most so much health when it is whole, and walks round anything tougher.</summary>
    public int MostHpInWay { get; init; }

    /// <summary>How far it keeps from where one of them was killed, in metres.</summary>
    public float ShunRadius { get; init; }

    /// <summary>How far from where they stand they go for what is in their way, in metres.</summary>
    public float Reach { get; init; }
}

/// <summary>
/// It goes to Goods that lie outside, at a Construction site, on a Cart that can't go on, in a full Out-tray nobody guards or on the ground, and carries them to
/// its nest one at a time. There they lie until somebody fetches them.
/// </summary>
public sealed record TakesGoods : AnimalHabit
{
    /// <summary>How far from the nest it goes for them, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>It takes nothing where a fighter is so near, in metres.</summary>
    public float GuardRadius { get; init; }

    /// <summary>It stops with so much in the nest.</summary>
    public int MostInNest { get; init; }

    /// <summary>How long Goods lie in the nest, or where one that carried them was killed.</summary>
    public float NestSeconds { get; init; }
}

/// <summary>It waits at its place and never leaves it in the Calm. It goes for Units that pass alone; two together are safe. In a Storm it looks for another place.</summary>
public sealed record WaitsForLone : AnimalHabit
{
    /// <summary>How near somebody has to pass, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>How far from its place it follows them, in metres.</summary>
    public float Reach { get; init; }

    /// <summary>Somebody with another Unit of their Team so near is not alone, in metres.</summary>
    public float TogetherRadius { get; init; }

    /// <summary>How far away its next place may be, in metres; 0 when it always stays.</summary>
    public float MovesWithin { get; init; }

    /// <summary>It lets those be who have cover of this kind, such as light; null when nothing helps.</summary>
    public DefinitionId? KeptOffBy { get; init; }
}

/// <summary>How a group shows that the weather turns: it leaves open ground for what will be safe from the Storm, and comes back when that is over.</summary>
/// <param name="Seconds">How long before the Omen it knows.</param>
/// <param name="Within">How far away it looks for a place, in metres.</param>
public sealed record AnimalSignRecord(int Seconds, float Within);
