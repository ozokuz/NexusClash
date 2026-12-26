namespace NexusClash.Simulation.Definitions;

/// <summary>Offers between Sides, in a Match mode that has them (ADR 0034). They need the Carts of the mode; places in a Shelter also need its Weather cycle.</summary>
public sealed record OffersRecord
{
    /// <summary>How long an offer waits for its answer, in seconds.</summary>
    public int AnswerSeconds { get; init; }

    /// <summary>How long a deal waits for the next thing to happen, in seconds, before it is called off. The clock stands still in a Storm and while a bell is on.</summary>
    public int PatienceSeconds { get; init; }

    /// <summary>The most of a Good in one round, and the most rounds.</summary>
    public int MostGoods { get; init; }
    public int MostTimes { get; init; }

    /// <summary>How many deals a Side can have running at once, and how many Carts drive for one of them.</summary>
    public int MostDeals { get; init; }
    public int MostCarts { get; init; }

    /// <summary>For how long guests are left in peace on their way home from a Shelter, in seconds.</summary>
    public int WayHomeSeconds { get; init; }

    /// <summary>For how long a Bot makes no deal with who robbed one, in seconds.</summary>
    public int GrudgeSeconds { get; init; }

    /// <summary>How much a Bot wants to get for what it gives, in thousandths of what that is worth to it.</summary>
    public int BotGainPerMille { get; init; }

    /// <summary>How many times its price a Good is worth to a Bot whose people miss it or lack food, and one that they walked out for.</summary>
    public int BotMissedFactor { get; init; } = 1;
    public int BotWishFactor { get; init; } = 1;
}
