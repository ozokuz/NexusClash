namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What one kind of Bot dares at Glades, at Map events and among neutral peoples. It sees no more there than a player of its Side, gets nothing for it and pays the same: a careless one only misses more and thinks worse.
/// </summary>
public sealed record BotDaringRecord
{
    /// <summary>How highly it thinks of what a Glade or an event could bring it, in thousandths of what that is worth.</summary>
    public int NervePerMille { get; init; } = 1000;

    /// <summary>How much it counts on what it only guesses, such as what is in a Glade it knows by its sign, in thousandths.</summary>
    public int GuessPerMille { get; init; } = 1000;

    /// <summary>The most white stones at the edge of a Glade that it still goes into.</summary>
    public GladeDanger MostDanger { get; init; } = GladeDanger.Quiet;

    /// <summary>True when it knows what the second sign of a Glade can mean; false when it goes by the white stones alone.</summary>
    public bool ReadsSigns { get; init; }

    /// <summary>To how many of a thousand chances it gets round at all.</summary>
    public int HeedPerMille { get; init; } = 1000;

    /// <summary>How long it takes at least to make up its mind about one, in seconds.</summary>
    public int LeastSeconds { get; init; }

    /// <summary>How long it takes at most, in seconds.</summary>
    public int MostSeconds { get; init; }

    /// <summary>How long it waits after one Order there before it gives the next, in seconds.</summary>
    public int PauseSeconds { get; init; }

    /// <summary>The most Workers it has at Glades and events at the same time.</summary>
    public int MostHands { get; init; }

    /// <summary>In how many of a thousand cases it takes what it could have by breaking its word or by robbing somebody.</summary>
    public int DeceitPerMille { get; init; }

    /// <summary>In how many of a thousand cases it takes good money from strangers without asking what they want with it.</summary>
    public int TrustPerMille { get; init; }

    /// <summary>How many neutral peoples it tries to please at the same time; 0 when it leaves them alone.</summary>
    public int Courts { get; init; }

    /// <summary>What a point of Renown is worth to it, in thousandths of what others reckon.</summary>
    public int RenownPerMille { get; init; } = 1000;
}
